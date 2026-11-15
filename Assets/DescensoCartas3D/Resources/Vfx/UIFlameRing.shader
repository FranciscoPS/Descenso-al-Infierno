// Corona de llamas planas alrededor de la carta que actúa (Belmont's Curse: el fuego es una fila de
// lenguas amarillas con núcleo crema y borde nítido). Anillo base fino, lenguas que suben y bajan por
// separado y giran con _Angle. Sin degradados: dos tonos y bordes con antialias de un píxel.
Shader "Descenso/UI/FlameRing"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Flame Color", Color) = (1, 0.62, 0.2, 1)
        _CoreColor ("Core Color", Color) = (1, 0.96, 0.82, 1)
        _Fade ("Fade", Range(0, 1)) = 1
        _Angle ("Angle (radians)", Float) = 0
        _Tongues ("Tongues", Float) = 12
        _InnerRadius ("Inner Radius", Float) = 0.28
        _Height ("Tongue Height", Float) = 0.2
        _Seed ("Seed", Float) = 0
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
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            fixed4 _Color;
            fixed4 _CoreColor;
            float _Fade;
            float _Angle;
            float _Tongues;
            float _InnerRadius;
            float _Height;
            float _Seed;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float r = length(p) * 2.0;
                float a = atan2(p.y, p.x) + _Angle;
                float slot = a * _Tongues / 6.2831853;
                float k = floor(slot);
                float u = frac(slot) - 0.5;
                float t = _Time.y;
                // Cada lengua respira con su propia fase; una segunda onda rápida la hace parpadear.
                float h = _Height * (0.55 + 0.45 * sin(t * 5.5 + k * 1.9 + _Seed)) * (0.9 + 0.1 * sin(t * 11.0 + k * 3.1));
                // Concave sides: pointed tongues, not round petals.
                float shape = pow(saturate(1.0 - abs(u) * 2.0), 0.65);
                float top = _InnerRadius + h * shape;
                float coreTop = _InnerRadius + h * 0.48 * shape;
                float baseRadius = _InnerRadius - 0.05;
                float aa = fwidth(r) * 1.5;

                float body = smoothstep(top + aa, top - aa, r) * smoothstep(baseRadius - aa, baseRadius + aa, r);
                float core = smoothstep(coreTop + aa, coreTop - aa, r) * smoothstep(baseRadius + 0.02 - aa, baseRadius + 0.02 + aa, r);
                float ring = 1.0 - smoothstep(0.010, 0.010 + aa, abs(r - baseRadius));

                float3 color = lerp(_Color.rgb, _CoreColor.rgb, core);
                color = lerp(color, _CoreColor.rgb, ring * 0.6);
                float alpha = saturate(max(body, ring)) * _Fade * i.color.a;
                return fixed4(color * i.color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
