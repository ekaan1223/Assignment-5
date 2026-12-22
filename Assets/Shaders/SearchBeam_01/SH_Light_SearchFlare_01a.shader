// Bright glare on a searchlight's lens while it shines at the player. Always the same size on the screen,
// so the lamp can still be seen from a kilometre up. Put it on a small quad (uv 0..1).
Shader "POW/SearchFlare_01a"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 0.97, 0.85, 1)
        _Strength ("Strength", Float) = 1
        _Size ("Size On Screen (1 = half the height)", Float) = 0.045
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength;
                float _Size;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 corner = input.uv * 2 - 1;
                float4 center = TransformWorldToHClip(TransformObjectToWorld(float3(0, 0, 0)));
                center.xy += corner * _Size * center.w * float2(_ScreenParams.y / _ScreenParams.x, 1);
                // Depth of a point 6 m closer to the camera, so the ground under the lamp does not cut the glare.
                float3 lamp = TransformObjectToWorld(float3(0, 0, 0));
                float4 closer = TransformWorldToHClip(lamp + normalize(GetCameraPositionWS() - lamp) * 6);
                center.z = closer.z / closer.w * center.w;
                output.positionCS = center;
                output.uv = corner;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distanceFromMiddle = length(input.uv);
                float core = saturate(1 - distanceFromMiddle * 3);
                float glow = saturate(1 - distanceFromMiddle);
                float2 streak = saturate(1 - abs(input.uv.yx) * 14) * saturate(1 - abs(input.uv));
                float light = core * 2 + glow * glow * 0.5 + max(streak.x, streak.y) * 0.6;
                return half4(_Color.rgb * (light * _Strength), 1);
            }
            ENDHLSL
        }
    }
}
