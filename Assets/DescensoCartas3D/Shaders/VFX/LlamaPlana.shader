// Llama viva de brasero: UNA llama dibujada entera en un plano que mira a la cámara, procedimental y continua en el
// tiempo (nada de dibujos ni ciclos), diseñada con lo aprendido de las referencias del 2026-11-18 (Belmont's Curse,
// el fuego 2D de @ducvu_fx y los fundamentos de animación de fuego):
// - Flujo hacia arriba: todo lo que modula la forma viaja de la base a la punta. La base queda quieta; la punta se
//   mueve más y más rápido.
// - Espina: una curva de la base a la punta que se inclina despacio (ruido lento) y se curva en gancho arriba, con
//   ondas que suben por ella (nulas en la base, grandes en la punta).
// - Cuerpo: un tubo alrededor de la espina, de fondo redondo y punta afilada, cuyo medio ancho ondula con ruido que
//   sube, distinto en cada costado: los bultos suben por la llama.
// - Mordiscos: círculos que nacen abajo, suben con el flujo y crecen; se restan con intersección dura, así donde su
//   arco corta el cuerpo quedan los picos y las hoces de la referencia. Al pasar por la punta la parten.
// - Garra: una media luna anclada en la punta, girada hacia donde se inclina la llama. Lenguas: cada tanto una se
//   desprende de donde estaba la punta, sube, se encoge y desaparece.
// - Interior cel: bandas planas por distancia al contorno (filo de sombra, cuerpo, claro, núcleo); el núcleo
//   parpadea más rápido que el contorno; espinas de cuerpo entran al núcleo desde los costados. Sin tinta negra por
//   defecto (el borde es el matiz oscurecido, como manda el estudio de Belmont para el fuego).
// - Nada se repite: ruido lento para la inclinación, cada mordisco y cada lengua con su azar, respiración; la semilla
//   sale de la posición del objeto, y la mitad de los braseros se dibujan en espejo.
// La malla es un quad con el pivote en la base (Plano_Llama): al girar hacia la cámara la base se queda en el cuenco.
// El ancho/alto del quad se lee de la escala del objeto, así la llama no se deforma con la escala. Las medidas van en
// altos del quad: x centrado, y de la base (0) a la punta (1). El alfa del color de vértice atenúa la llama entera.
// Prototipo del mismo cálculo, para iterar sin Unity: Tools/LlamaCalco/proto_viva.py.
// Destino: Built-in Render Pipeline, una pasada transparente premultiplicada, shader model 3.0. Coste: un quad; en el
// fragment aritmética y ruido 1D (unas decenas de evaluaciones), sin texturas, variantes ni ramas.
Shader "Descenso/VFX/LlamaPlana"
{
    Properties
    {
        [Header(Paleta)]
        _ColorNucleo ("Nucleo", Color) = (1, 0.97, 0.75, 1)
        _ColorClaro ("Claro", Color) = (1, 0.89, 0.35, 1)
        _ColorCuerpo ("Cuerpo", Color) = (1, 0.54, 0.12, 1)
        _ColorSombra ("Sombra (filo)", Color) = (0.91, 0.25, 0.10, 1)
        _ColorTinta ("Tinta del contorno (alfa = fuerza)", Color) = (0.35, 0.08, 0.02, 1)

        [Header(Tonos)]
        _Filo ("Ancho del filo (sombra)", Range(0, 0.06)) = 0.012
        _Borde ("Ancho del cuerpo alrededor del claro", Range(0, 0.12)) = 0.045
        _Extra ("Lo que el nucleo entra mas que el claro", Range(0, 0.2)) = 0.08
        _Parpadeo ("Parpadeo del nucleo", Range(0, 0.06)) = 0.015
        _KNucleo ("Ondas del parpadeo", Range(0, 15)) = 6
        _VNucleo ("Velocidad del parpadeo", Float) = 2.6
        _TintaPx ("Grosor de la tinta (pixeles, 0 = sin tinta)", Range(0, 4)) = 0

        [Header(Espina)]
        _Inclina ("Cuanto se inclina", Range(0, 0.6)) = 0.3
        _VelInclina ("Velocidad de la inclinacion", Float) = 0.35
        _Gancho ("Gancho de la punta", Range(0, 0.5)) = 0.2
        _VelGancho ("Velocidad del gancho", Float) = 0.5
        _A1 ("Onda grande", Range(0, 0.3)) = 0.09
        _K1 ("Ondas grandes en la altura", Range(0, 10)) = 3.5
        _V1 ("Velocidad de la onda grande", Float) = 2.6
        _A2 ("Onda fina", Range(0, 0.1)) = 0.03
        _K2 ("Ondas finas en la altura", Range(0, 20)) = 9
        _V2 ("Velocidad de la onda fina", Float) = 3.5

        [Header(Cuerpo)]
        _Ancho ("Medio ancho", Range(0.05, 0.5)) = 0.27
        _Fondo ("Redondez del fondo", Range(0.02, 0.4)) = 0.1
        _Afinado ("Afinado de la punta", Range(0.3, 3)) = 0.75
        _Alto ("Altura de la punta (1 = el quad)", Range(0.3, 1)) = 0.8
        _Bultos ("Bultos que suben por los costados", Range(0, 0.8)) = 0.35
        _KBultos ("Bultos en la altura", Range(0, 10)) = 3
        _VBultos ("Velocidad de los bultos", Float) = 1.6
        _Respira ("Cuanto respira", Range(0, 0.2)) = 0.04
        _VelRespira ("Respiraciones por segundo", Float) = 1.1

        [Header(Mordiscos)]
        _Mordiscos ("Mordiscos (hasta 5)", Range(0, 5)) = 4
        _VelMordiscos ("Mordiscos por segundo (cada uno)", Range(0, 2)) = 0.5
        _RadioMordisco ("Radio", Range(0.02, 0.4)) = 0.15
        _Crece ("Cuanto crecen al subir", Range(0, 3)) = 1
        _Hunde ("Cuanto quedan fuera (1 = tangentes)", Range(0, 1.5)) = 0.45

        [Header(Garra y lenguas)]
        _Garra ("Radio de la garra", Range(0, 0.4)) = 0.13
        _Lenguas ("Lenguas que se desprenden (hasta 3)", Range(0, 3)) = 2
        _VelLenguas ("Lenguas por segundo (cada una)", Range(0, 2)) = 0.7
        _RadioLengua ("Tamano", Range(0.01, 0.2)) = 0.07
        _SubeLengua ("Cuanto suben", Range(0, 0.8)) = 0.4

        [Header(Espinas del nucleo)]
        _Espinas ("Espinas (hasta 3)", Range(0, 3)) = 2
        _VelEspinas ("Espinas por segundo (cada una)", Range(0, 2)) = 0.5
        _LargoEspina ("Largo", Range(0, 0.5)) = 0.26
        _AnchoEspina ("Grosor", Range(0.005, 0.1)) = 0.04
        _InclinaEspina ("Inclinacion hacia arriba (radianes)", Range(0, 1.5)) = 0.5

        [Header(Tiempo)]
        _Espejo ("Espejo: 0 segun el brasero, 1 no, 2 si", Range(0, 2)) = 0
        _Cuadros ("Dibujos por segundo (0 = continuo)", Range(0, 30)) = 0
        _Semilla ("Semilla", Float) = 0

        _Brillo ("Brillo", Range(0.5, 3)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Prueba de profundidad", Float) = 4
    }

    SubShader
    {
        // DisableBatching: la semilla y el ancho/alto salen de la matriz del objeto, que el batching juntaría.
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "DisableBatching" = "True" }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest [_ZTest]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _ColorNucleo, _ColorClaro, _ColorCuerpo, _ColorSombra, _ColorTinta;
            float _Filo, _Borde, _Extra, _Parpadeo, _KNucleo, _VNucleo, _TintaPx;
            float _Inclina, _VelInclina, _Gancho, _VelGancho, _A1, _K1, _V1, _A2, _K2, _V2;
            float _Ancho, _Fondo, _Afinado, _Alto, _Bultos, _KBultos, _VBultos, _Respira, _VelRespira;
            float _Mordiscos, _VelMordiscos, _RadioMordisco, _Crece, _Hunde;
            float _Garra, _Lenguas, _VelLenguas, _RadioLengua, _SubeLengua;
            float _Espinas, _VelEspinas, _LargoEspina, _AnchoEspina, _InclinaEspina;
            float _Espejo, _Cuadros, _Semilla, _Brillo;

            #define MAX_MORDISCOS 5
            #define MAX_LENGUAS 3
            #define MAX_ESPINAS 3
            static const float EPS = 0.0001;
            static const float LEJOS = 9.0;                   // distancia de algo que no está
            static const float3 SEMILLA_POR_POSICION = float3(1.37, 0.0, 2.11);  // cada brasero, otra semilla
            static const float SEMILLA_TIEMPO = 3.17;         // desfase de tiempo por unidad de semilla
            static const float SEMILLA_ONDA2 = 2.3, SEMILLA_GANCHO = 7.7, SEMILLA_BULTO = 31.0;
            static const float ESPEJO_PASO = 0.123;           // la mitad de las semillas dibujan la llama en espejo
            static const float GANCHO_DESDE = 0.55;           // el gancho dobla el tramo alto de la espina
            static const float ONDAS_POTENCIA = 1.5;          // las ondas crecen con la altura
            static const float CICLO_PERIODO = 97.0;          // las vueltas se repiten cada 97 (precisión del hash)
            static const float NACE = 0.2;                    // tramo de la vida en el que una espina crece y se apaga
            static const float MORD_AZAR = 0.4, MORD_DESDE = 0.05, MORD_RECORRIDO = 1.1, MORD_MINIMO = 0.4;
            static const float MORD_RADIO_MIN = 0.6, MORD_RADIO_AZAR = 0.8;
            static const float2 MORD_PASO = float2(7.31, 3.7);
            static const float MORD_SEMILLA = 5.0;
            static const float GARRA_ANCLA = 0.6, GARRA_LADO = 0.5, GARRA_HUECO_X = 0.9, GARRA_HUECO_Y = 0.5, GARRA_HUECO_R = 0.95;
            static const float LEN_AZAR = 0.3, LEN_SEMILLA = 80.0, LEN_NACE_Y = 0.02, LEN_APARTA = 0.1, LEN_MECE = 0.03, LEN_MECE_FREQ = 6.0;
            static const float LEN_RADIO_MIN = 0.7, LEN_RADIO_AZAR = 0.6, LEN_HUECO = 0.6, LEN_HUECO_R = 0.9, LEN_INCLINA = 0.6;
            static const float LEN_PASO = 3.3, LEN_VUELTA = 1.9;
            static const float ESP_AZAR = 0.3, ESP_DESDE = 0.12, ESP_RECORRIDO = 0.65, ESP_SEMILLA = 90.0;
            static const float2 ESP_PASO = float2(6.7, 2.1);
            static const float ESP_LARGO_MIN = 0.7, ESP_LARGO_AZAR = 0.6;
            static const float NUCLEO_CAIDA = 0.04;           // el núcleo se estrecha hacia arriba
            static const float GROSOR_AA = 0.5;               // antialias de un píxel
            static const float FUERZA_TINTA = 0.9;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;      // xy = uv, z = semilla, w = tiempo (ya en cuadros)
                float aspecto : TEXCOORD1;  // ancho / alto del quad en el mundo
            };

            float Azar(float n)
            {
                return frac(sin(n * 127.1 + 311.7) * 43758.5453);
            }

            // Ruido de valor 1D suave, 0..1.
            float Ruido1(float t)
            {
                float c = floor(t);
                float f = t - c;
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Azar(c), Azar(c + 1.0), f);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                float semilla = _Semilla + dot(unity_ObjectToWorld._m03_m13_m23, SEMILLA_POR_POSICION);
                float tiempo = _Time.y + semilla * SEMILLA_TIEMPO;
                tiempo = lerp(tiempo, floor(tiempo * _Cuadros) / max(_Cuadros, 1.0), step(0.5, _Cuadros));
                o.uv = float4(v.uv, semilla, tiempo);
                o.aspecto = length(unity_ObjectToWorld._m00_m10_m20) / max(length(unity_ObjectToWorld._m01_m11_m21), EPS);
                return o;
            }

            // Inclinación de la llama en este instante, -1..1.
            float Inclinacion(float tiempo, float semilla)
            {
                return (Ruido1(tiempo * _VelInclina + semilla) - 0.5) * 2.0;
            }

            // x del eje de la llama a la altura s (0..1).
            float Espina(float s, float tiempo, float semilla)
            {
                float L = Inclinacion(tiempo, semilla) * _Inclina;
                float g = (Ruido1(tiempo * _VelGancho + SEMILLA_GANCHO + semilla) - 0.5) * 2.0 * _Gancho;
                float ondas = sin(s * _K1 - tiempo * _V1 + semilla) * _A1 + sin(s * _K2 - tiempo * _V2 + semilla * SEMILLA_ONDA2) * _A2;
                float doblez = smoothstep(GANCHO_DESDE, 1.0, s);
                return L * s * s + g * doblez * doblez + ondas * pow(s, ONDAS_POTENCIA);
            }

            // Medio ancho del cuerpo a la altura s, por costado (-1 o 1): los bultos suben.
            float Radio(float s, float lado, float tiempo, float semilla)
            {
                float base = sqrt(saturate(s / _Fondo));
                float punta = pow(saturate((_Alto - s) / _Alto), _Afinado);
                float bulto = (Ruido1(s * _KBultos - tiempo * _VBultos + lado * SEMILLA_BULTO + semilla) - 0.5) * 2.0 * _Bultos;
                return _Ancho * base * punta * (1.0 + bulto * s);
            }

            // Media luna: disco de radio r en c menos un disco algo menor desplazado hacia 'hueco'.
            float MediaLuna(float2 q, float2 c, float r, float2 hueco, float rHueco)
            {
                return max(length(q - c) - r, -(length(q - c - hueco) - r * rHueco));
            }

            // Lente fina (espina de cuerpo) entre dos puntas: intersección de dos círculos.
            float Lente(float2 q, float2 centro, float2 dir, float largo, float ancho)
            {
                float R = (largo * largo * 0.25 + ancho * ancho) / (2.0 * ancho);
                float2 n = float2(-dir.y, dir.x) * (R - ancho);
                return max(length(q - centro - n) - R, length(q - centro + n) - R);
            }

            // Fase de una pieza que se repite: x = posición en su vida (0..1), y = vuelta (otra vuelta, otro azar).
            float2 Ciclo(float c)
            {
                return float2(frac(c), fmod(floor(c), CICLO_PERIODO));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float semilla = i.uv.z;
                float tiempo = i.uv.w;
                float espejoAuto = step(0.5, frac(semilla * ESPEJO_PASO)) * 2.0 - 1.0;
                float espejo = lerp(espejoAuto, 3.0 - 2.0 * _Espejo, step(0.5, _Espejo));   // 1 -> 1, 2 -> -1
                // Respiración: todo el dibujo escala desde la base.
                float esc = 1.0 + _Respira * sin(tiempo * _VelRespira * UNITY_TWO_PI + semilla);
                float2 q = float2((i.uv.x - 0.5) * i.aspecto * espejo, i.uv.y) / esc;
                float x = q.x, y = q.y;

                // Cuerpo: tubo alrededor de la espina, con su medio ancho por costado.
                float xs = x - Espina(y, tiempo, semilla);
                float lado = step(0.0, xs) * 2.0 - 1.0;
                float r = Radio(y, lado, tiempo, semilla);
                float d = abs(xs) - r;
                d = lerp(d, max(d, y - _Alto), step(_Alto, y));

                // Mordiscos: suben por los costados, crecen, y donde su arco corta el cuerpo queda un pico.
                [unroll]
                for (int m = 0; m < MAX_MORDISCOS; m++)
                {
                    float vivo = step(m + 0.5, _Mordiscos);
                    float2 ci = Ciclo(tiempo * _VelMordiscos + m / max(_Mordiscos, 1.0) + Azar(m + semilla * MORD_SEMILLA) * MORD_AZAR);
                    float s = m * MORD_PASO.x + ci.y * MORD_PASO.y + semilla;
                    float ladoM = step(0.5, Azar(s)) * 2.0 - 1.0;
                    float ym = MORD_DESDE + ci.x * MORD_RECORRIDO;
                    float R = _RadioMordisco * (MORD_RADIO_MIN + MORD_RADIO_AZAR * Azar(s + 1.0)) * (MORD_MINIMO + _Crece * ci.x);
                    float rm = Radio(min(ym, _Alto - EPS), ladoM, tiempo, semilla);
                    float2 cm = float2(Espina(ym, tiempo, semilla) + ladoM * (rm + R * _Hunde), ym);
                    d = max(d, lerp(-LEJOS, R - length(q - cm), vivo));
                }

                // Garra: media luna anclada en la punta, girada hacia donde se inclina la llama.
                float L = Inclinacion(tiempo, semilla);
                float ya = _Alto - _Garra * GARRA_ANCLA;
                float2 cg = float2(Espina(ya, tiempo, semilla) + L * _Garra * GARRA_LADO, ya);
                d = min(d, lerp(LEJOS, MediaLuna(q, cg, _Garra, float2(-L * _Garra * GARRA_HUECO_X, -_Garra * GARRA_HUECO_Y), GARRA_HUECO_R), step(EPS, _Garra)));

                // Lenguas: nacen donde estaba la punta, suben, se apartan, se encogen y desaparecen.
                [unroll]
                for (int l = 0; l < MAX_LENGUAS; l++)
                {
                    float viva = step(l + 0.5, _Lenguas);
                    float fase = l / max(_Lenguas, 1.0) + Azar(l + LEN_SEMILLA + semilla) * LEN_AZAR;
                    float2 ci = Ciclo(tiempo * _VelLenguas + fase);
                    float t0 = (ci.y - fase) / max(_VelLenguas, EPS);          // cuándo nació
                    float x0 = Espina(_Alto, t0, semilla);
                    float ladoL = step(0.5, Azar(ci.y * LEN_VUELTA + l)) * 2.0 - 1.0;
                    float2 cl = float2(x0 + ladoL * ci.x * LEN_APARTA + sin(ci.x * LEN_MECE_FREQ + ci.y) * LEN_MECE * ci.x, _Alto - LEN_NACE_Y + ci.x * _SubeLengua);
                    float rl = _RadioLengua * (1.0 - ci.x) * (LEN_RADIO_MIN + LEN_RADIO_AZAR * Azar(ci.y + l * LEN_PASO));
                    float2 dirL = normalize(float2(ladoL * LEN_INCLINA, 1.0));
                    float luna = MediaLuna(q, cl, rl, -dirL * rl * LEN_HUECO, LEN_HUECO_R);
                    d = min(d, lerp(LEJOS, luna, viva * step(EPS, rl)));
                }

                // Interior: claro y núcleo por distancia; el núcleo parpadea más rápido que el contorno.
                float dn = d + _Borde;
                float parpadeo = (Ruido1(y * _KNucleo - tiempo * _VNucleo + semilla) - 0.5) * 2.0 * _Parpadeo;
                float dnu = dn + _Extra + y * NUCLEO_CAIDA + parpadeo;
                [unroll]
                for (int e = 0; e < MAX_ESPINAS; e++)
                {
                    float viva = step(e + 0.5, _Espinas);
                    float2 ci = Ciclo(tiempo * _VelEspinas + e / max(_Espinas, 1.0) + Azar(e + ESP_SEMILLA + semilla) * ESP_AZAR);
                    float s = e * ESP_PASO.x + ci.y * ESP_PASO.y + semilla + ESP_SEMILLA;
                    float ladoE = step(0.5, Azar(s)) * 2.0 - 1.0;
                    float cy = ESP_DESDE + ci.x * ESP_RECORRIDO;
                    float2 ce = float2(Espina(cy, tiempo, semilla) + ladoE * (Radio(cy, ladoE, tiempo, semilla) - _Borde), cy);
                    float largo = _LargoEspina * (ESP_LARGO_MIN + ESP_LARGO_AZAR * Azar(s + 1.0)) * min(1.0, ci.x / NACE) * min(1.0, (1.0 - ci.x) / NACE);
                    float2 dirE = float2(-ladoE * cos(_InclinaEspina), sin(_InclinaEspina));
                    dnu = max(dnu, lerp(-LEJOS, -Lente(q, ce, dirE, largo, _AnchoEspina), viva));
                }

                // Tonos planos con un píxel de antialias; la tinta mide su ancho en píxeles.
                float fw = max(fwidth(d), EPS);
                float dentro = smoothstep(GROSOR_AA, -GROSOR_AA, d / fw);
                fixed3 col = _ColorSombra.rgb;
                col = lerp(col, _ColorCuerpo.rgb, smoothstep(GROSOR_AA, -GROSOR_AA, (d + _Filo) / fw));
                col = lerp(col, _ColorClaro.rgb, smoothstep(GROSOR_AA, -GROSOR_AA, dn / fw));
                col = lerp(col, _ColorNucleo.rgb, smoothstep(GROSOR_AA, -GROSOR_AA, dnu / fw));
                col = lerp(col, _ColorTinta.rgb, smoothstep(-_TintaPx - GROSOR_AA, -_TintaPx + GROSOR_AA, d / fw) * FUERZA_TINTA * _ColorTinta.a * step(0.001, _TintaPx));

                col *= i.color.rgb * _Brillo;
                float alfa = dentro * i.color.a;
                return fixed4(col * alfa, alfa);
            }
            ENDCG
        }
    }
    Fallback Off
}
