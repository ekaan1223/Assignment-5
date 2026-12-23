// For the markers of spy vision: lines on edges Bond can climb, frames around hidden ways.
// Nothing draws this in the normal picture. SpyVision.cs draws the markers into its mask (SH_PostProcess_SpyMask_01a),
// so they can only be seen while spy vision is on.
Shader "POW/SpyVision/Marker"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Marker"
            Tags { "LightMode" = "POWSpyMarker" } // no camera asks for a pass with this name
            ZWrite Off ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float4 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position.xyz); }
            float4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
