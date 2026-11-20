// Pieza en tonos sólidos sin luz (DAI-24): la cara de la carta del Juez (el altar, Altar_Caja). Sin textura ni dibujo
// (ya no hay balanza ni rombo): tres zonas planas calculadas por UV, de fuera adentro, marco (_ColorMarco; también los
// cantos de la caja, cuyas UV caen en esa zona) | filete (_ColorFilete, el único que brilla) | fondo (_ColorFondo).
// _Color es un tinte x2 (0.5 = neutro) para que los destellos de golpe que el juego escribe en _Color (CombatantVisualFx,
// con un MaterialPropertyBlock) puedan aclarar la pieza además de teñirla: ese nombre y esa convención no cambian.
// El filete late con _ColorBrillo, sumado después del tinte.
//
// Destino: Built-in Render Pipeline, una pasada opaca, sin texturas ni palabras clave. El color va en half: el tinte x2
// y el brillo del filete pueden pasar de 2.
Shader "Descenso/Entorno/Pintado"
{
    Properties
    {
        [Header(Zonas)]
        _Color ("Tinte x2 (gris medio = neutro)", Color) = (0.5, 0.5, 0.5, 1)
        _ColorFondo ("Fondo", Color) = (0.72, 0.10, 0.18, 1)
        _ColorFilete ("Filete", Color) = (0.70, 0.50, 0.16, 1)
        _ColorMarco ("Marco y cantos", Color) = (0.12, 0.33, 0.33, 1)
        _ColorBrillo ("Color del brillo del filete", Color) = (1, 0.82, 0.45, 1)
        [Header(Medidas (uv))]
        _AnchoMarco ("Ancho del marco (uv)", Range(0, 0.3)) = 0.07
        _AnchoFilete ("Ancho del filete (uv)", Range(0, 0.15)) = 0.04
        [Header(Latido del filete)]
        _FuerzaBrillo ("Fuerza del brillo", Range(0, 3)) = 0.12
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

            fixed4 _Color, _ColorFondo, _ColorFilete, _ColorMarco, _ColorBrillo;
            float _AnchoMarco, _AnchoFilete, _FuerzaBrillo, _Pulso, _PulsoMin;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                // Distancia al borde del cuadrado de UV (0 en el borde, 0.5 en el centro).
                float2 d = 0.5 - abs(i.uv - 0.5);
                float aBorde = min(d.x, d.y);
                float enFilete = step(_AnchoMarco, aBorde) * step(aBorde, _AnchoMarco + _AnchoFilete);
                float enFondo = step(_AnchoMarco + _AnchoFilete, aBorde);
                half3 col = lerp(_ColorMarco.rgb, _ColorFilete.rgb, enFilete);
                col = lerp(col, _ColorFondo.rgb, enFondo);
                col *= _Color.rgb * 2.0;
                float pulse = lerp(_PulsoMin, 1.0, 0.5 + 0.5 * sin(_Time.y * _Pulso));
                col += enFilete * _ColorBrillo.rgb * (_FuerzaBrillo * pulse);
                return half4(col, 1);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
