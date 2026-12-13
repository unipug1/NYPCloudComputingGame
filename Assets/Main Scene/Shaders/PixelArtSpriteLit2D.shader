Shader "Custom/URP2D/PixelArtSpriteLit2D"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        _LightSteps("Pixel Light Steps", Range(2, 12)) = 5.0
        _DitherStrength("Pixel Dither Strength", Range(0, 1)) = 0.28
        _PixelScale("Dither Pixel Size", Range(1, 8)) = 3.0
        _ShadowTint("Shadow Hue Tint", Color) = (0.14, 0.19, 0.36, 1)
        _ShadowTintAmount("Shadow Tint Strength", Range(0, 1)) = 0.35
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment LitFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _LightSteps;
                half _DitherStrength;
                half _PixelScale;
                half4 _ShadowTint;
                half _ShadowTintAmount;
            CBUFFER_END

            Varyings LitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            // Crisp 2x2 Bayer ordered dither pattern snapped to screen pixel blocks
            half Bayer2x2(float2 screenPos, half pixSize)
            {
                int2 p = int2(floor(screenPos / max(pixSize, 1.0)));
                int idx = (p.x & 1) + ((p.y & 1) << 1);
                // Matrix: [0, 2; 3, 1] / 4 - 0.5  => [-0.375, +0.125, +0.375, -0.125]
                half m = (idx == 0) ? -0.375h : (idx == 1 ? 0.125h : (idx == 2 ? 0.375h : -0.125h));
                return m;
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                half4 main = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                if (main.a <= 0.001h) return half4(0, 0, 0, 0);

                // Full URP 2D lighting (includes NormalMap reaction + 2D Shadows + all Light2Ds!)
                half4 lit = CommonLitFragment(input, input.color);

                // Extract incoming per-pixel lighting vector safely
                half3 safeBase = max(main.rgb, half3(0.015h, 0.015h, 0.015h));
                half3 lightRGB = clamp(lit.rgb / safeBase, half3(0, 0, 0), half3(2.2h, 2.2h, 2.2h));

                // Pixel-art stylized cel-quantization with crisp Bayer 2x2 pixel dithering
                half lum = dot(lightRGB, half3(0.299h, 0.587h, 0.114h));
                half steps = max(_LightSteps, 2.0h);
                half dither = Bayer2x2(input.positionCS.xy, _PixelScale) * _DitherStrength;
                half steppedLum = floor(max(0.0h, lum * steps + dither) + 0.5h) / steps;

                // Keep rich colored light hues (warm lamps / cyan server glow) while snapping brightness into crisp steps
                half lumRatio = lum > 0.004h ? (steppedLum / lum) : 0.0h;
                half3 quantLight = lightRGB * lerp(1.0h, lumRatio, 0.88h);

                // Subtle cool-navy shadow hue shift so dark rooms feel stylized & atmospheric instead of muddy grey
                half shadowMask = saturate(1.0h - steppedLum * 1.15h);
                half3 styledLight = lerp(quantLight, max(quantLight, _ShadowTint.rgb * 1.65h), shadowMask * _ShadowTintAmount);

                half3 finalRgb = main.rgb * styledLight;
                return half4(finalRgb, main.a);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NormalsRenderingVertex
            #pragma fragment NormalsRenderingFragment

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _LightSteps;
                half _DitherStrength;
                half _PixelScale;
                half4 _ShadowTint;
                half _ShadowTintAmount;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
                return CommonNormalsFragment(input, input.color);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue" = "Transparent" "RenderType" = "Transparent" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _LightSteps;
                half _DitherStrength;
                half _PixelScale;
                half4 _ShadowTint;
                half _ShadowTintAmount;
            CBUFFER_END

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                return CommonUnlitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
