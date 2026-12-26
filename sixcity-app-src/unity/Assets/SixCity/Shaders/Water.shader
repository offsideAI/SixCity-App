Shader "SixCity/Water"
{
    Properties
    {
        _Deep ("Deep colour", Color) = (0.02,0.075,0.09,1)
        _Shallow ("Scatter colour", Color) = (0.05,0.16,0.16,1)
        _Wave ("Wave strength", Float) = 0.55
        _Pond ("Still water", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "SixCityCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Deep, _Shallow; float _Wave, _Pond;
            CBUFFER_END
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 ws : TEXCOORD0; half fog : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.ws); o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            float2 Slope(float2 p, float t)
            {
                float2 s = 0; float a = .055, f = .16;
                for (int k = 0; k < 7; k++)
                {
                    float an = 2.1 + k * 1.93 + sin(k * 7.1) * .6; float2 dir = float2(cos(an), sin(an));
                    s += dir * a * cos(dot(p, dir) * f + t * sqrt(9.8 * f) * .8 + k * 1.7);
                    a *= .86; f *= 1.75;
                }
                return s + (float2(Noise(p * 1.9 + t * .7), Noise(p * 1.9 - t * .6 + 31)) - .5) * .22;
            }
            // The lit skyline as the open lake sees it: columns of light standing over downtown. The waves draw them out into streaks.
            half3 Skyline(float3 ws, float3 r)
            {
                float2 to = _SixDowntown.xy - ws.xz; float far = length(to);
                float2 f = to / far, h = normalize(r.xz + 1e-5); float ahead = dot(h, f);
                if (ahead < .15) return 0;
                float across = (h.x * f.y - h.y * f.x) / ahead * far, rise = max(r.y, 0) / max(length(r.xz), .05) * far;
                float n = Noise(float2(across / 26, 3)), top = 30 + 210 * n * n * exp(-across * across / 640000) + 70 * exp(-across * across / 4e6);
                half3 tint = lerp(half3(1, .6, .3), half3(1, .85, .66), Noise(float2(across / 60, 9)));
                return tint * (.25 + 1.1 * Noise(float2(across / 15, 21))) * .5 * smoothstep(top * 1.15, top * .3, rise) * exp(-across * across / 9e6);
            }
            half4 Frag(V i) : SV_Target
            {
                float dist = distance(i.ws, _WorldSpaceCameraPos);
                float2 s = (_Pond > .5 ? (float2(Noise(i.ws.xz * 3.1 + _Time.y * .5), Noise(i.ws.xz * 3.1 - _Time.y * .4 + 31)) - .5) * .05 + (float2(Noise(i.ws.xz * .6 + _Time.y * .2), Noise(i.ws.xz * .6 + 17)) - .5) * .03 : Slope(i.ws.xz, _Time.y) * _Wave) / (1 + dist * .006);
                half3 N = normalize(half3(-s.x, 1, -s.y));
                half3 V3 = GetWorldSpaceNormalizeViewDir(i.ws);
                half3 R = reflect(-V3, N); R.y = abs(R.y);
                half F = .02 + .98 * pow(1 - saturate(dot(N, V3)), 5);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 sky = SixMirror(R, i.ws, saturate(.08 + dist * .00012), GetNormalizedScreenSpaceUV(i.p));
                [branch] if (_Pond > .5 || dist < 500) { half3 near1 = SixReflect(i.ws, half3(0, .1, 0), R, i.ws.y - .1, .02, GetNormalizedScreenSpaceUV(i.p)); sky = lerp(near1, sky, _Pond > .5 ? 0 : saturate(dist / 100 - 4)); }
                half3 body = _SixNight > .5 ? _Deep.rgb * half3(.05, .062, .085) + _Shallow.rgb * sun.color * .05 : lerp(_Deep.rgb, _Shallow.rgb, saturate(.4 + s.x * 2.5)) * (SampleSH(half3(0, 1, 0)) + sun.color * .25 * sun.shadowAttenuation);
                half spec = pow(saturate(dot(N, normalize(sun.direction + V3))), 380) * 14 * sun.shadowAttenuation;
                half3 c = lerp(body, sky, F * .86) + sun.color * spec;
                if (_SixNight > .5)
                {
                    // Moonlight: a broad silver path that grows wider with distance, and glints that come and go on the wavelets.
                    float3 hv = normalize((float3)sun.direction + V3); float nh = saturate(dot(float3(N), hv));
                    float glint = smoothstep(.62, .9, Noise(i.ws.xz * 2.3 + _Time.y * float2(.9, .5)) * Noise(i.ws.xz * 1.1 - _Time.y * float2(.4, .8)) * 1.7) * exp(-dist / 260);
                    float path = pow(nh, 900) * 9 + pow(nh, 150) * 1.6 + pow(nh, 30) * .1;
                    float fres = .35 + .65 * F;
                    c = lerp(body, sky, F * .86) + sun.color * sun.shadowAttenuation * fres * path * 1.6 * (1 + 7 * glint) * (_Pond > .5 ? .5 : 1);
                    if (_Pond < .5) c += Skyline(i.ws, R) * F * saturate(dist / 60);
                }
                return half4(SixFog(c, i.ws, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
