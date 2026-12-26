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

// --- fog bank ---
// A low layer of sea fog round a city: thick outside its edge, thin above its top. World.TimeOfDay sets it; a city without one leaves it off.
TEXTURE2D(_SixFogMap); SAMPLER(sampler_SixFogMap);
float4 _SixFogArea;  // corner x, z; one over width, one over height
float4 _SixFogBank;  // density per metre, height of the top, metres it takes to thin out above that, fog where the camera is
float SixFogAt(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_SixFogMap, sampler_SixFogMap, (xz - _SixFogArea.xy) * _SixFogArea.zw, 0).r; }
float SixFogThin(float y) { return exp(-max(y - _SixFogBank.y, 0) / _SixFogBank.z); }
/// How much of a point the bank hides, sampled at the point, half way, and at the camera.
float SixFogHides(float3 ws)
{
    float3 eye = _WorldSpaceCameraPos, mid = (ws + eye) * .5;
    float billow = .75 + .5 * Noise(ws.xz * .006 + _Time.y * float2(.012, .005) + ws.y * .01);
    float d = SixFogAt(ws.xz) * SixFogThin(ws.y) * billow + 2 * SixFogAt(mid.xz) * SixFogThin(mid.y) + _SixFogBank.w;
    return 1 - exp(-distance(ws, eye) * .25 * d * _SixFogBank.x);
}
half3 SixFog(half3 c, float3 ws, half f)
{
    c = MixFog(c, f);
    [branch] if (_SixFogBank.x > 0) c = lerp(c, unity_FogColor.rgb, SixFogHides(ws));
    return c;
}
/// The bank against the sky: solid up to its top, then thinning.
half3 SixFogSky(half3 c, float3 d)
{
    [branch] if (_SixFogBank.x > 0)
    {
        float rise = (_SixFogBank.y + _SixFogBank.z - _WorldSpaceCameraPos.y) / 2600, soft = .035 + .02 * Noise(float2(atan2(d.x, d.z) * 9, _Time.y * .02));
        float band = 1 - smoothstep(rise, rise + soft + .05, d.y);
        float inside = 1 - exp(-_SixFogBank.w * _SixFogBank.x * 260 / max(d.y, .08));
        c = lerp(c, unity_FogColor.rgb, max(band, inside));
    }
    return c;
}

// --- night ---
// World.TimeOfDay sets these. _SixLamps holds, for every 4 m of the whole city, the way to the two nearest street lamps.
float _SixNight; float4 _SixDowntown; float4 _SixMoon; // moon: direction, brightness
TEXTURE2D(_SixLamps); TEXTURE2D(_SixLand); SAMPLER(sampler_SixLand); float4 _SixLampMap, _SixLandMap;
static const half3 SixWarm = half3(1, .64, .34);

float SixLand(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_SixLand, sampler_SixLand, (xz - _SixLandMap.xy) * _SixLandMap.zw, 0).r; }

// One lamp: a downward cone that ends softly 30 m out. Returns light on the surface, and a highlight when it is shiny.
float2 SixLampOne(float3 to, float3 n, float3 v, float shine)
{
    float d2 = dot(to, to); float3 l = to * rsqrt(d2);
    float fade = saturate(1 - d2 / 900), e = smoothstep(.1, .55, l.y) * fade * fade * 100 / (d2 + 6);
    return float2(e * saturate(dot(n, l) * .92 + .08), shine > 0 ? e * pow(saturate(dot(n, normalize(l + v))), shine) : 0);
}

float2 SixLampLight(float3 ws, float3 n, float3 v, float shine)
{
    float2 c = floor((ws.xz - _SixLampMap.xy) / 4);
    if (_SixNight < .5 || any(c < 0) || any(c >= _SixLampMap.zw)) return 0;
    float4 at = LOAD_TEXTURE2D_LOD(_SixLamps, int2(c), 0) * 31.75;
    float2 mid = _SixLampMap.xy + (c + .5) * 4 - ws.xz; float up = SixLand(ws.xz) + 7.8 - ws.y;
    float2 sum = 0;
    if (up < -1) return 0;
    if (at.x > -31.6) sum += SixLampOne(float3(mid.x + at.x, up, mid.y + at.y), n, v, shine);
    if (at.z > -31.6) sum += SixLampOne(float3(mid.x + at.z, up, mid.y + at.w), n, v, shine);
    return sum;
}
half3 SixLamps(float3 ws, float3 n) { return SixWarm * SixLampLight(ws, n, 0, 0).x; }

// Moonlit sky from above, and the glow a big city throws back from below.
half3 SixNightAmbient(float up, half3 n, half open)
{
    return half3(.030, .041, .066) * (.65 + .35 * n.y) * lerp(.25, 1, open) + half3(.052, .034, .020) * exp(-max(up, 0) / 38) * (1.1 - .3 * n.y);
}

bool SixOwned(float2 xz) { float2 c = floor(xz / 250); return all(LOAD_TEXTURE2D_LOD(_SixOwner, int2(c - 8 * floor(c / 8) + .5), 0).xy == c); }
half3 SixAmbient(float3 ws, half3 n, out half open)
{
    half3 sky = _SixNight > .5 ? 0 : SampleSH(n);
    // Without a grid (distant tiles): streets get darker and greyer towards the ground.
    half up = saturate(.35 + ws.y / 130);
    open = lerp(.45, 1, up);
    half3 plain = lerp(dot(sky, half3(.3, .5, .2)) * half3(1.02, 1, .96), sky, up) * lerp(.6, 1, up) * 1.35;
    if (_SixNight > .5) plain = SixNightAmbient(ws.y - 5, n, open);
    if (_SixLightOn < .5) return plain;
    float3 p = ws + n * 2.4;
    float2 cell = floor(p.xz / 250), slot = cell - 8 * floor(cell / 8);
    if (any(LOAD_TEXTURE2D_LOD(_SixOwner, int2(slot + .5), 0).xy != cell)) return plain;
    // Beside a tile that is not loaded the lookup stays inside this one: what lies beyond the edge is not light.
    float2 in1 = p.xz - cell * 250, side = in1 < 2.5 ? -1 : in1 > 247.5 ? 1 : 0;
    if (any(side))
    {
        bool2 shut = bool2(side.x != 0 && !SixOwned(p.xz + float2(side.x * 5, 0)), side.y != 0 && !SixOwned(p.xz + float2(0, side.y * 5)));
        if (all(side) && !any(shut) && !SixOwned(p.xz + side * 5)) shut = true;
        p.xz = cell * 250 + (shut ? clamp(in1, 2.5, 247.5) : in1);
    }
    float2 uv = p.xz / 2000;
    float h = max(p.y - SAMPLE_TEXTURE2D_LOD(_SixGround, sampler_SixGround, uv, 0).r, 0);
    float3 at = float3(uv, ((log2(1 + h / 4) - .46) / 4.61 * 7 + .5) / 8);
    half3 mean = SAMPLE_TEXTURE3D_LOD(_SixSky, sampler_SixSky, at, 0).rgb;
    half4 d = SAMPLE_TEXTURE3D_LOD(_SixDir, sampler_SixSky, at, 0);
    open = saturate(d.w);
    if (_SixNight > .5) return SixNightAmbient(h, n, open);
    return mean * max(1 + 2 * dot(d.xyz, n), .08) * 2.4;
}

// Reflections of the real street: rays are traced through a map of roof heights round the player. See LightBaker.Roofs.
TEXTURE2D(_SixRoofs); half4 _SixPalette[16]; float _SixRaySteps;

half4 SixRoof(float2 xz) { float2 c = floor(xz * .5); return LOAD_TEXTURE2D_LOD(_SixRoofs, int2(c - 1000 * floor(c / 1000)), 0); }

// The map repeats every 8 tiles, so a cell only counts if its tile is the one that is loaded there.

// base: height of the ground nearby. blur: 0 for a mirror, 1 for a soft smear.
// The sky a surface mirrors. The night's is worked out here, moon halo included; the disc itself is each surface's own highlight.
half3 SixNightSky(float up, float toMoon)
{
    half3 c = lerp(half3(.014, .020, .034), half3(.0030, .0058, .0135), pow(up, .42)) + half3(.050, .030, .017) * exp(-up * 8);
    float off = acos(clamp(toMoon, -1, 1));
    return c + half3(.62, .72, .9) * (.10 * exp(-off * 42) + .022 * exp(-off * 9));
}
half3 SixMirror(float3 r, float3 ws, half rough, float2 suv)
{
    if (_SixNight > .5) return SixNightSky(saturate(r.y), dot(r, _SixMoon.xyz)) * 1.6;
    return GlossyEnvironmentReflection(half3(r), ws, rough, 1, suv);
}

half3 SixReflect(float3 ws, float3 n, float3 r, float base, half blur, float2 suv)
{
    half3 sky = SixMirror(float3(r.x, max(r.y, .02), r.z), ws, lerp(.03, .5, blur), suv);
    sky /= 1 + .35 * dot(sky, half3(.21, .72, .07)); // keeps bright cloud from burning out in glass
    if (_SixLightOn < .5 || !SixOwned(ws.xz)) return sky;
    float3 o = ws + n * 2.6; float flat1 = max(length(r.xz), .05);
    float down = r.y < -.004 ? max(o.y - base, 0) / -r.y : 1e5;
    // Nothing stands taller than 330 m, so a rising ray can stop there.
    float reach = min(min(down, 420), r.y > .01 ? max(330 - (o.y - base), 0) / r.y : 1e5), t = .5, last = 0; bool hit = false; half4 m = 0;
    // A skyline that is either there or not crawls as the camera moves. How closely a ray clears a roof gives it a soft edge.
    const float soft = .022; float graze = soft, grazeAt = 0; half4 grazed = 0;
    int steps = _SixRaySteps > 0 ? (int)_SixRaySteps : 40;
    [loop] for (int k = 0; k < steps && t < reach; k++)
    {
        float3 p = o + r * t; m = SixRoof(p.xz);
        float h = m.r * m.r * 400, over = p.y - base - h;
        if (h > 0 && over < 0 && t > 2)
        {
            if (!SixOwned(p.xz)) return sky;
            hit = true; break;
        }
        if (h > 0 && t > 2 && over < graze * t) { graze = over / t; grazeAt = t; grazed = m; }
        last = t;
        // Between buildings the map says how far is clear. Above a roof, longer steps would leap over the corner of a taller one.
        t += max(m.g * 63.75, 1.3 + .012 * t + (h > 0 ? min(over * .25, 4.5) : 0)) / flat1;
    }
    Light sun = GetMainLight();
    half open;
    if (!hit)
    {
        half near1 = .5 * saturate(1 - graze / soft);
        if (near1 > 0)
        {
            float3 p = o + r * grazeAt; uint id1 = (uint)(grazed.b * 255 + .5);
            half3 wall1 = _SixPalette[id1 >> 4].rgb * lerp(.8, 1.2, (id1 & 15) / 15.0);
            sky = lerp(sky, min(wall1 * SixAmbient(p, half3(-r.x, 0, -r.z) / flat1, open), 1.1), near1);
        }
        if (down > 420) return sky;
        float3 p = o + r * down;
        half3 e = SixAmbient(p + float3(0, .5, 0), half3(0, 1, 0), open) + SixLamps(p, float3(0, 1, 0)) + sun.color * saturate(sun.direction.y) * MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
        return min(lerp(e * half3(.2, .197, .19) * lerp(1, .9 + .2 * Noise(p.xz * .6), 1 - blur), sky, saturate(down / 300 - .4)), 1.1);
    }
    for (int j = 0; j < 4; j++)
    {
        float mid = (last + t) * .5; float3 p = o + r * mid; half4 q = SixRoof(p.xz); float h = q.r * q.r * 400;
        if (h > 0 && p.y - base < h) { t = mid; m = q; } else last = mid;
    }
    float3 p = o + r * t;
    float a = m.a * HALF_PI; float2 u = float2(cos(a), sin(a)), v = float2(-u.y, u.x);
    // The ray came in through whichever wall has open air just outside it.
    float2 nu = -sign(dot(r.xz, u)) * u, nv = -sign(dot(r.xz, v)) * v;
    half4 su = SixRoof(p.xz + nu * 3), sv = SixRoof(p.xz + nv * 3);
    bool freeU = su.r * su.r * 400 < p.y - base, freeV = sv.r * sv.r * 400 < p.y - base;
    float2 w = freeU == freeV ? (abs(dot(r.xz, u)) > abs(dot(r.xz, v)) ? nu : nv) : freeU ? nu : nv;
    half3 wn = half3(w.x, 0, w.y);
    uint id = (uint)(m.b * 255 + .5); half4 wall = _SixPalette[id >> 4]; half3 alb = wall.rgb * lerp(.8, 1.2, (id & 15) / 15.0);
    half3 amb = SixAmbient(p, wn, open);
    half3 c = alb * (amb + SixLamps(p, wn) + sun.color * saturate(dot(wn, sun.direction)) * MainLightRealtimeShadow(TransformWorldToShadowCoord(p + wn * .5)));
    // Rows of windows, fading to their average with distance.
    float s = dot(p.xz, float2(-w.y, w.x)), y = p.y - base; float2 g = float2(s / 3, y / 3.8), px = max(fwidth(g), 1e-3);
    float2 f = abs(frac(g) - .5), wide = float2(.24 + .22 * wall.a, .2 + .14 * wall.a);
    half sharp = saturate(1.5 - 2 * max(px.x, px.y)) * (1 - blur);
    half win = lerp(4 * wide.x * wide.y, saturate((wide.x - f.x) / px.x + .5) * saturate((wide.y - f.y) / px.y + .5), sharp);
    half3 pane = lerp(half3(.03, .035, .04), .25 + .3 * wall.a, open * .5) * lerp(amb, sky, .5) * lerp(1, .6 + .8 * Hash1(floor(g) + id), sharp);
    if (_SixNight > .5) pane = lerp(pane, half3(1, .74, .44) * 1.5, lerp(.38, step(.62, Hash1(floor(g) * 1.7 + id)), sharp));
    // The other half of the soft edge: close under a roof, or where the ray only clips a corner.
    half4 past = SixRoof(p.xz + r.xz / flat1 * (3 + .02 * t));
    half cover = .5 + .5 * saturate((m.r * m.r * 400 - y) / (soft * t)) * (past.r * past.r * 400 > y ? 1 : .3);
    return lerp(sky, min(lerp(c, pane, win * .85), 1.5), cover);
}

float SixGround(float3 ws) { return SAMPLE_TEXTURE2D_LOD(_SixGround, sampler_SixGround, ws.xz / 2000, 0).r; }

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
    d.bakedGI = (d.bakedGI + SixLamps(positionWS, d.normalWS)) / sixOpen;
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
