#ifndef SIXCITY_DEPTH
#define SIXCITY_DEPTH
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#ifndef SIX_CLIP
#define SIX_CLIP(uv)
#endif
#ifndef SIX_MOVE
#define SIX_MOVE(ws, color)
#endif
struct DA { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct DV { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half3 n : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
float3 _LightDirection;
DV DepthVert(DA i)
{
    DV o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 ws = TransformObjectToWorld(i.p.xyz);
    SIX_MOVE(ws, i.c)
    o.n = TransformObjectToWorldNormal(i.n);
#ifdef SIX_SHADOW
    o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, o.n, _LightDirection)));
#else
    o.p = TransformWorldToHClip(ws);
#endif
    o.uv = i.uv;
    return o;
}
half4 DepthFrag(DV i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); SIX_CLIP(i.uv); return 0; }
half4 DepthNormalsFrag(DV i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); SIX_CLIP(i.uv); return half4(normalize(i.n), 0); }
#endif
