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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Tex); SAMPLER(sampler_Tex);
            CBUFFER_START(UnityPerMaterial)
            half4 _Ground; float _Turn, _Exposure, _Max;
            CBUFFER_END
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.p = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d);
                // u runs clockwise from north, matching compass azimuth.
                float2 uv = float2(frac(atan2(d.x, d.z) / TWO_PI + _Turn), 0.5 + asin(clamp(max(d.y, .004), -1, 1)) / PI);
                half3 c = SAMPLE_TEXTURE2D_LOD(_Tex, sampler_Tex, uv, 0).rgb;
                // The sun itself is a light, so its disc is limited here to avoid counting it twice.
                c = min(c, _Max);
                c /= 1 + .16 * dot(c, half3(.21, .72, .07));
                c = lerp(dot(c, half3(.21, .72, .07)).xxx, c, .8) * _Exposure;
                half3 haze = half3(.40, .48, .58);
                c = lerp(c, haze, .55 * smoothstep(.10, 0, d.y));
                c = lerp(c, lerp(haze, _Ground.rgb, smoothstep(-.03, -.4, d.y)), smoothstep(0, -.012, d.y));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
