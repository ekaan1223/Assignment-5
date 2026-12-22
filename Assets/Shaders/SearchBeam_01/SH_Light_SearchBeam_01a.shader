// Light beam of the sky searchlights: a bright cone, soft at its sides, fading toward its end.
// Beams do not add up: where many cross (all of them on the player), only the brightest one counts, so they never hide the view.
// Fog does not hide it, so the beams can be seen through the night haze from high above.
Shader "POW/SearchBeam_01a"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.75, 0.85, 1, 1)
        _Strength ("Strength", Float) = 0.36
        _EdgeSoftness ("Edge Softness", Float) = 2
        _EndFade ("Fade Toward The End", Float) = 1
        _NearFade ("Fade Near The Camera (m)", Float) = 70
        _InsideStrength ("Strength Seen From Inside", Float) = 0.025
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            BlendOp Max
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength;
                float _EdgeSoftness;
                float _EndFade;
                float _NearFade;
                float _InsideStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float along : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.along = input.uv.y;
                return output;
            }

            half4 Frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float3 toCamera = GetCameraPositionWS() - input.positionWS;
                float viewDistance = length(toCamera);
                float facing = abs(dot(normalize(input.normalWS), toCamera / max(viewDistance, 0.001))); // both sides, so the beam also shows from inside
                float light = pow(facing, _EdgeSoftness) * pow(saturate(1 - input.along), _EndFade) * saturate(viewDistance / max(_NearFade, 0.001));
                light *= isFront ? 1 : _InsideStrength; // inside the beam only a hint of light, or it would hide the view
                return half4(_Color.rgb * (light * _Strength), 1);
            }
            ENDHLSL
        }
    }
}
