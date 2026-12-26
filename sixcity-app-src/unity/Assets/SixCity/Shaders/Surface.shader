Shader "SixCity/Surface"
{
    Properties
    {
        _Map ("Albedo", 2D) = "white" {}
        [Normal] _MapN ("Normal", 2D) = "bump" {}
        _MapM ("AO rough metal", 2D) = "white" {}
        _Map2 ("Second albedo", 2D) = "grey" {}
        _Mix2 ("Second amount", Range(0,1)) = 0
        _Color ("Tint", Color) = (1,1,1,1)
        _Scale ("Metres per tile", Float) = 3
        _Macro ("Macro variation", Range(0,1)) = 0.35
        _Smooth ("Smoothness scale", Range(0,1)) = 0.7
        _Metal ("Metallic", Range(0,1)) = 0
        _Bump ("Normal strength", Range(0,2)) = 1
        _World ("World UV", Float) = 1
        _VertexTint ("Vertex tint", Float) = 0
        _Road ("Road wear", Float) = 0
        [HDR] _Night ("Own light at night", Color) = (0,0,0,0)
        _Spill ("Shop light at night", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        _Bias ("Depth bias", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "SixCityCommon.hlsl"
        TEXTURE2D(_Map); SAMPLER(sampler_Map); TEXTURE2D(_MapN); TEXTURE2D(_MapM); TEXTURE2D(_Map2);
        CBUFFER_START(UnityPerMaterial)
        half4 _Color, _Night;
        float _Spill;
        float _Mix2, _Scale, _Macro, _Smooth, _Metal, _Bump, _World, _VertexTint, _Cull, _Bias, _Road;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull [_Cull] Offset [_Bias], [_Bias]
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
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half4 c : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n);
                o.uv = i.uv; o.c = i.c; o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            // Patches, sealed cracks, manholes and worn tracks, laid out along the downtown street grid.
            void Road(float2 ws, inout half3 a, inout half rough, inout half metal, inout half bump)
            {
                float2 p = float2(dot(ws, float2(.951, .309)), dot(ws, float2(-.309, .951)));
                float px = max(fwidth(p.x), fwidth(p.y)), fade = saturate(1.4 - px * 6);
                if (fade <= 0) return;
                for (int k = 0; k < 2; k++)
                {
                    float2 size = k ? float2(3.4, 5.1) : float2(9.5, 16), q = p / size + k * 13.7, c = floor(q); float3 h = Hash3(c + k * 71);
                    if (h.x > (k ? .16 : .3)) continue;
                    float2 e = min(frac(q) - h.yz * .4, .55 + h.zy * .4 - frac(q)) * size; float d = min(e.x, e.y);
                    float in01 = saturate(d / max(px, .02));
                    a *= lerp(1, h.y > .45 ? .74 : 1.2, in01 * fade); bump *= lerp(1, .6, in01);
                    a *= 1 - .5 * fade * saturate(1 - abs(d - .02) / max(px, .035));
                }
                float2 w = p + 1.6 * float2(Noise(p * .7), Noise(p * .7 + 19)) + .25 * float2(Noise(p * 4.1), Noise(p * 4.1 + 7));
                float area = smoothstep(.48, .62, Fbm(p * .06 + 3));
                float line1 = min(abs(Noise(w * .33) - .5) * 2.4, abs(Noise(w * .21 + 40) - .5) * 3.6);
                a *= 1 - .6 * area * fade * saturate(1 - line1 / max(px * 1.4, .022));
                float2 mq = p / float2(13, 19), mc = floor(mq); float3 mh = Hash3(mc + 211);
                float r = length((frac(mq) - .25 - mh.yz * .5) * float2(13, 19));
                if (mh.x < .5)
                {
                    a *= lerp(1, .8, saturate((.62 - r) / max(px, .05)) * fade);
                    float lid = saturate((.36 - r) / max(px, .01)) * fade;
                    float2 g = abs(frac(p * 11) - .5); float stud = lerp(step(.2, max(g.x, g.y)), .6, saturate(px * 40));
                    a = lerp(a, half3(.075, .07, .065) * (.6 + .8 * stud), lid); rough = lerp(rough, .5, lid); metal = lerp(metal, .6, lid);
                }
                a *= lerp(1, .8, smoothstep(.55, .8, Noise(p * float2(.9, .07) + 5)) * fade) * lerp(1, .62, smoothstep(.8, .9, Noise(p * 1.3 + 90)) * fade);
            }
            half4 Frag(V i, bool face : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 N = normalize(i.n) * (face ? 1 : -1);
                bool world = _World > .5;
                float2 uv = (world ? i.ws.xz : i.uv) / _Scale;
                half3 T = world ? half3(1, 0, 0) : normalize(half3(-N.z, 0, N.x) + half3(1e-3, 0, 0)), B = world ? half3(0, 0, 1) : cross(N, T) * -1;
                float2 m = world ? i.ws.xz : i.uv + i.ws.xz * .3;
                half3 a = SAMPLE_TEXTURE2D(_Map, sampler_Map, uv).rgb;
                half3 far = SAMPLE_TEXTURE2D(_Map, sampler_Map, uv * .23 + .37).rgb;
                a = lerp(a, far, .35 * _Macro * 2);
                float big = Fbm(m * .045), mid = Fbm(m * .31 + 5);
                if (_Mix2 > 0) a = lerp(a, SAMPLE_TEXTURE2D(_Map2, sampler_Map, uv * .61).rgb, smoothstep(.52, .62, big * .6 + mid * .4) * _Mix2);
                a *= _Color.rgb * lerp(1, lerp(.72, 1.22, big * .65 + mid * .35), _Macro);
                if (_VertexTint > .5) a *= i.c.rgb;
                half3 orm = SAMPLE_TEXTURE2D(_MapM, sampler_Map, uv).rgb;
                half metal = _Metal, bump = _Bump;
                if (_Road > .5) Road(i.ws.xz, a, orm.g, metal, bump);
                half3 n = UnpackNormalScale(SAMPLE_TEXTURE2D(_MapN, sampler_Map, uv), bump);
                half3 wn = normalize(T * n.x + B * n.y + N * n.z);
                InputData inp = SixInput(i.ws, i.p, wn, i.fog);
                half4 c = UniversalFragmentPBR(inp, SixSurface(a, metal, saturate((1 - orm.g) * _Smooth), orm.r));
                if (_SixNight > .5)
                {
                    c.rgb += a * _Night.rgb * (.22 + .78 * saturate(dot(wn, half3(.55, -.35, -.76)))); // floodlights off to one side, so shapes keep their form
                    // Lamps leave long soft highlights on worn asphalt.
                    if (_Road > .5) c.rgb += SixWarm * SixLampLight(i.ws, normalize(float3(wn.x * .5, 1, wn.z * .5)), inp.viewDirectionWS, 26).y * .16;
                    if (_Spill > .5 && SixOwned(i.ws.xz))
                    {
                        // Shop windows light the sidewalk in front of them. The roof map says how far the nearest wall is.
                        float2 q = i.ws.xz * .5 - .5, f = frac(q); q = (floor(q) + .5) * 2;
                        float near1 = lerp(lerp(SixRoof(q).g, SixRoof(q + float2(2, 0)).g, f.x), lerp(SixRoof(q + float2(0, 2)).g, SixRoof(q + 2).g, f.x), f.y) * 63.75;
                        c.rgb += a * half3(1, .74, .46) * .85 * exp(-near1 / 2.4) * smoothstep(.35, .6, Noise(i.ws.xz * .09));
                    }
                }
                return half4(SixFog(c.rgb, i.ws, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #define SIX_SHADOW
            #include "DepthPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "DepthPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" } Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #include "DepthPasses.hlsl"
            ENDHLSL
        }
    }
}
