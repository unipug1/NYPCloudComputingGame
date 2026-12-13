Shader "UI/Pixel Grid Transition"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Progress ("Progress (0=open, 1=closed, 2=open)", Range(0, 2)) = 0
        _FillColor ("Fill Color", Color) = (0.043, 0.059, 0.110, 1)
        _EdgeColor ("Edge Highlight", Color) = (0.961, 0.753, 0.290, 1)
        _TileCols ("Grid Columns", Float) = 20
        _PixelRes ("Virtual Pixel Res", Vector) = (320, 180, 0, 0)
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
            fixed4 _EdgeColor;
            float _TileCols;
            float4 _PixelRes;
            float _CanvasAspect;
            float _WipeTime;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_Progress <= 0.001 || _Progress >= 1.999)
                    return fixed4(0, 0, 0, 0);

                // Snap UV strictly to our 320x180 virtual pixel grid -> zero sub-pixel AA!
                float2 pixUV = (floor(i.uv * _PixelRes.xy) + 0.5) / _PixelRes.xy;

                float aspect = _CanvasAspect > 0.0 ? _CanvasAspect : (_ScreenParams.x / max(_ScreenParams.y, 1.0));
                float cols = max(_TileCols, 8.0);
                float rows = max(round(cols / aspect), 4.0);

                float2 grid = pixUV * float2(cols, rows);
                float2 cellId = floor(grid);
                float2 cellUV = frac(grid) - 0.5;

                // Pixel diamond (Manhattan distance) inside each tile cell
                float diamond = abs(cellUV.x) + abs(cellUV.y);

                // Diagonal wave sweep across screen (0 at top-left -> 1 at bottom-right)
                float sweep = (cellId.x / cols) * 0.65 + (1.0 - cellId.y / rows) * 0.35;

                float t;
                if (_Progress <= 1.0)
                {
                    // Closing: diamonds grow from 0 -> 1.05 across the diagonal sweep
                    t = (_Progress * 1.65) - sweep * 0.65;
                }
                else
                {
                    // Opening: diamonds shrink from 1.05 -> 0 across the same sweep
                    float p = _Progress - 1.0;
                    t = 1.0 - ((p * 1.65) - sweep * 0.65);
                }

                // Crisp stepped threshold (100% hard pixel edge!)
                float radius = saturate(t) * 1.05;
                float inside = step(diamond, radius);
                if (inside < 0.5) return fixed4(0, 0, 0, 0);

                // Subtle Amber pixel rim on growing/shrinking diamonds (not when fully covered)
                float isRim = step(radius - 0.14, diamond) * step(radius, 0.98) * step(0.08, radius);
                fixed3 col = lerp(_FillColor.rgb, _EdgeColor.rgb, isRim);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
