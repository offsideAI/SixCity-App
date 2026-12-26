Shader "SixCity/Foliage"
{
    Properties
    {
        _Map ("Leaves", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Trans ("Translucency", Color) = (0.5,0.6,0.2,1)
        _Wind ("Wind", Float) = 0.08
        _Cutoff ("Cutoff", Range(0,1)) = 0.4
        [HideInInspector] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #include "SixCityCommon.hlsl"
        TEXTURE2D(_Map); SAMPLER(sampler_Map);
        CBUFFER_START(UnityPerMaterial)
        half4 _Color, _Trans;
        float _Wind, _Cutoff, _Cull;
        CBUFFER_END
        float3 Sway(float3 ws, float amount)
        {
            float t = _Time.y;
            ws.x += (sin(t * 1.1 + ws.x * .3 + ws.z * .2) + .5 * sin(t * 3.7 + ws.y * 1.7)) * _Wind * amount;
            ws.z += (cos(t * .9 + ws.z * .3) + .4 * sin(t * 4.3 + ws.x * 1.9)) * _Wind * amount;
            return ws;
        }
        #define SIX_MOVE(ws, color) ws = Sway(ws, color.g);
        #define SIX_CLIP(uv) clip(SAMPLE_TEXTURE2D(_Map, sampler_Map, uv).a - _Cutoff)
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull Off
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
                o.ws = Sway(TransformObjectToWorld(i.p.xyz), i.c.g); o.p = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n);
                o.uv = i.uv; o.c = i.c; o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 t = SAMPLE_TEXTURE2D(_Map, sampler_Map, i.uv);
                clip(t.a - _Cutoff);
                // Normals point out from the crown, so the whole tree shades as one soft volume.
                InputData inp = SixInput(i.ws, i.p, i.n, i.fog);
                half3 a = t.rgb * _Color.rgb * lerp(.75, 1.2, i.c.b);
                Light sun = GetMainLight(inp.shadowCoord);
                half ao = lerp(.35, 1, i.c.r);
                half wrap = saturate(dot(inp.normalWS, sun.direction) * .6 + .4);
                half back = pow(saturate(dot(-inp.viewDirectionWS, sun.direction)), 3) * .55 + .16 * saturate(dot(-inp.normalWS, sun.direction));
                half3 c = a * (sun.color * sun.shadowAttenuation * wrap + inp.bakedGI * (_SixNight > .5 ? sixOpen : 1) * ao) + a * _Trans.rgb * sun.color * back * lerp(.25, 1, sun.shadowAttenuation) * ao;
                return half4(SixFog(c, i.ws, i.fog), 1);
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
