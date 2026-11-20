// Suelo de la mesa en zonas de color sólido (DAI-24): sin texturas ni dibujos, todo se calcula aquí en coordenadas
// polares a partir de las UV de la malla Losa_Plano (EntornoBuilder.MallaLosa). De dentro afuera:
//   centro (el Juez) | banda del sello (cian, late) | anillo de las casillas | corona | banda del borde (oro, late) |
//   margen hasta el canto.
// Cada zona es un tono plano y se parte en losas (sectores): cada losa toma su propio tono de la paleta, entre el
// color de su anillo y _ColorVariante, y un poco más clara u oscura. _VariacionLosas manda cuánto (0 = todas las
// losas de un anillo iguales); _SemillaLosas las baraja. No hay juntas, grietas ni runas.
// La forma del borde ya no se recorta aquí: la malla Losa_Plano es el polígono de 16 lados de la plataforma, en
// abanico desde el centro, y sus UV son lineales en el plano (u = x / _Lado + 0.5, v = z / _Lado + 0.5), así que
// (uv - 0.5) * _Lado devuelve el punto en unidades de mundo y de ahí salen el radio y el ángulo exactos. Al no haber
// clip, el suelo es opaco de verdad (RenderType Opaque, cola Geometry): entra entero, con su silueta y su normal, en
// las texturas de profundidad y de normales de la cámara (las lee ContornoTinta), y su profundidad la escribe el
// ShadowCaster del Fallback.
// Las dos bandas siguen latiendo (emisión plana), con el latido y la fuerza de siempre.
//
// Destino: Built-in Render Pipeline, una pasada opaca, shader model 2.5. Sin texturas, sin palabras clave, sin clip.
// Un atan2 y unos cuantos hashes por fragmento. El color va en half porque la banda que late puede pasar de 2.
Shader "Descenso/Entorno/Losa"
{
    Properties
    {
        [Header(Paleta de las zonas)]
        _Color ("Tinte (blanco = sin tinte)", Color) = (1, 1, 1, 1)
        _ColorCentro ("Centro del Juez", Color) = (0.30, 0.50, 0.42, 1)
        _ColorAnillo ("Anillo de las casillas", Color) = (0.42, 0.62, 0.48, 1)
        _ColorCorona ("Corona", Color) = (0.52, 0.70, 0.52, 1)
        _ColorBorde ("Margen del borde", Color) = (0.25, 0.43, 0.40, 1)
        _ColorVariante ("Tono al que se desplazan las losas", Color) = (0.66, 0.78, 0.56, 1)
        _ColorEmisionA ("Banda del sello (late)", Color) = (0.36, 0.91, 0.85, 1)
        _ColorEmisionB ("Banda del borde (late)", Color) = (0.96, 0.78, 0.36, 1)
        [Header(Variedad)]
        _VariacionLosas ("Variacion entre losas (0 = todas iguales)", Range(0, 1)) = 0.6
        _SemillaLosas ("Semilla que baraja las losas", Float) = 0
        _LosasCentro ("Losas del centro", Range(1, 64)) = 6
        _LosasAnillo ("Losas del anillo de las casillas", Range(1, 64)) = 14
        _LosasCorona ("Losas de la corona", Range(1, 64)) = 20
        _LosasBorde ("Losas del margen", Range(1, 64)) = 28
        [Header(Medidas (unidades de mundo))]
        _Lado ("Lado del cuadrado de UV de la malla (u = x / lado + 0.5)", Float) = 12
        _RadioSello ("Radio del centro (hasta la banda del sello)", Float) = 3.38
        _RadioCorona ("Radio donde empieza la corona", Float) = 4.14
        _RadioBorde ("Radio donde empieza la banda del borde", Float) = 4.92
        _AnchoBanda ("Ancho de las dos bandas", Range(0, 0.5)) = 0.1
        [Header(Latido de las bandas)]
        _FuerzaEmision ("Fuerza de las bandas", Range(0, 3)) = 1
        _Pulso ("Velocidad del latido", Range(0, 6)) = 1.2
        _PulsoMin ("Minimo del latido", Range(0, 1)) = 0.55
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

            fixed4 _Color, _ColorCentro, _ColorAnillo, _ColorCorona, _ColorBorde, _ColorVariante, _ColorEmisionA, _ColorEmisionB;
            float _VariacionLosas, _SemillaLosas, _LosasCentro, _LosasAnillo, _LosasCorona, _LosasBorde;
            float _Lado, _RadioSello, _RadioCorona, _RadioBorde, _AnchoBanda;
            float _FuerzaEmision, _Pulso, _PulsoMin;

            static const float TAU = 6.2831853;
            // atan2(0, 0) no esta definido (NaN en glcore): se desplaza x un pelo, solo importa en el centro exacto.
            static const float EPSILON_ANGULO = 1e-6;
            // Hash clásico de seno para el tono de cada losa (dos coeficientes = dos números independientes).
            static const float2 HASH_A = float2(12.9898, 78.233);
            static const float2 HASH_B = float2(39.3468, 11.135);
            static const float HASH_ESCALA = 43758.5453;
            // Cuánto aclara u oscurece el brillo de una losa con _VariacionLosas = 1 (fracción del tono).
            static const float BRILLO_LOSA = 0.22;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            // Tono de la losa de un anillo: el sector donde cae el ángulo (turno = ángulo / TAU en [-0.5, 0.5]) entre
            // 'losas' sectores. 'anillo' separa las semillas de un anillo y otro.
            half3 TonoLosa(half3 baseColor, float turno, float losas, float anillo)
            {
                float indice = floor(frac(turno) * max(losas, 1.0));
                float2 clave = float2(indice + _SemillaLosas, anillo);
                float h1 = frac(sin(dot(clave, HASH_A)) * HASH_ESCALA);
                float h2 = frac(sin(dot(clave, HASH_B)) * HASH_ESCALA);
                half3 col = lerp(baseColor, _ColorVariante.rgb, h1 * _VariacionLosas);
                return col * (1.0 + (h2 - 0.5) * 2.0 * BRILLO_LOSA * _VariacionLosas);
            }

            half4 frag(v2f i) : SV_Target
            {
                // Punto del suelo en unidades de mundo, con el centro de la plataforma en el origen.
                float2 p = (i.uv - 0.5) * _Lado;
                float r = length(p);
                float turno = atan2(p.y, p.x + EPSILON_ANGULO) / TAU;

                half3 col = TonoLosa(_ColorCentro.rgb, turno, _LosasCentro, 0.0);

                // Latido de las bandas: plano, solo cambia de intensidad.
                float pulso = lerp(_PulsoMin, 1.0, 0.5 + 0.5 * sin(_Time.y * _Pulso)) * _FuerzaEmision;
                float selloFin = _RadioSello + _AnchoBanda;
                float bordeFin = _RadioBorde + _AnchoBanda;

                // De dentro afuera: cada zona sustituye a la anterior desde su radio de entrada.
                col = lerp(col, _ColorEmisionA.rgb * pulso, step(_RadioSello, r));
                col = lerp(col, TonoLosa(_ColorAnillo.rgb, turno, _LosasAnillo, 1.0), step(selloFin, r));
                col = lerp(col, TonoLosa(_ColorCorona.rgb, turno, _LosasCorona, 2.0), step(_RadioCorona, r));
                col = lerp(col, _ColorEmisionB.rgb * pulso, step(_RadioBorde, r));
                col = lerp(col, TonoLosa(_ColorBorde.rgb, turno, _LosasBorde, 3.0), step(bordeFin, r));
                return half4(col * _Color.rgb, 1);
            }
            ENDCG
        }
    }
    // El ShadowCaster (y con él la profundidad de la cámara) sale de VertexLit, como en PiedraCel.
    Fallback "VertexLit"
}
