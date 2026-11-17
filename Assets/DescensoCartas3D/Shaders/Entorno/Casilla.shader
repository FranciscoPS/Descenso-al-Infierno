// Casilla pintada: hueco tallado con cantoneras de oro. BoardSlot escribe el estado en _Color (reposo, válida,
// encima, especial) y la casilla lo muestra donde importa: la incrustación (alfa de la textura) se enciende de
// ese color y el fondo del hueco se lava con él. _EmissionColor (también de BoardSlot) dice cuánta energía hay.
Shader "Descenso/Entorno/Casilla"
{
    Properties
    {
        _MainTex ("Pintura (alfa = incrustacion)", 2D) = "white" {}
        _Color ("Color de estado (lo escribe BoardSlot)", Color) = (0.1, 0.3, 0.3, 1)
        _EmissionColor ("Energia (lo escribe BoardSlot)", Color) = (0, 0, 0, 1)
        _Brillo ("Brillo de la incrustacion", Range(0, 4)) = 1.6
        _Lavado ("Lavado del hueco", Range(0, 1)) = 0.55
        _LavadoReposo ("Lavado sin energia", Range(0, 1)) = 0.12
        _Hueco ("Medio lado del hueco (uv)", Range(0.2, 0.5)) = 0.385
        _Pulso ("Velocidad del latido", Range(0, 8)) = 2.2
    }

    SubShader
    {
        Tags { "Queue" = "Geometry+1" "RenderType" = "Opaque" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color, _EmissionColor;
            float _Brillo, _Lavado, _LavadoReposo, _Hueco, _Pulso;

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
                float energy = saturate(max(_EmissionColor.r, max(_EmissionColor.g, _EmissionColor.b)) * 3.0);
                float2 d = abs(i.uv - 0.5);
                float recess = 1.0 - smoothstep(_Hueco - 0.012, _Hueco + 0.004, max(d.x, d.y));
                float wash = recess * lerp(_LavadoReposo, _Lavado, energy);
                // El lavado conserva la tinta: mezcla hacia el color de estado sin tocar los trazos oscuros.
                float lum = dot(c.rgb, float3(0.3, 0.59, 0.11));
                fixed3 col = lerp(c.rgb, _Color.rgb * (0.35 + 1.5 * lum), wash);
                float pulse = 0.82 + 0.18 * sin(_Time.y * _Pulso);
                col += c.a * _Color.rgb * (_Brillo * (0.45 + 0.75 * energy) * pulse);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}
