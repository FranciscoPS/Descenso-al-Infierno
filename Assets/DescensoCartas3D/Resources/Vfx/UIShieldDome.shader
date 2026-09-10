// Hexagonal barrier drawn over a card: a circular dome with a bright rim and a
// hex lattice that lights up when the shield is granted or absorbs a hit.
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
        _LineWidth ("Line Width", Float) = 0.08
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
                float edge = HexEdge(rotated * _Scale * 0.5);
                float lattice = smoothstep(0.5 - _LineWidth, 0.5, edge);
                float dome = 1.0 - smoothstep(0.78, 0.86, r);
                float rim = (1.0 - smoothstep(0.0, 0.07, abs(r - 0.8))) + exp(-abs(r - 0.8) / 0.1) * 0.6;
                float shading = 0.35 + 0.65 * saturate(1.0 - r * 0.9);
                float pulse = 0.7 + 0.3 * sin(_Time.y * 4.0 + r * 9.0);
                float cellGlow = smoothstep(0.62, 0.9, HexEdge(rotated * _Scale * 0.5 + 0.03)) * 0.25;
                float crackLines = smoothstep(0.42, 0.5, edge) * _Crack;
                float3 color = i.color.rgb * (dome * (0.22 * shading + lattice * 0.55 * pulse + cellGlow) + rim * 0.9)
                    + _CoreColor.rgb * (rim * 0.5 + crackLines * 1.6 + dome * _Crack * 0.6);
                float alpha = saturate(dome * (0.22 + lattice * 0.5 + cellGlow + _Crack * 0.5) + rim * 0.7);
                alpha *= _Fade * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(color * alpha, alpha * 0.4);
            }
            ENDCG
        }
    }
}
