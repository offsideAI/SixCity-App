#ifndef SIXCITY_COMMON
#define SIXCITY_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float Hash1(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
float3 Hash3(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return frac((q.xxy + q.yzz) * q.zyx); }
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash1(i), Hash1(i + float2(1, 0)), f.x), lerp(Hash1(i + float2(0, 1)), Hash1(i + float2(1, 1)), f.x), f.y);
}
float Fbm(float2 p) { return Noise(p) * .5 + Noise(p * 2.03 + 7.1) * .3 + Noise(p * 4.1 + 3.7) * .2; }

// Baked sky light and one bounce of sun, on a grid round the player. World.LightGrid fills these.
TEXTURE3D(_SixSky); TEXTURE3D(_SixDir); SAMPLER(sampler_SixSky); TEXTURE2D(_SixGround); SAMPLER(sampler_SixGround); TEXTURE2D(_SixOwner);
float _SixLightOn;
static half sixOpen = 1; // how much sky is seen from here; also dims reflections of it

half3 SixAmbient(float3 ws, half3 n, out half open)
{
    half3 sky = SampleSH(n);
    // Without a grid (distant tiles): streets get darker and greyer towards the ground.
    half up = saturate(.35 + ws.y / 130);
    open = lerp(.45, 1, up);
    half3 plain = lerp(dot(sky, half3(.3, .5, .2)) * half3(1.02, 1, .96), sky, up) * lerp(.6, 1, up);
    if (_SixLightOn < .5) return plain;
    float3 p = ws + n * 2.4;
    float2 cell = floor(p.xz / 250), slot = cell - 8 * floor(cell / 8);
    if (any(LOAD_TEXTURE2D_LOD(_SixOwner, int2(slot + .5), 0).xy != cell)) return plain;
    float2 uv = p.xz / 2000;
    float h = max(p.y - SAMPLE_TEXTURE2D_LOD(_SixGround, sampler_SixGround, uv, 0).r, 0);
    float3 at = float3(uv, ((log2(1 + h / 4) - .46) / 4.61 * 7 + .5) / 8);
    half3 mean = SAMPLE_TEXTURE3D_LOD(_SixSky, sampler_SixSky, at, 0).rgb;
    half4 d = SAMPLE_TEXTURE3D_LOD(_SixDir, sampler_SixSky, at, 0);
    open = saturate(d.w);
    return mean * max(1 + 2 * dot(d.xyz, n), .08) * 1.9;
}

InputData SixInput(float3 positionWS, float4 positionCS, half3 normalWS, half fog)
{
    InputData d = (InputData)0;
    d.positionWS = positionWS;
    d.positionCS = positionCS;
    d.normalWS = normalize(normalWS);
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    d.shadowCoord = TransformWorldToShadowCoord(positionWS);
    d.fogCoord = fog;
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    half open;
    d.bakedGI = SixAmbient(positionWS, d.normalWS, open);
    // The surface's occlusion carries the dimming of sky reflections, so it is taken out of the diffuse part here.
    sixOpen = lerp(.22, 1, open * open);
    d.bakedGI /= sixOpen;
    d.shadowMask = half4(1, 1, 1, 1);
    return d;
}

SurfaceData SixSurface(half3 albedo, half metallic, half smoothness, half occlusion)
{
    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo; s.metallic = metallic; s.smoothness = smoothness; s.occlusion = occlusion * sixOpen; s.alpha = 1; s.normalTS = half3(0, 0, 1);
    return s;
}
#endif
