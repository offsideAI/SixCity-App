Shader "SixCity/Prop"
{
    // Plain painted or moulded things: cars, street furniture, people, the cart. Lit like the rest of the street.
    Properties
    {
        _BaseColor ("Colour", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.5
        _Metallic ("Metallic", Range(0,1)) = 0
        _Coat ("Clear coat", Range(0,2)) = 0
        _Palette ("Car paint picked by place", Float) = 0
        [HDR] _EmissionColor ("Glow", Color) = (0,0,0,0)
        [HDR] _Night ("Glow at night", Color) = (0,0,0,0)
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "SixCityCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor, _EmissionColor, _Night; float _Smoothness, _Metallic, _Cull, _Coat, _Palette;
        // Roughly what is parked in Toronto: white, black, grey and silver, then blue and red.
        static const half3 Paints[12] = { half3(.74,.75,.75), half3(.74,.75,.75), half3(.70,.70,.68), half3(.012,.012,.014), half3(.014,.014,.016), half3(.09,.095,.105), half3(.13,.135,.14), half3(.38,.39,.41), half3(.42,.43,.44), half3(.02,.05,.13), half3(.03,.09,.2), half3(.3,.014,.016) };
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" } Cull [_Cull]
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
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half fog : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                InputData inp = SixInput(i.ws, i.p, i.n, i.fog);
                half3 base = _BaseColor.rgb;
                if (_Palette > .5) { float4x4 m = GetObjectToWorldMatrix(); base = Paints[min((int)(Hash1(floor(float2(m._m03, m._m23) * 4)) * 12), 11)]; }
                half4 c = UniversalFragmentPBR(inp, SixSurface(base, _Metallic, _Smoothness, 1));
                if (_Coat > 0)
                {
                    // Lacquer and glass mirror the street: open sky above, dark buildings and road below.
                    float3 R = reflect(-(float3)inp.viewDirectionWS, normalize((float3)i.n));
                    half F = .045 + .955 * pow(1 - saturate(dot(inp.normalWS, inp.viewDirectionWS)), 5);
                    half3 seen = SixReflect(i.ws, inp.normalWS, R, SixGround(i.ws), .05, inp.normalizedScreenSpaceUV);
                    c.rgb = c.rgb * (1 - F * .8) * (_Coat > 1 ? .3 : 1) + seen * F * _Coat;
                }
                return half4(SixFog(c.rgb + _EmissionColor.rgb + _Night.rgb * _SixNight, i.ws, i.fog), 1);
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
