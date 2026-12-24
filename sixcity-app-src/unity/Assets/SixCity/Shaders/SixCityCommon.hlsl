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
    d.bakedGI = SampleSH(d.normalWS);
    d.shadowMask = half4(1, 1, 1, 1);
    return d;
}

SurfaceData SixSurface(half3 albedo, half metallic, half smoothness, half occlusion)
{
    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo; s.metallic = metallic; s.smoothness = smoothness; s.occlusion = occlusion; s.alpha = 1; s.normalTS = half3(0, 0, 1);
    return s;
}
#endif
