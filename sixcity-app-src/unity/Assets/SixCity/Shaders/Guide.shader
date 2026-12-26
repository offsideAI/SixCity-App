Shader "SixCity/Guide"
{
    // The painted line of the first drive. The game turns it on with the global _SixGuide.
    Properties { _Color ("Paint", Color) = (0.95,0.70,0.24,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+1" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Offset -2, -2
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "SixCityCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            float _SixGuide;
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 ws : TEXCOORD0; half fog : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.ws = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.ws); o.fog = ComputeFogFactor(o.p.z); return o; }
            half4 Frag(V i) : SV_Target
            {
                float wear = Fbm(i.ws.xz * 3.1);
                clip(_SixGuide - .01 - Noise(i.ws.xz * 9) * (1 - _SixGuide) - step(.74, wear));
                InputData d = SixInput(i.ws, i.p, half3(0, 1, 0), i.fog);
                half4 c = UniversalFragmentPBR(d, SixSurface(_Color.rgb * lerp(.8, 1.05, wear), 0, .35, 1));
                return half4(SixFog(c.rgb, i.ws, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
