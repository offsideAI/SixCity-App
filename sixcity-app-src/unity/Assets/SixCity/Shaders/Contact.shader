Shader "SixCity/Contact"
{
    // The soft dark patch under a parked car, where neither sun nor sky reaches.
    Properties { _Dark ("Darkness", Range(0,1)) = 0.8 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "AlphaTest+20" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "SixCityCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Dark;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float dist : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(i.p.xyz), to = _WorldSpaceCameraPos - ws;
                o.dist = length(to);
                // Drawn a little towards the camera so a sloping road does not cut it.
                o.p = TransformWorldToHClip(ws + to / max(o.dist, .01) * .1); o.uv = i.uv;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float2 q = abs(i.uv) - float2(.62, 1.95);
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0);
                half a = _Dark * smoothstep(.42, -.3, d) * saturate(1.6 - i.dist / 90);
                return half4((1 - a).xxx, 1);
            }
            ENDHLSL
        }
    }
}
