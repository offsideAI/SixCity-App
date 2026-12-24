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
        half4 _Color;
        float _Mix2, _Scale, _Macro, _Smooth, _Metal, _Bump, _World, _VertexTint, _Cull, _Bias;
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
                half3 n = UnpackNormalScale(SAMPLE_TEXTURE2D(_MapN, sampler_Map, uv), _Bump);
                half3 wn = normalize(T * n.x + B * n.y + N * n.z);
                InputData inp = SixInput(i.ws, i.p, wn, i.fog);
                half4 c = UniversalFragmentPBR(inp, SixSurface(a, _Metal, saturate((1 - orm.g) * _Smooth), orm.r));
                return half4(MixFog(c.rgb, i.fog), 1);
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
