// Pieza pintada: una ilustración plana sin luz (el altar del Juez). El alfa de la textura es la máscara de lo que
// brilla. _Color es un tinte ×2 (0.5 = neutro) para que los destellos de golpe que el juego escribe en _Color
// puedan aclarar la pieza además de teñirla.
Shader "Descenso/Entorno/Pintado"
{
    Properties
    {
        _MainTex ("Pintura (alfa = mascara de brillo)", 2D) = "white" {}
        _Color ("Tinte x2 (gris medio = neutro)", Color) = (0.5, 0.5, 0.5, 1)
        _ColorBrillo ("Color del brillo", Color) = (1, 0.82, 0.45, 1)
        _FuerzaBrillo ("Fuerza del brillo", Range(0, 3)) = 0.5
        _Pulso ("Velocidad del latido", Range(0, 6)) = 1.4
        _PulsoMin ("Minimo del latido", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color, _ColorBrillo;
            float _FuerzaBrillo, _Pulso, _PulsoMin;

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
                fixed3 col = c.rgb * _Color.rgb * 2.0;
                float pulse = lerp(_PulsoMin, 1.0, 0.5 + 0.5 * sin(_Time.y * _Pulso));
                col += c.a * _ColorBrillo.rgb * (_FuerzaBrillo * pulse);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}
