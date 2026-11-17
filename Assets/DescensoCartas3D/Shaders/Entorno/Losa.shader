// Losa pintada: la ilustración de la plataforma (tinta y tonos planos ya pintados en la textura), recortada por
// su alfa, con las incrustaciones de la máscara de emisión latiendo (R = cian del sello, G = oro del borde).
Shader "Descenso/Entorno/Losa"
{
    Properties
    {
        _MainTex ("Pintura (alfa = recorte)", 2D) = "white" {}
        _Color ("Tinte", Color) = (1, 1, 1, 1)
        _Cutoff ("Recorte", Range(0, 1)) = 0.5
        _EmisionTex ("Mascara de emision (R, G)", 2D) = "black" {}
        _ColorEmisionA ("Emision R (sello)", Color) = (0.36, 0.91, 0.85, 1)
        _ColorEmisionB ("Emision G (borde)", Color) = (0.96, 0.78, 0.36, 1)
        _FuerzaEmision ("Fuerza de la emision", Range(0, 3)) = 1
        _Pulso ("Velocidad del latido", Range(0, 6)) = 1.2
        _PulsoMin ("Minimo del latido", Range(0, 1)) = 0.55
        _SombraBorde ("Oscurecer hacia el canto", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _EmisionTex;
            fixed4 _Color, _ColorEmisionA, _ColorEmisionB;
            float _Cutoff, _FuerzaEmision, _Pulso, _PulsoMin, _SombraBorde;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                clip(c.a - _Cutoff);
                fixed3 col = c.rgb * _Color.rgb;
                float r = length(i.uv - 0.5) * 2.0;
                col *= 1.0 - _SombraBorde * smoothstep(0.55, 0.95, r);
                fixed4 e = tex2D(_EmisionTex, i.uv);
                float pulse = lerp(_PulsoMin, 1.0, 0.5 + 0.5 * sin(_Time.y * _Pulso));
                col += (e.r * _ColorEmisionA.rgb + e.g * _ColorEmisionB.rgb * 0.6) * (_FuerzaEmision * pulse);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback "Transparent/Cutout/VertexLit"
}
