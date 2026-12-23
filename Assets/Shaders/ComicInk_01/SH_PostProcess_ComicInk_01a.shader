// Full-screen comic look: flattened paint, colour bands, ink shadows, hatching and black contour lines.
// Used by the "ComicInk" Full Screen Pass on PC_Renderer. All settings are on M_PostProcess_ComicInk_01a.
Shader "POW/PostProcess/ComicInk"
{
    Properties
    {
        [Header(Contour)]
        _InkColor ("Ink Color", Color) = (0.01, 0.01, 0.02, 1)
        _LineWidth ("Line Width Near (pixels at 1080p)", Float) = 3.4
        _LineWidthFar ("Line Width Far (pixels at 1080p)", Float) = 1.2
        _LineWobble ("Hand Drawn Wobble (pixels)", Float) = 1.2
        _WobbleSpeed ("Wobble Redraws Per Second (0 = still)", Float) = 0
        _LineStrength ("Line Strength", Float) = 1
        _DepthThreshold ("Depth Threshold", Float) = 0.06
        _NormalThreshold ("Normal Threshold", Float) = 0.45
        _NormalLineDistance ("Inner Line Distance (m)", Float) = 30
        _LineDistance ("Outer Line Distance (m)", Float) = 60

        [Header(Texture Ink)]
        _DetailInk ("Detail Ink Strength", Float) = 0.9
        _DetailThreshold ("Detail Ink Threshold", Float) = 0.16
        _DetailRadius ("Detail Ink Radius (pixels)", Float) = 5
        _DetailDistance ("Detail Ink Distance (m)", Float) = 28

        [Header(Paint)]
        _PaintRadius ("Paint Radius (0 to 5)", Float) = 3
        _Exposure ("Exposure", Float) = 3.8
        _Saturation ("Saturation", Float) = 1.1
        _Bands ("Color Bands", Float) = 4.5
        _BandSoftness ("Band Softness", Float) = 0.08

        [Header(Print)]
        _ShadowTint ("Shadow Tint", Color) = (0.8, 0.98, 1.05, 1)
        _LightTint ("Light Tint", Color) = (1.18, 1.0, 0.78, 1)
        _TintStrength ("Tint Strength", Float) = 0.6
        _DotStrength ("Halftone Dot Strength", Float) = 0.4
        _DotSpacing ("Halftone Dot Spacing (pixels at 1080p)", Float) = 9

        [Header(Panel Frame)]
        _GutterColor ("Gutter Color", Color) = (0.42, 0.02, 0.04, 1)
        _GutterWidth ("Gutter Width (pixels at 1080p, 0 = off)", Float) = 16
        _BorderWidth ("Panel Border Width (pixels at 1080p)", Float) = 6

        [Header(Ink Shadows)]
        _InkLevel ("Ink Shadow Level", Float) = 0.13
        _HatchLevel ("Hatch Level", Float) = 0.24
        _HatchSpacing ("Hatch Spacing (pixels at 1080p)", Float) = 7
        _HatchStrength ("Hatch Strength", Float) = 0.7

        [Header(Slow Motion Frost)]
        _FrostGray ("Frost Grey (1 = fully grey)", Float) = 0.9
        _FrostWidth ("Frost Size (corner patches)", Float) = 0.22
        _FrostRim ("Frost Ink Edge (0 = none)", Float) = 0.6
        _FrostBlur ("Frosted Glass Blur (pixels at 1080p)", Float) = 7
        _FrostTint ("Frost Tint", Color) = (0.8, 0.92, 1, 1)
        _FrostInkBoost ("Extra Ink During Frost", Float) = 0.6

        [Header(Spy Vision)]
        _SpyGray ("World Grey (1 = fully grey)", Float) = 0.95
        _SpyBrightness ("World Brightness", Float) = 1.35
        _SpyOutline ("Outline Width (pixels at 1080p)", Float) = 3
        _SpyWeb ("Web Strength", Float) = 0.8
        _SpyTint ("Group Color On Objects", Float) = 0.3
        _SpyHidden ("Fill Behind Walls", Float) = 0.3
        _SpyGlow ("Glow Around Objects", Float) = 0.5
        _SpyGlowSize ("Glow Size (pixels at 1080p)", Float) = 14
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
            float4 _InkColor, _ShadowTint, _LightTint, _GutterColor;
            float _LineWidthFar, _LineWobble, _WobbleSpeed, _DetailInk, _DetailThreshold, _DetailRadius, _DetailDistance;
            float _TintStrength, _DotStrength, _DotSpacing, _GutterWidth, _BorderWidth;
            float _LineWidth, _LineStrength, _DepthThreshold, _NormalThreshold, _NormalLineDistance, _LineDistance;
            float _PaintRadius, _Exposure, _Saturation, _Bands, _BandSoftness;
            float _InkLevel, _HatchLevel, _HatchSpacing, _HatchStrength;
            float4 _FrostTint;
            float _FrostGray, _FrostWidth, _FrostBlur, _FrostInkBoost, _FrostRim;
            float _SpyGray, _SpyBrightness, _SpyOutline, _SpyWeb, _SpyTint, _SpyHidden, _SpyGlow, _SpyGlowSize;
            CBUFFER_END

            // Set from code (FrostOverlay) while the game is in slow motion: 0 = off, 1 = full frost.
            float _POWFrost;

            // Set from code (SpyVision): 0 = off, 1 = on. The mask holds the highlighted objects (see SH_PostProcess_SpyMask_01a).
            float _POWSpy;
            float4 _POWSpyColors[16]; // a = how strong: 1 = full, less = soft
            float _POWSpyLooks[16];   // SpyLook: 0 = full, 1 = only the outline, 2 = flat line, 3 = flat with outline and glow
            TEXTURE2D(_POWSpyMask);
            int SpyGroup(float2 uv) { return (int)round(SAMPLE_TEXTURE2D_LOD(_POWSpyMask, sampler_PointClamp, uv, 0).r * 255); }

            // Spy vision: grey world, highlighted objects keep their colour and get an outline, a web and a glow.
            float3 Spy(float3 color, float3 frosted, float2 uv, float2 px)
            {
                float4 mask = SAMPLE_TEXTURE2D_LOD(_POWSpyMask, sampler_PointClamp, uv, 0);
                int own = (int)round(mask.r * 255);
                float gray = Luminance(color);
                float3 result = lerp(frosted, gray.xxx, _SpyGray) * _SpyBrightness;
                if (own == 15) result = gray * 0.7 + 0.3;
                else if (own > 0 && _POWSpyLooks[own] != 1)
                {
                    float4 group = _POWSpyColors[own];
                    float3 inside = mask.b > 0.5 ? lerp(color, (gray * 1.5 + 0.1) * group.rgb, _SpyTint) : lerp(result, group.rgb, _SpyHidden);
                    float web = (_POWSpyLooks[own] >= 2 ? 1 : mask.g * _SpyWeb) * (mask.b > 0.5 ? 1 : 0.6);
                    result = lerp(result, lerp(inside, group.rgb * 1.3 + 0.15, web), saturate(group.a) * mask.a);
                }

                // Outline where the group changes within a few pixels; glow is a softer, wider ring on the grey world only.
                float edge = 0, glow = 0; float3 lineColor = 0, glowColor = 0;
                for (int k = 0; k < 12; k++)
                {
                    float2 d; sincos(k * 0.5236, d.y, d.x);
                    int side = SpyGroup(uv + d * px * _SpyOutline * (k % 2 ? 1 : 0.6));
                    int pick = own == 0 ? side : (own != 15 && side == 15 ? 15 : own);
                    float weight = side == own || _POWSpyLooks[side] == 2 || _POWSpyLooks[pick] == 2 ? 0 : saturate(_POWSpyColors[pick].a);
                    edge += weight; lineColor += _POWSpyColors[pick].rgb * weight;
                    int halo = own == 0 ? SpyGroup(uv + d * px * _SpyGlowSize * (0.35 + 0.65 * (k % 3) / 2.0)) : 0;
                    if (halo > 0 && halo < 15 && (_POWSpyLooks[halo] == 0 || _POWSpyLooks[halo] == 3)) { glow += 1; glowColor += _POWSpyColors[halo].rgb * saturate(_POWSpyColors[halo].a); }
                }
                if (glow > 0) result += glowColor / 12 * _SpyGlow;
                if (edge > 0) result = lerp(result, lineColor / edge * 1.4, saturate(edge / 3));
                return result;
            }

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

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                #define H(q) frac(sin(dot(q, float2(127.1, 311.7))) * 43758.5453)
                return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y);
            }

            float LogLum(float2 uv) { return log2(Luminance(Src(uv)) + 0.004); }

            // Inks thin dark details of the texture itself: mortar between stones, gaps between planks, folds in cloth.
            float DetailInk(float2 uv, float2 px, float eye)
            {
                float centre = 0, around = 0;
                for (int k = 0; k < 4; k++)
                {
                    float2 d = float2(k & 1 ? 0.7 : -0.7, k & 2 ? 0.7 : -0.7);
                    centre += LogLum(uv + d * px);
                    around += LogLum(uv + d * px * _DetailRadius * 1.4) + LogLum(uv + float2(k < 2 ? d.x + d.y : 0, k < 2 ? 0 : d.x + d.y) * px * _DetailRadius * 1.4);
                }
                float diff = around / 8 - centre / 4;
                return smoothstep(_DetailThreshold, _DetailThreshold * 2, diff) * _DetailInk * (1 - smoothstep(_DetailDistance * 0.4, _DetailDistance, eye));
            }

            float Contour(float2 uv, float2 px)
            {
                float d = Eye(uv);
                if (d > _LineDistance * 1.2) d = min(d, _ProjectionParams.z);
                float w = lerp(_LineWidth, _LineWidthFar, saturate(d / 25));
                w *= 0.7 + 0.6 * Noise(uv / px / 40);
                float2 o = px * w * 0.5;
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


                // Printed colour: cool shadows, warm lights, and dots where one colour band turns into the next.
                float3 tint = lerp(_ShadowTint.rgb, _LightTint.rgb, smoothstep(0.25, 0.75, v));
                col *= lerp(1, tint, _TintStrength * (1 - vivid));
                float2 g = float2(p.x + p.y, p.x - p.y) * 0.7071 / _DotSpacing;
                float dotSize = saturate(1 - abs(f - 0.5) * 2) * 0.62;
                float dots = 1 - smoothstep(dotSize - 0.12, dotSize + 0.12, length(frac(g) - 0.5) * 1.6);
                if (!sky) col *= 1 - dots * _DotStrength * (1 - dark) * step(v, 1);

                // Slightly shaky sampling makes the contour look drawn by hand.
                float beat = floor(_Time.y * _WobbleSpeed) * 17.3;
                float2 shake = (float2(Noise(p / 22 + beat), Noise(p / 22 + 91.7 + beat)) - 0.5) * 2 * _LineWobble * px;
                if (!sky) ink = max(ink, DetailInk(uv, px, Eye(uv)) * (1 - vivid));
                ink = max(ink, Contour(uv + shake, px));

                // Slow motion: heavier ink and a greyer picture.
                ink = saturate(ink * (1 + _POWFrost * _FrostInkBoost));
                float3 result = lerp(col, _InkColor.rgb, ink);
                float3 inked = result;
                result = lerp(Luminance(result).xxx, result, 1 - _POWFrost * _FrostGray);
                if (_POWSpy > 0.001) result = lerp(result, Spy(inked, result, uv, px), _POWSpy);

                // Slow motion: natural frost growing from the four corners (and a few small patches on the left/right edges),
                // leaving the middle of the view open. Costs nothing while time runs normally.
                if (_POWFrost > 0.001)
                {
                    float aspect = _ScreenParams.x / _ScreenParams.y;
                    float2 q = float2(uv.x * aspect, uv.y);
                    float radius = max(_FrostWidth * 1.2, 1e-3);
                    float cornerDist = min(min(length(q), length(q - float2(aspect, 0))), min(length(q - float2(0, 1)), length(q - float2(aspect, 1))));
                    float corner = 1 - cornerDist / radius;
                    float sideDist = min(uv.x, 1 - uv.x) * aspect;
                    float bulge = smoothstep(0.55, 0.8, Noise(float2(uv.y * 5, uv.x < 0.5 ? 3 : 11)));
                    // Rows without a bulge get a big minus, so nothing grows there.
                    float side = 1 - sideDist / (radius * 0.35) - (1 - bulge) * 2;
                    float n = Noise(p / 80) * 0.7 + Noise(p / 24) * 0.3;
                    float depth = max(corner, side) + (n - 0.5) * 0.45 - (1 - saturate(_POWFrost));
                    // Hard limit: frost never reaches further in than this, whatever the noise does.
                    if (min(cornerDist, sideDist) > radius * 1.3) depth = -1;
                    if (depth > -0.02)
                    {
                        float mask = smoothstep(0, 0.06, depth);
                        float opacity = mask * lerp(0.5, 0.85, saturate(depth * 3));
                        float2 j = (float2(Noise(p * 0.9), Noise(p * 0.9 + 37.1)) - 0.5) * 2 * _FrostBlur * px;
                        float3 glass = (Src(uv + j) + Src(uv - j.yx)) * 0.5 * _Exposure;
                        glass = lerp(Luminance(glass).xxx, glass, 0.3) * 0.65 + _FrostTint.rgb * 0.45;
                        // Fine feathery ice crystals instead of streaks.
                        float feather = pow(Noise(p / 3 + n * 20), 4);
                        glass = lerp(glass, 1, feather * 0.4);
                        result = lerp(result, glass, opacity);
                        // Thin ink line along the frost edge, for the comic look.
                        float rim = (1 - smoothstep(0, 0.012, abs(depth - 0.006))) * _FrostRim;
                        result = lerp(result, _InkColor.rgb, rim);
                    }
                }
                float2 size = _ScreenParams.xy / scale;
                float edge = min(min(p.x, size.x - p.x), min(p.y, size.y - p.y)) + (Noise(p / 30) - 0.5) * 2;
                if (_GutterWidth > 0)
                {
                    result = lerp(_InkColor.rgb, result, smoothstep(-0.7, 0.7, edge - _GutterWidth - _BorderWidth));
                    result = lerp(_GutterColor.rgb, result, smoothstep(-0.7, 0.7, edge - _GutterWidth));
                }
                return float4(result, 1);
            }
            ENDHLSL
        }
    }
}
