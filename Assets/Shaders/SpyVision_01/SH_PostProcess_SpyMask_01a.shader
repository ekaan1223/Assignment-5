// Spy vision mask: SpyVision.cs draws the highlighted objects with this into a hidden texture (_POWSpyMask).
// R = group number, G = web pattern, B = 1 in the open / 0 behind a wall, A = how strong (plain lines get weaker far away).
// ComicInk reads it and draws the outline and colours.
Shader "POW/PostProcess/SpyMask"
{
    Properties
    {
        _WebSize ("Web Cell Size (m)", Float) = 0.45
        _WebWidth ("Web Line Width (0 to 1 of a cell)", Float) = 0.035
        _DepthBias ("Wall Check Tolerance (m)", Float) = 0.02
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "SpyMask"
            ZWrite On ZTest LEqual Cull Off Blend Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _WebSize, _WebWidth, _DepthBias;
            CBUFFER_END
            float _POWSpyGroup, _POWSpyThroughWalls, _POWSpyFadeRange;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 web : TEXCOORD0; float3 normal : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                // Object space in real metres, so the web moves together with the object.
                float3 size = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                o.web = v.positionOS.xyz * size;
                o.normal = v.normalOS;
                return o;
            }

            float2 Corner(float2 cell)
            {
                float2 h = frac(sin(float2(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)))) * 43758.5453);
                return cell + (h - 0.5) * 0.8;
            }

            float Segment(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                return length(pa - ba * saturate(dot(pa, ba) / dot(ba, ba)));
            }

            // Uneven triangle net: a grid with shaken corners, plus one diagonal in each cell.
            float Web(float2 p, float pixel)
            {
                float2 cell = floor(p);
                float d = 1;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 c = cell + float2(x, y);
                    float2 a = Corner(c);
                    d = min(d, min(Segment(p, a, Corner(c + float2(1, 0))), min(Segment(p, a, Corner(c + float2(0, 1))), Segment(p, a, Corner(c + 1)))));
                }
                return 1 - smoothstep(_WebWidth * 0.5, _WebWidth * 0.5 + max(pixel, 0.01) * 1.5, d);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.positionCS.xy / _ScaledScreenParams.xy;
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float own = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float open = own <= scene + _DepthBias + own * 0.002;
                float strength = _POWSpyFadeRange > 0 ? 1 - smoothstep(_POWSpyFadeRange * 0.6, _POWSpyFadeRange, own) : 1;
                clip(min(open + _POWSpyThroughWalls - 0.5, strength - 0.01));

                float3 n = abs(i.normal);
                float2 p = n.y > n.x && n.y > n.z ? i.web.xz : (n.x > n.z ? i.web.zy : i.web.xy);
                p /= max(_WebSize, 0.01);
                float web = Web(p, max(length(ddx(p)), length(ddy(p))));
                return float4(_POWSpyGroup / 255.0, web, open, strength);
            }
            ENDHLSL
        }
    }
}
