// Escudo plano, como una vidriera: disco tenue, borde grueso y duro, un hilo interior y una celosía
// hexagonal fina. Al recibir un golpe (_Crack) se enciende entero y le salen grietas radiales.
Shader "Descenso/UI/ShieldDome"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Shield Color", Color) = (0.35,0.75,1,1)
        _CoreColor ("Rim Color", Color) = (0.85,0.95,1,1)
        _Fade ("Fade", Range(0, 1)) = 1
        _Crack ("Hit Flash", Range(0, 1)) = 0
        _Angle ("Angle (radians)", Float) = 0
        _Scale ("Hex Scale", Float) = 7
        _LineWidth ("Line Width", Float) = 0.04
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; float4 worldPosition : TEXCOORD1; };

            fixed4 _Color;
            fixed4 _CoreColor;
            float _Fade;
            float _Crack;
            float _Angle;
            float _Scale;
            float _LineWidth;
            float4 _ClipRect;

            float2 Modulo(float2 value, float2 size) { return value - size * floor(value / size); }

            float HexEdge(float2 uv)
            {
                const float2 r = float2(1.0, 1.7320508);
                float2 h = r * 0.5;
                float2 a = Modulo(uv, r) - h;
                float2 b = Modulo(uv - h, r) - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                return max(abs(gv.x) * 0.8660254 + abs(gv.y) * 0.5, abs(gv.y));
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = (i.texcoord - 0.5) * 2.0;
                float r = length(p);
                float s = sin(_Angle);
                float c = cos(_Angle);
                float2 rotated = float2(p.x * c - p.y * s, p.x * s + p.y * c);
                float aa = fwidth(r) * 1.5 + 0.003;

                float edge = HexEdge(rotated * _Scale * 0.5);
                float lattice = smoothstep(0.5 - _LineWidth * 0.5, 0.5 - _LineWidth * 0.5 + 0.03, edge);
                float dome = 1.0 - smoothstep(0.80 - aa, 0.80 + aa, r);
                float rim = 1.0 - smoothstep(0.034, 0.034 + aa, abs(r - 0.80));
                float thread = 1.0 - smoothstep(0.007, 0.007 + aa, abs(r - 0.70));

                // Grietas: siete radios finos desde el centro, solo mientras el golpe dura.
                float crackAngle = atan2(rotated.y, rotated.x);
                float crackCell = frac(crackAngle / 6.2831853 * 7.0 + 0.3);
                float crackDistance = abs(crackCell - 0.5) * max(r, 0.05) * 6.2831853 / 7.0;
                float cracks = (1.0 - smoothstep(0.012, 0.012 + aa, crackDistance)) * step(0.1, r) * dome * _Crack;

                float3 color = i.color.rgb;
                float alpha = dome * 0.22;
                alpha = max(alpha, dome * lattice * 0.40);
                float bright = saturate(rim + thread * 0.7 + cracks);
                color = lerp(color, _CoreColor.rgb, bright);
                alpha = max(alpha, bright);
                alpha = max(alpha, dome * _Crack * 0.45);
                color = lerp(color, _CoreColor.rgb, dome * _Crack * 0.5);
                alpha *= _Fade * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(color * alpha, alpha * 0.9);
            }
            ENDCG
        }
    }
}
