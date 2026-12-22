// Full-screen comic look: flattened paint, colour bands, ink shadows, hatching and black contour lines.
// Used by the "ComicInk" Full Screen Pass on PC_Renderer. All settings are on M_PostProcess_ComicInk_01a.
Shader "POW/PostProcess/ComicInk"
{
    Properties
    {
        [Header(Contour)]
        _InkColor ("Ink Color", Color) = (0.01, 0.01, 0.02, 1)
        _LineWidth ("Line Width (pixels at 1080p)", Float) = 2.2
        _LineStrength ("Line Strength", Float) = 1
        _DepthThreshold ("Depth Threshold", Float) = 0.06
        _NormalThreshold ("Normal Threshold", Float) = 0.45
        _NormalLineDistance ("Inner Line Distance (m)", Float) = 30
        _LineDistance ("Outer Line Distance (m)", Float) = 60

        [Header(Paint)]
        _PaintRadius ("Paint Radius (0 to 5)", Float) = 2
        _Exposure ("Exposure", Float) = 2.7
        _Saturation ("Saturation", Float) = 1.25
        _Bands ("Color Bands", Float) = 5
        _BandSoftness ("Band Softness", Float) = 0.18

        [Header(Ink Shadows)]
        _InkLevel ("Ink Shadow Level", Float) = 0.13
        _HatchLevel ("Hatch Level", Float) = 0.24
        _HatchSpacing ("Hatch Spacing (pixels at 1080p)", Float) = 7
        _HatchStrength ("Hatch Strength", Float) = 0.7
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "ComicInk"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _InkColor;
            float _LineWidth, _LineStrength, _DepthThreshold, _NormalThreshold, _NormalLineDistance, _LineDistance;
            float _PaintRadius, _Exposure, _Saturation, _Bands, _BandSoftness;
            float _InkLevel, _HatchLevel, _HatchSpacing, _HatchStrength;
            CBUFFER_END

            float3 Src(float2 uv) { return min(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb, 8.0); }
            float Eye(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            // Kuwahara filter: picks the calmest of four neighbouring squares, so photo texture turns into flat paint.
            float3 Paint(float2 uv, float2 px, int r)
            {
                if (r < 1) return Src(uv);
                float3 best = 0; float bestVar = 1e9;
                for (int q = 0; q < 4; q++)
                {
                    float2 dir = float2(q & 1 ? 1 : -1, q & 2 ? 1 : -1);
                    float3 sum = 0, sq = 0;
                    for (int y = 0; y <= r; y++)
                    for (int x = 0; x <= r; x++)
                    {
                        float3 c = sqrt(max(Src(uv + dir * float2(x, y) * px), 0));
                        sum += c; sq += c * c;
                    }
                    float n = (r + 1) * (r + 1);
                    sum /= n; float3 v = abs(sq / n - sum * sum);
                    float var = v.r + v.g + v.b;
                    if (var < bestVar) { bestVar = var; best = sum; }
                }
                return best * best;
            }

            float Contour(float2 uv, float2 px)
            {
                float d = Eye(uv);
                if (d > _LineDistance * 1.2) d = min(d, _ProjectionParams.z);
                float2 o = px * _LineWidth * 0.5;
                float2 a = uv + float2(-o.x, -o.y), b = uv + float2(o.x, o.y), c = uv + float2(-o.x, o.y), e = uv + float2(o.x, -o.y);
                float da = Eye(a), db = Eye(b), dc = Eye(c), de = Eye(e);
                // Second difference of 1/depth is zero on any flat surface, so floors seen at a low angle draw no false lines.
                float i = 1 / d;
                float edgeD = (abs(1 / da + 1 / db - 2 * i) + abs(1 / dc + 1 / de - 2 * i)) * d;
                float nearest = min(d, min(min(da, db), min(dc, de)));
                float depthLine = smoothstep(_DepthThreshold, _DepthThreshold * 2, edgeD) * (1 - smoothstep(_LineDistance * 0.6, _LineDistance, nearest));
                float3 na = SampleSceneNormals(a), nb = SampleSceneNormals(b), nc = SampleSceneNormals(c), ne = SampleSceneNormals(e);
                float edgeN = sqrt(dot(na - nb, na - nb) + dot(nc - ne, nc - ne));
                float normalLine = smoothstep(_NormalThreshold, _NormalThreshold * 1.6, edgeN) * (1 - smoothstep(_NormalLineDistance * 0.5, _NormalLineDistance, nearest));
                return saturate(max(depthLine, normalLine) * _LineStrength);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float scale = _ScreenParams.y / 1080.0;
                float2 px = scale / _ScreenParams.xy;

                float3 col = Paint(uv, px, (int)clamp(_PaintRadius, 0, 5)) * _Exposure;
                float lum = max(Luminance(col), 1e-5);
                col = max(lerp(lum.xxx, col, _Saturation), 0);
                float v = pow(lum, 1 / 2.2);

                // Colour bands. Bright lamps (v above 1) keep their own value.
                float t = v * _Bands, f = frac(t);
                float band = (floor(t) + smoothstep(0.5 - _BandSoftness, 0.5 + _BandSoftness, f)) / _Bands;
                float target = v < 1 ? band : v;
                bool sky = SampleSceneDepth(uv) == UNITY_RAW_FAR_CLIP_VALUE;
                if (sky) target = v;
                col *= pow(max(target, 0.02), 2.2) / lum;

                // Shadows: hatching first, then solid ink. Strong gameplay colours keep their colour.
                float mx = max(col.r, max(col.g, col.b)), mn = min(col.r, min(col.g, col.b));
                float vivid = smoothstep(0.75, 0.95, (mx - mn) / max(mx, 1e-4)) * smoothstep(0.02, 0.06, mx);
                float2 p = uv * _ScreenParams.xy / scale;
                float stripe = abs(frac((p.x + p.y) / _HatchSpacing) - 0.5) * 2;
                float dark = 1 - smoothstep(_InkLevel, _HatchLevel, v);
                float hatch = smoothstep(1 - dark - 0.15, 1 - dark + 0.15, stripe) * step(0.001, dark) * _HatchStrength;
                float solid = 1 - smoothstep(_InkLevel * 0.8, _InkLevel, v);
                float ink = sky ? 0 : max(hatch, solid) * (1 - vivid);

                ink = max(ink, Contour(uv, px));
                return float4(lerp(col, _InkColor.rgb, ink), 1);
            }
            ENDHLSL
        }
    }
}
