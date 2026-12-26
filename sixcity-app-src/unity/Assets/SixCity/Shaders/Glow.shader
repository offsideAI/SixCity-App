Shader "SixCity/Glow"
{
    // The bright heads of street lamps, signals and rooftop beacons, as soft discs that never shrink below a pixel or two.
    // One mesh holds every light in the city, so streets read as strings of light from the air.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SixCityCommon.hlsl"
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half3 c : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = i.p.xyz, to = _WorldSpaceCameraPos - ws; float d = max(length(to), .1);
                float px = 2 * d / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y); // metres across one pixel here
                float size = i.c.a * 4, r = max(size, px * 1.6);
                float3 v = to / d, right = normalize(cross(float3(0, 1, 0), v) + float3(1e-4, 0, 0)), up = cross(v, right);
                ws += v * min(.5, d * .3) + (right * i.uv.x + up * i.uv.y) * r;
                o.p = TransformWorldToHClip(ws); o.uv = i.uv;
                // Spread over more pixels than it should cover, a far light gives each of them less; haze takes some too.
                float thin = size / r; o.c = i.c.rgb * lerp(1, .22, saturate(1 - thin)) * exp(-d * d * 1.3e-8) * saturate(d / 9);
                if (_SixFogBank.x > 0) o.c *= 1 - SixFogHides(i.p.xyz);
                // A beacon breathes slowly.
                if (i.c.g < .3 && i.c.a > .4) o.c *= .35 + .65 * smoothstep(-.2, .8, sin(_Time.y * 1.9 + dot(i.p.xz, .013)));
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float a = dot(i.uv, i.uv); clip(1 - a);
                half g = (1 - a); g *= g;
                return half4(i.c * (g * g * .5 + 2.2 * smoothstep(.07, .015, a)), 0);
            }
            ENDHLSL
        }
    }
}
