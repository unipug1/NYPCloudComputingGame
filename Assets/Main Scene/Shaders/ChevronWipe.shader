Shader "UI/Chevron Wipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Progress ("Progress", Range(0, 2)) = 0
        _FillColor ("Fill Color", Color) = (0.043, 0.059, 0.110, 1)
        _OutlineColor ("Edge Accent Color", Color) = (0.961, 0.753, 0.290, 1)
        _TileCols ("Grid Columns", Float) = 20
        [HideInInspector] _CanvasAspect ("Canvas Aspect", Float) = 1.777778
        [HideInInspector] _WipeTime ("Wipe Time", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Progress;
            fixed4 _FillColor;
            fixed4 _OutlineColor;
            float _TileCols;
            float _CanvasAspect;
            float _WipeTime;

            struct VertexInput { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct FragmentInput { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            FragmentInput vert(VertexInput input)
            {
                FragmentInput o;
                o.position = UnityObjectToClipPos(input.vertex);
                o.uv = input.uv;
                return o;
            }

            fixed4 frag(FragmentInput input) : SV_Target
            {
                if (_Progress <= 0.001 || _Progress >= 1.999)
                    return fixed4(0, 0, 0, 0);

                // Snap strictly to 320x180 pixel grid -> crisp pixel-art door/teleport wipe!
                float2 pixRes = float2(320.0, 180.0);
                float2 pixUV = (floor(input.uv * pixRes) + 0.5) / pixRes;

                float aspect = _CanvasAspect > 0.0 ? _CanvasAspect : (_ScreenParams.x / max(_ScreenParams.y, 1.0));
                float cols = max(_TileCols, 12.0);
                float rows = max(round(cols / aspect), 6.0);

                float2 grid = pixUV * float2(cols, rows);
                float2 cellId = floor(grid);
                float2 cellUV = frac(grid) - 0.5;

                // Crisp pixel diamond dissolve sweeping left-to-right + slightly diagonal
                float diamond = abs(cellUV.x) + abs(cellUV.y);
                float sweep = (cellId.x / cols) * 0.72 + (1.0 - cellId.y / rows) * 0.28;

                float t;
                if (_Progress <= 1.0)
                    t = (_Progress * 1.65) - sweep * 0.65;
                else
                    t = 1.0 - (((_Progress - 1.0) * 1.65) - sweep * 0.65);

                float radius = saturate(t) * 1.05;
                if (step(diamond, radius) < 0.5) return fixed4(0, 0, 0, 0);

                // Deep Ink Navy fill (#0B0F1C) with Amber pixel leading edge (#F5C04A)
                fixed3 navy = fixed3(0.043, 0.059, 0.110);
                fixed3 amber = fixed3(0.961, 0.753, 0.290);
                float rim = step(radius - 0.15, diamond) * step(radius, 0.98) * step(0.08, radius);
                return fixed4(lerp(navy, amber, rim), 1.0);
            }
            ENDCG
        }
    }
}
