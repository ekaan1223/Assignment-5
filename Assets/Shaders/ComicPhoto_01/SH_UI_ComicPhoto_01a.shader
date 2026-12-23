// Draws a photo or a video like a panel of a comic book: few flat colours, black ink, halftone dots and a crooked frame.
// The photo itself is not changed. For a RawImage that shows the middle square of a picture (BriefingScreen).
Shader "POW/ComicPhoto_01a"
{
    Properties
    {
        [PerRendererData] _MainTex ("Photo", 2D) = "white" {}

        [Header(Colours from dark to light)]
        _InkColor ("Ink", Color) = (0.04, 0.03, 0.07, 1)
        _ShadowColor ("Shadow", Color) = (0.23, 0.14, 0.38, 1)
        _MiddleColor ("Middle", Color) = (0.87, 0.38, 0.2, 1)
        _LightColor ("Light", Color) = (1, 0.84, 0.42, 1)
        _PhotoColor ("Colour of the photo itself", Range(0, 1)) = 0.2

        [Header(How bright a place must be)]
        _InkLevel ("Ink ends", Range(0, 1)) = 0.17
        _ShadowLevel ("Shadow ends", Range(0, 1)) = 0.42
        _LightLevel ("Light starts", Range(0, 1)) = 0.62
        _Contrast ("Contrast of details", Range(0, 2)) = 0.8

        [Header(Drawing)]
        _Paint ("Size of the flat areas", Range(0, 8)) = 4
        _LineStart ("Ink lines (less means more lines)", Range(0.02, 1)) = 0.22
        _LineWidth ("Width of the ink lines", Range(0.5, 6)) = 2.5
        _Dots ("Dots across the panel", Range(10, 120)) = 46

        [Header(Frame)]
        _GutterColor ("Outside the panel", Color) = (0.78, 0.06, 0.1, 1)
        _FrameInk ("Width of the frame", Range(0, 0.1)) = 0.022
        _Crooked ("How crooked", Range(0, 0.15)) = 0.055

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _InkColor, _ShadowColor, _MiddleColor, _LightColor, _GutterColor;
            float _PhotoColor, _InkLevel, _ShadowLevel, _LightLevel, _Contrast;
            float _Paint, _LineStart, _LineWidth, _Dots, _FrameInk, _Crooked;

            struct Input
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vertex(Input input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            // As bright as the eye sees it, not as the light is counted.
            float Brightness(float3 color)
            {
                return sqrt(saturate(dot(color, float3(0.3, 0.59, 0.11))));
            }

            float3 Photo(float2 uv, float level)
            {
                return tex2Dlod(_MainTex, float4(uv, 0, level)).rgb;
            }

            // The calmest of the four corners around the point: flat areas with sharp edges, like paint (Kuwahara).
            float3 Painted(float2 uv, float2 pixel, float level)
            {
                float3 best = 0;
                float calmest = 1000;
                for (int corner = 0; corner < 4; corner++)
                {
                    float2 side = float2(corner % 2 == 0 ? -1 : 1, corner < 2 ? -1 : 1);
                    float3 sum = 0;
                    float brightness = 0;
                    float squares = 0;
                    for (int x = 0; x < 3; x++)
                    {
                        for (int y = 0; y < 3; y++)
                        {
                            float3 color = Photo(uv + side * float2(x, y) * pixel * _Paint, level);
                            float one = Brightness(color);
                            sum += color;
                            brightness += one;
                            squares += one * one;
                        }
                    }
                    brightness /= 9;
                    float noise = squares / 9 - brightness * brightness;
                    if (noise < calmest)
                    {
                        calmest = noise;
                        best = sum / 9;
                    }
                }
                return best;
            }

            // Round dots in slanted rows. amount 0 = none, 1 = they fill everything.
            float Dots(float2 place, float amount)
            {
                float2 turned = float2(place.x + place.y, place.y - place.x) * 0.7071 * _Dots;
                float distance = length(frac(turned) - 0.5);
                float radius = sqrt(saturate(amount)) * 0.72;
                float soft = max(fwidth(turned.x), 0.001);
                return amount <= 0 ? 0 : smoothstep(radius + soft, radius - soft, distance);
            }

            fixed4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                // The middle square of the photo is 0-1, whatever shape the photo has.
                float shortSide = min(_MainTex_TexelSize.z, _MainTex_TexelSize.w);
                float2 place = (uv - 0.5) * _MainTex_TexelSize.zw / shortSide + 0.5;
                float2 pixel = float2(1, 1) / 900 * shortSide * _MainTex_TexelSize.xy; // sizes fit a photo 900 wide

                float2 texels = float2(length(ddx(uv * _MainTex_TexelSize.zw)), length(ddy(uv * _MainTex_TexelSize.zw)));
                float level = max(0, log2(max(max(texels.x, texels.y), 0.001)) - 0.5);

                float3 color = Painted(uv, pixel, level);
                float bright = Brightness(color);
                float around = Brightness(Photo(uv, level + 4.5));
                bright = saturate(bright + (bright - around) * _Contrast);

                // Flat colours. Toward the next colour come dots, as in old printed comics.
                float inShadow = (bright - _InkLevel) / max(0.01, _ShadowLevel - _InkLevel);
                float inMiddle = (bright - _ShadowLevel) / max(0.01, _LightLevel - _ShadowLevel);
                float3 paint = lerp(_ShadowColor.rgb, _MiddleColor.rgb, Dots(place, (inShadow - 0.45) * 0.9));
                if (inMiddle > 0) paint = lerp(_MiddleColor.rgb, _LightColor.rgb, Dots(place, (inMiddle - 0.35) * 0.9));
                if (inMiddle > 1) paint = _LightColor.rgb;
                float3 own = color / max(0.02, dot(color, float3(0.3, 0.59, 0.11))) * dot(paint, float3(0.3, 0.59, 0.11));
                paint = lerp(paint, saturate(own), _PhotoColor);

                // Ink where it is dark, and along the edges.
                float2 step = pixel * _LineWidth;
                float left = Brightness(Photo(uv - float2(step.x, 0), level + 1));
                float right = Brightness(Photo(uv + float2(step.x, 0), level + 1));
                float down = Brightness(Photo(uv - float2(0, step.y), level + 1));
                float up = Brightness(Photo(uv + float2(0, step.y), level + 1));
                float edge = length(float2(right - left, up - down));
                float ink = smoothstep(_LineStart, _LineStart * 1.5, edge);
                ink = max(ink, 1 - smoothstep(_InkLevel - 0.015, _InkLevel + 0.015, bright));
                paint = lerp(paint, _InkColor.rgb, ink);

                // The crooked frame: no side is straight.
                float4 sides = float4(
                    place.x - _Crooked * lerp(0.2, 1, place.y),
                    1 - place.x - _Crooked * lerp(1, 0.25, place.y),
                    place.y - _Crooked * lerp(0.9, 0.2, place.x),
                    1 - place.y - _Crooked * lerp(0.2, 1.1, place.x));
                float inside = min(min(sides.x, sides.y), min(sides.z, sides.w));
                float soft = max(fwidth(inside), 0.0005);
                paint = lerp(_InkColor.rgb, paint, smoothstep(_FrameInk - soft, _FrameInk + soft, inside));
                paint = lerp(_GutterColor.rgb, paint, smoothstep(-soft, soft, inside));

                return fixed4(paint, 1) * input.color;
            }
            ENDCG
        }
    }
}
