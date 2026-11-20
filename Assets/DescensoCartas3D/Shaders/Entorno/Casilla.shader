// Casilla en tonos sólidos (DAI-24): una losa con un marco de otro tono, un hueco y una incrustación fina en el borde
// del hueco, todo plano y calculado por UV (sin texturas ni dibujos). De fuera adentro:
//   marco (_ColorMarco) | incrustación (borde interior del hueco) | hueco (_ColorHueco).
// BoardSlot escribe el estado en _Color (reposo, válida, encima, especial) y la energía en _EmissionColor (negro en
// reposo): con energía el hueco se tiñe del color de estado y la incrustación se enciende de ese color con un latido;
// en reposo la incrustación es _ColorIncrustacion. Los nombres _Color y _EmissionColor no se pueden cambiar: los
// escribe BoardSlot con un MaterialPropertyBlock.
// Variedad (_VariacionPieza, 0 = todas iguales): el marco y el hueco en reposo salen un poco más claros u oscuros por
// casilla, con una semilla de la posición en el mundo (traslación de unity_ObjectToWorld). Por eso DisableBatching:
// con un lote la matriz queda en la identidad y todas saldrían iguales. Las casillas no se marcan Static.
//
// Destino: Built-in Render Pipeline, una pasada opaca, sin texturas ni palabras clave. El color va en half: el brillo
// encendido puede pasar de 2.
Shader "Descenso/Entorno/Casilla"
{
    Properties
    {
        [Header(Estado (lo escribe BoardSlot))]
        _Color ("Color de estado", Color) = (0.05, 0.26, 0.27, 1)
        _EmissionColor ("Energia", Color) = (0, 0, 0, 1)
        [Header(Reposo)]
        _ColorMarco ("Marco", Color) = (0.22, 0.42, 0.40, 1)
        _ColorHueco ("Hueco", Color) = (0.05, 0.22, 0.24, 1)
        _ColorIncrustacion ("Incrustacion en reposo", Color) = (0.20, 0.62, 0.60, 1)
        _VariacionPieza ("Variacion entre casillas (0 = todas iguales)", Range(0, 1)) = 0.5
        [Header(Estado encendido)]
        _Brillo ("Brillo de la incrustacion", Range(0, 4)) = 1.6
        _Lavado ("Lavado del hueco con energia", Range(0, 1)) = 0.55
        _LavadoReposo ("Lavado del hueco sin energia", Range(0, 1)) = 0.12
        _Pulso ("Velocidad del latido", Range(0, 8)) = 2.2
        [Header(Medidas (uv))]
        _Hueco ("Medio lado del hueco (uv)", Range(0.2, 0.5)) = 0.385
        _AnchoIncrustacion ("Ancho de la incrustacion (uv)", Range(0, 0.15)) = 0.04
    }

    SubShader
    {
        Tags { "Queue" = "Geometry+1" "RenderType" = "Opaque" "DisableBatching" = "True" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color, _EmissionColor, _ColorMarco, _ColorHueco, _ColorIncrustacion;
            float _VariacionPieza, _Brillo, _Lavado, _LavadoReposo, _Pulso, _Hueco, _AnchoIncrustacion;

            // Semilla por posición (hash de seno) y cuánto aclara u oscurece una casilla con _VariacionPieza = 1.
            static const float2 SEMILLA = float2(12.9898, 78.233);
            static const float HASH_ESCALA = 43758.5453;
            static const float BRILLO_CASILLA = 0.3;
            // La energía de BoardSlot llega como color: se satura con este factor (como la casilla de antes).
            static const float GANANCIA_ENERGIA = 3.0;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float semilla : TEXCOORD1; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                float2 posBase = float2(unity_ObjectToWorld._m03, unity_ObjectToWorld._m23);
                o.semilla = frac(sin(dot(posBase, SEMILLA)) * HASH_ESCALA);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float energia = saturate(max(_EmissionColor.r, max(_EmissionColor.g, _EmissionColor.b)) * GANANCIA_ENERGIA);
                float2 d = abs(i.uv - 0.5);
                float borde = max(d.x, d.y);
                float dentro = step(borde, _Hueco);                                  // 1 dentro del hueco
                float incrustada = dentro * step(_Hueco - _AnchoIncrustacion, borde); // 1 en la banda fina del borde del hueco

                float brillo = 1.0 + (i.semilla - 0.5) * 2.0 * BRILLO_CASILLA * _VariacionPieza;
                half3 marco = _ColorMarco.rgb * brillo;
                // El hueco se lava hacia el color de estado: poco en reposo, mucho con energía.
                half3 hueco = lerp(_ColorHueco.rgb * brillo, _Color.rgb, lerp(_LavadoReposo, _Lavado, energia));
                // La incrustación se enciende del color de estado, con un latido que crece con la energía.
                float pulso = 0.82 + 0.18 * sin(_Time.y * _Pulso);
                half3 encendida = _Color.rgb * (_Brillo * (0.45 + 0.75 * energia) * pulso);
                half3 incrustacion = lerp(_ColorIncrustacion.rgb, encendida, energia);

                half3 col = lerp(marco, hueco, dentro);
                col = lerp(col, incrustacion, incrustada);
                return half4(col, 1);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
