Shader "SixCity/Sky"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Panorama", 2D) = "grey" {}
        _Turn ("Turn (0..1)", Float) = 0
        _Exposure ("Exposure", Float) = 1
        _Max ("Brightest value", Float) = 5
        _Ground ("Ground colour", Color) = (0.3,0.29,0.27,1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SixCityCommon.hlsl"
            TEXTURE2D(_Tex); SAMPLER(sampler_Tex);
            CBUFFER_START(UnityPerMaterial)
            half4 _Ground; float _Turn, _Exposure, _Max;
            CBUFFER_END
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.p = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }
            // Deep blue overhead, the city's glow along the horizon, thin moonlit cloud, stars, and a full moon.
            half3 Night(float3 d, half3 day)
            {
                float up = saturate(d.y);
                half3 c = SixNightSky(up, dot(d, _SixMoon.xyz));
                half white = saturate(1.25 - 2.6 * (day.b - day.r) / max(day.b, .01)) * smoothstep(.02, .2, up);
                float off = acos(clamp(dot(d, _SixMoon.xyz), -1, 1));
                float3 q = d * 190, cell = floor(q); float3 h = Hash3(cell.xy + cell.z * 37.7);
                if (h.x > .9955)
                {
                    float3 at = normalize(cell + .5 + (h.zyx - .5) * .5); float a = length(cross(d, at)) / .00085;
                    c += lerp(half3(1, .86, .7), half3(.8, .9, 1), h.y) * exp(-a * a) * (.12 + 1.5 * pow(h.z, 7)) * (1 - white * .85) * smoothstep(.02, .3, up);
                }
                c = lerp(c, half3(.013, .016, .024) * (1 + 5 * exp(-off * 7)), white * .6);
                const float size = .0145; // about three times life size, as the eye remembers it
                float edge = fwidth(off) + 1e-5, disc = 1 - smoothstep(size - edge, size + edge, off);
                float3 mx = normalize(cross(float3(0, 1, 0), _SixMoon.xyz)), my = cross(_SixMoon.xyz, mx); float2 face = float2(dot(d, mx), dot(d, my)) / size;
                float seas = smoothstep(.42, .66, Fbm(face * 1.35 + 4.2));
                c = lerp(c, half3(1, .965, .88) * 3.2 * lerp(1, .62, seas) * (1 - .25 * dot(face, face)), disc);
                return lerp(c, unity_FogColor.rgb, smoothstep(.004, -.012, d.y));
            }
            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d);
                // u runs clockwise from north, matching compass azimuth.
                float2 uv = float2(frac(atan2(d.x, d.z) / TWO_PI + _Turn), 0.5 + asin(clamp(max(d.y, .004), -1, 1)) / PI);
                half3 c = SAMPLE_TEXTURE2D_LOD(_Tex, sampler_Tex, uv, 0).rgb;
                if (_SixNight > .5) return half4(SixFogSky(Night(d, c), d), 1);
                // The sun itself is a light, so its disc is limited here to avoid counting it twice.
                c = min(c, _Max);
                c /= 1 + .16 * dot(c, half3(.21, .72, .07));
                c = lerp(dot(c, half3(.21, .72, .07)).xxx, c, .8) * _Exposure;
                half3 haze = half3(.40, .48, .58);
                c = lerp(c, haze, .55 * smoothstep(.10, 0, d.y));
                c = lerp(c, lerp(haze, _Ground.rgb, smoothstep(-.03, -.4, d.y)), smoothstep(0, -.012, d.y));
                return half4(SixFogSky(c, d), 1);
            }
            ENDHLSL
        }
    }
}
