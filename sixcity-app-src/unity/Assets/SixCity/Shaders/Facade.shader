Shader "SixCity/Facade"
{
    Properties
    {
        _Wall ("Wall", 2D) = "grey" {}
        [Normal] _WallN ("Wall normal", 2D) = "bump" {}
        _WallM ("Wall AO rough metal", 2D) = "white" {}
        _WallScale ("Wall metres per tile", Float) = 2
        _TintA ("Tint A", Color) = (1,1,1,1)
        _TintB ("Tint B", Color) = (1,1,1,1)
        _WallSmooth ("Wall smoothness scale", Range(0,1)) = 0.6
        _Bay ("Bay width", Float) = 3
        _Floor ("Floor height", Float) = 3.6
        _WinW ("Window width share", Range(0,1)) = 0.6
        _Sill ("Sill share", Range(0,1)) = 0.25
        _Head ("Head share", Range(0,1)) = 0.12
        _Depth ("Window recess", Float) = 0.25
        _Panes ("Panes per window", Float) = 2
        _Mullion ("Frame width", Float) = 0.06
        _Frame ("Frame colour", Color) = (0.1,0.1,0.11,1)
        _Glass ("Glass colour", Color) = (0.55,0.65,0.7,1)
        _Reflect ("Glass reflectivity", Range(0,1)) = 0.12
        _Spandrel ("Spandrel glass share", Range(0,1)) = 0
        _Span ("Spandrel colour, alpha = opaque", Color) = (0,0,0,0)
        _Vary ("Glass varies by building", Range(0,1)) = 1
        _Blinds ("Share of windows with blinds", Range(0,1)) = 0.35
        _Lit ("Share of rooms lit", Range(0,1)) = 0.2
        _Joints ("Panel joints", Range(0,1)) = 0
        _Hue ("Colour varies by building", Range(0,1)) = 0
        _Boards ("Clapboard", Range(0,1)) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "SixCityCommon.hlsl"
        TEXTURE2D(_Wall); SAMPLER(sampler_Wall); TEXTURE2D(_WallN); TEXTURE2D(_WallM);
        CBUFFER_START(UnityPerMaterial)
        half4 _TintA, _TintB, _Frame, _Glass, _Span;
        float _WallScale, _WallSmooth, _Bay, _Floor, _WinW, _Sill, _Head, _Depth, _Panes, _Mullion, _Reflect, _Spandrel, _Vary, _Blinds, _Lit, _Joints, _Hue, _Boards, _Cull;
        CBUFFER_END
        ENDHLSL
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
            #include "FacadeForward.hlsl"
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
