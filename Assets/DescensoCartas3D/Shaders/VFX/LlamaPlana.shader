// Llama de papel recortado (braseros): UNA llama dibujada entera en un plano que mira a la cámara, continua en el
// tiempo, con el lenguaje del fuego de Castlevania: Belmont's Curse (estudiado en sus capturas y tráilers oficiales,
// 2026-11-19) y el movimiento del fuego 2D de @ducvu_fx (la referencia de Francisco del 2026-11-18):
// - Flujo: todo lo que da forma a la llama sube. Un ruido suave desplaza la llama más cuanto más arriba, se mece despacio,
//   la punta se curva en gancho hacia un lado que cambia, y una onda en S la recorre de abajo arriba (ducvu).
// - Bordes de papel recortado (Belmont): la silueta es una gota (fondo redondo, vientre, punta) que se erosiona con un
//   RUIDO FACETADO, lineal por triángulos. Es plano en cada triángulo, así sus curvas de nivel son tramos rectos y los
//   bordes salen angulosos y rasgados; como el ruido sube de forma continua, nada salta.
// - Capas, como las llamas del suelo de la catedral de Belmont: jirones lejanos en el tono oscuro (de media altura para
//   arriba), una capa de atrás en el color fuerte con el borde rasgado, y delante la llama clara, con rendijas que dejan
//   ver la de atrás, un calor que brilla suave desde la base (el único degradado, como su bloom) y el núcleo casi
//   blanco abajo. Vetas claras que suben por la capa de atrás.
// - Pavesas en rombo que suben, se mecen y se encogen hasta desaparecer, y un resplandor aditivo suave en la base.
// Cada brasero arde distinto: la semilla sale de la posición del objeto en el mundo (y del _Semilla del material), y la
// mitad se dibuja en espejo. La malla es un quad con el pivote en la base (Plano_Llama): al girar hacia la cámara la base
// se queda en el cuenco. El ancho/alto del quad se lee de la escala del objeto; las medidas van en altos del quad (x
// centrado, y de la base 0 a la punta 1). El alfa del color de vértice atenúa la llama entera.
// Prototipo del mismo cálculo, para iterar sin Unity: Tools/LlamaCalco/proto_papel.py.
// Destino: Built-in Render Pipeline, una pasada transparente premultiplicada, shader model 3.0. Coste: un quad; en el
// fragment cuatro ruidos facetados de dos octavas (ocho Facetado), dos ruidos suaves y ocho pavesas, unas 700 a 1000
// operaciones por píxel: unas décimas de milisegundo para los seis braseros en escritorio. Sin texturas, variantes ni ramas.
Shader "Descenso/VFX/LlamaPlana"
{
    Properties
    {
        [Header(Paleta)]
        _ColorNucleo ("Nucleo (casi blanco)", Color) = (1, 0.98, 0.89, 1)
        _ColorClaro ("Claro (la llama de delante)", Color) = (1, 0.91, 0.54, 1)
        _ColorCuerpo ("Cuerpo (la capa de atras)", Color) = (1, 0.6, 0.18, 1)
        _ColorSombra ("Sombra (los jirones lejanos)", Color) = (0.71, 0.27, 0.11, 1)

        [Header(Silueta)]
        _Ancho ("Medio ancho (1 = alto del quad)", Range(0.05, 0.5)) = 0.19
        _Alto ("Altura de la punta (1 = el quad)", Range(0.3, 1)) = 0.9
        _Vientre ("Altura del vientre (fraccion del alto)", Range(0.05, 0.8)) = 0.22
        _Fondo ("Redondez del fondo", Range(0.01, 0.4)) = 0.08
        _Afinado ("Afinado de la punta", Range(0.3, 3)) = 0.85

        [Header(Flujo)]
        _Warp ("Cuanto la tuerce el flujo", Range(0, 0.4)) = 0.11
        _FlujoX ("Escala del flujo a lo ancho", Float) = 2.2
        _FlujoY ("Escala del flujo a lo alto", Float) = 1.5
        _VelFlujo ("Velocidad de subida del flujo", Float) = 1.7
        _Mece ("Balanceo", Range(0, 0.4)) = 0.1
        _VelMece ("Balanceos por segundo", Float) = 0.32
        _Gancho ("Gancho de la punta", Range(0, 0.4)) = 0.1
        _Onda ("Onda en S que sube", Range(0, 0.2)) = 0.05
        _KOnda ("Ondas en la altura", Range(0, 12)) = 4.5
        _VelOnda ("Velocidad de la onda", Float) = 2.6

        [Header(Erosion de papel recortado)]
        _EroX ("Escala a lo ancho (mas = lenguas mas finas)", Float) = 6
        _EroY ("Escala a lo alto (menos = lenguas mas largas)", Float) = 1.35
        _VelEro ("Velocidad de subida", Float) = 2
        _Ero0 ("Erosion en la base", Range(0, 1)) = 0.18
        _Ero1 ("Erosion extra en la punta", Range(0, 3)) = 1.5
        _EroPot ("Curva de la erosion con la altura", Range(0.5, 4)) = 1.5

        [Header(Capas de atras)]
        _AtrasAncho ("Capa de atras: ancho (x la llama)", Range(1, 3)) = 1.5
        _AtrasAlto ("Capa de atras: alto (x la llama)", Range(0.8, 1.5)) = 1.12
        _AtrasEro ("Capa de atras: erosion (x la llama)", Range(0, 3)) = 0.8
        _LejosAncho ("Jirones lejanos: ancho", Range(1, 3)) = 1.9
        _LejosAlto ("Jirones lejanos: alto", Range(0.8, 1.5)) = 1.02
        _LejosEro ("Jirones lejanos: erosion", Range(0, 3)) = 1.2
        _LejosAlfa ("Jirones lejanos: opacidad", Range(0, 1)) = 0.85
        _JironesDesde ("Los jirones empiezan a asomar a esta altura", Range(0, 1)) = 0.12
        _JironesHasta ("y asoman del todo a esta", Range(0, 1)) = 0.45

        [Header(Rendijas)]
        _Rendijas ("Umbral de las rendijas (menos = mas)", Range(0, 1)) = 0.6
        _RendijasX ("Escala a lo ancho", Float) = 7.5
        _RendijasY ("Escala a lo alto", Float) = 1.4
        _VelRendijas ("Velocidad de subida", Float) = 1.6

        [Header(Calor y nucleo)]
        _Calor ("Calor que brilla desde la base", Range(0, 1)) = 0.75
        _CalorX ("Ancho del calor", Range(0.01, 0.4)) = 0.09
        _CalorY ("Alto del calor", Range(0.05, 1)) = 0.3
        _CorteNucleo ("Corte del nucleo", Range(0, 1)) = 0.55
        _CaidaNucleo ("Cuanto se recoge el nucleo con la altura", Range(0, 4)) = 1.6

        [Header(Vetas)]
        _VetaX ("Escala a lo ancho", Float) = 6
        _VetaY ("Escala a lo alto", Float) = 0.9
        _VelVeta ("Velocidad de subida", Float) = 1.5
        _AnchoVeta ("Grosor", Range(0, 0.2)) = 0.045

        [Header(Resplandor y pavesas)]
        _Resplandor ("Resplandor de la base", Range(0, 2)) = 0.4
        _RadioResplandor ("Radio del resplandor", Range(0.05, 1)) = 0.3
        _Pavesas ("Pavesas (hasta 8)", Range(0, 8)) = 7
        _VelPavesas ("Pavesas por segundo (cada una)", Range(0, 3)) = 0.5
        _RadioPavesa ("Tamano de las pavesas", Range(0.002, 0.05)) = 0.018

        [Header(Tiempo)]
        [Enum(SegunElBrasero, 0, No, 1, Si, 2)] _Espejo ("Espejo", Float) = 0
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

            fixed4 _ColorNucleo, _ColorClaro, _ColorCuerpo, _ColorSombra;
            float _Ancho, _Alto, _Vientre, _Fondo, _Afinado;
            float _Warp, _FlujoX, _FlujoY, _VelFlujo, _Mece, _VelMece, _Gancho, _Onda, _KOnda, _VelOnda;
            float _EroX, _EroY, _VelEro, _Ero0, _Ero1, _EroPot;
            float _AtrasAncho, _AtrasAlto, _AtrasEro, _LejosAncho, _LejosAlto, _LejosEro, _LejosAlfa, _JironesDesde, _JironesHasta;
            float _Rendijas, _RendijasX, _RendijasY, _VelRendijas;
            float _Calor, _CalorX, _CalorY, _CorteNucleo, _CaidaNucleo;
            float _VetaX, _VetaY, _VelVeta, _AnchoVeta;
            float _Resplandor, _RadioResplandor, _Pavesas, _VelPavesas, _RadioPavesa;
            float _Espejo, _Cuadros, _Semilla, _Brillo;
            // Global que solo fija EvidenceCapture para capturar secuencias (no está en Properties, así el material no la
            // tapa): adelanta el tiempo de la llama. En el juego vale 0.
            float _TiempoEvidencia;

            #define MAX_PAVESAS 8
            static const float EPS = 0.0001;
            static const float3 SEMILLA_POR_POSICION = float3(1.37, 0.0, 2.11);  // cada brasero, otra semilla
            static const float SEMILLA_TIEMPO = 3.17;         // desfase de tiempo por unidad de semilla
            static const float ESPEJO_PASO = 0.123;           // la mitad de las semillas dibujan la llama en espejo
            static const float K_SIMPLEX = 0.36602540378;     // (raiz(3) - 1) / 2: sesgo a la rejilla triangular
            static const float2 OCTAVA = float2(2.13, 2.13);  // segunda octava del ruido facetado
            static const float2 OCTAVA_DESVIO = float2(5.2, 1.7);
            static const float PESO_OCTAVA_1 = 0.62, PESO_OCTAVA_2 = 0.38;
            static const float SEMILLA_FLUJO = 13.0, SEMILLA_ERO = 7.0;
            static const float DESVIO_ATRAS = 17.0, DESVIO_LEJOS = 41.0, DESVIO_RENDIJAS = 63.0, DESVIO_VETAS = 31.0;
            static const float3 ESCALA_ATRAS = float3(0.8, 0.9, 1.1);   // ruido de la capa de atras: x, y, velocidad
            static const float3 ESCALA_LEJOS = float3(0.7, 0.8, 1.2);   // y de los jirones lejanos
            static const float FLUJO_POTENCIA = 1.2;          // el flujo crece con la altura
            static const float MECE_ARMONICO = 1.7, MECE_PESO_1 = 0.6, MECE_PESO_2 = 0.4;
            static const float GANCHO_RITMO = 0.6, GANCHO_DESDE = 0.5;
            static const float JIRONES_LEJOS_BAJA = 0.9, JIRONES_ATRAS_BAJA = 0.25;   // cuanto se esconden abajo
            static const float RENDIJA_SUBE = 0.25;           // las rendijas son mas raras abajo
            static const float RENDIJA_DENTRO = 0.55;         // y no llegan al corazon de la llama
            static const float VETA_DESDE = 0.15;
            static const float CALOR_Y = 0.06;                // el calor nace un poco por encima de la base
            static const float RESPLANDOR_Y = 0.1, RESPLANDOR_ANCHO = 1.3, RESPLANDOR_DENTRO = 0.7;
            static const float PAV_DESDE = 0.3, PAV_RECORRIDO = 0.8, PAV_ANCHO = 1.8, PAV_MECE = 0.035, PAV_MECE_FREQ = 7.0;
            static const float PAV_ALTO = 0.6, PAV_RADIO_MIN = 0.6, PAV_RADIO_AZAR = 0.8, PAV_FASE_AZAR = 0.5, PAV_VUELTA = 7.0;
            static const float CICLO_PERIODO = 97.0;          // las vueltas se repiten cada 97 (precisión del hash)
            // Los campos se acotan por abajo: lejos de la llama la gota cae a valores enormes (divide por un ancho casi 0), y
            // en el borde del quad su derivada se dispara y el antialias dejaba una línea de media cobertura.
            static const float CAMPO_FUERA = -1.0;
            static const float ALTO_MAXIMO = 0.97;            // ninguna capa llega al borde de arriba del quad
            static const float RESPLANDOR_PIE = 0.08;         // el resplandor se apaga al llegar al pie del quad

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

            // Hash de dos números (enteros o no) a 0..1, sin seno: aguanta coordenadas grandes (el tiempo sube sin fin).
            float Hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Ruido de valor suave (bicúbico en cada celda).
            float RuidoSuave(float2 p)
            {
                float2 c = floor(p);
                float2 f = p - c;
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + float2(1, 1)), f.x), f.y);
            }

            // Ruido facetado: lineal en cada triángulo de la rejilla de simplex. Es plano en cada triángulo, así sus curvas
            // de nivel son tramos rectos (bordes de papel recortado) y es continuo, así nada salta al moverse.
            float Facetado(float2 p)
            {
                float2 s = p + (p.x + p.y) * K_SIMPLEX;
                float2 i = floor(s);
                float2 f = s - i;
                float h00 = Hash(i), h11 = Hash(i + 1.0);
                float h10 = Hash(i + float2(1, 0)), h01 = Hash(i + float2(0, 1));
                float abajo = h00 * (1.0 - f.x) + h10 * (f.x - f.y) + h11 * f.y;    // triángulo con f.x >= f.y
                float arriba = h00 * (1.0 - f.y) + h01 * (f.y - f.x) + h11 * f.x;   // triángulo con f.y > f.x
                return lerp(arriba, abajo, step(f.y, f.x));
            }

            float FacetadoFbm(float2 p)
            {
                return PESO_OCTAVA_1 * Facetado(p) + PESO_OCTAVA_2 * Facetado(p * OCTAVA + OCTAVA_DESVIO);
            }

            // Campo de la gota: 1 en el eje, 0 en el borde, negativo fuera. Fondo redondo, vientre y punta afilada.
            float Gota(float xw, float y, float ancho, float alto)
            {
                float base = sqrt(saturate(y / _Fondo));
                float punta = pow(saturate((alto - y) / (alto * (1.0 - _Vientre))), _Afinado);
                return 1.0 - abs(xw) / max(ancho * base * punta, EPS);
            }

            // Cobertura con un píxel de antialias de un campo que es positivo dentro.
            float Dentro(float campo)
            {
                return saturate(campo / max(fwidth(campo), EPS) + 0.5);
            }

            // Pinta una capa encima (premultiplicado): color c con cobertura a.
            void Encima(inout float3 C, inout float A, float3 c, float a)
            {
                C = c * a + C * (1.0 - a);
                A = a + A * (1.0 - a);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                float semilla = _Semilla + dot(unity_ObjectToWorld._m03_m13_m23, SEMILLA_POR_POSICION);
                float tiempo = _Time.y + _TiempoEvidencia + semilla * SEMILLA_TIEMPO;
                tiempo = lerp(tiempo, floor(tiempo * _Cuadros) / max(_Cuadros, 1.0), step(0.5, _Cuadros));
                o.uv = float4(v.uv, semilla, tiempo);
                o.aspecto = length(unity_ObjectToWorld._m00_m10_m20) / max(length(unity_ObjectToWorld._m01_m11_m21), EPS);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float semilla = i.uv.z;
                float tiempo = i.uv.w;
                float espejoAuto = step(0.5, frac(semilla * ESPEJO_PASO)) * 2.0 - 1.0;
                float espejo = lerp(espejoAuto, 3.0 - 2.0 * _Espejo, step(0.5, _Espejo));   // 1 -> 1, 2 -> -1
                float x = (i.uv.x - 0.5) * i.aspecto * espejo;   // en altos del quad
                float y = i.uv.y;

                // Flujo: la llama se desplaza más cuanto más arriba, y lo que la desplaza sube; balanceo, gancho y onda en S.
                float n1 = RuidoSuave(float2(x * _FlujoX + semilla * SEMILLA_FLUJO, y * _FlujoY - tiempo * _VelFlujo));
                float w = UNITY_TWO_PI * _VelMece;
                float mece = sin(tiempo * w + semilla) * MECE_PESO_1 + sin(tiempo * w * MECE_ARMONICO + semilla * 2.0) * MECE_PESO_2;
                float gancho = sin(tiempo * w * GANCHO_RITMO + semilla * 3.0) * _Gancho;
                float doblez = smoothstep(GANCHO_DESDE, 1.0, y);
                float dx = (n1 - 0.5) * 2.0 * _Warp * pow(y, FLUJO_POTENCIA) + mece * _Mece * y * y
                         + gancho * doblez * doblez + sin(y * _KOnda - tiempo * _VelOnda + semilla) * _Onda * y;
                float xw = x - dx;

                // Las tres capas: gotas erosionadas por ruido facetado que sube, más erosión cuanto más arriba.
                float fuerza = _Ero0 + _Ero1 * pow(y, _EroPot);
                float2 qe = float2(xw * _EroX, y * _EroY - tiempo * _VelEro);
                float F = Gota(xw, y, _Ancho, min(_Alto, ALTO_MAXIMO)) - FacetadoFbm(qe + float2(semilla * SEMILLA_ERO, 0.0)) * fuerza;
                float Fb = Gota(xw, y, _Ancho * _AtrasAncho, min(_Alto * _AtrasAlto, ALTO_MAXIMO))
                         - FacetadoFbm(float2(xw * _EroX * ESCALA_ATRAS.x + DESVIO_ATRAS, y * _EroY * ESCALA_ATRAS.y - tiempo * _VelEro * ESCALA_ATRAS.z)) * fuerza * _AtrasEro;
                float Fl = Gota(xw, y, _Ancho * _LejosAncho, min(_Alto * _LejosAlto, ALTO_MAXIMO))
                         - FacetadoFbm(float2(xw * _EroX * ESCALA_LEJOS.x + DESVIO_LEJOS, y * _EroY * ESCALA_LEJOS.y - tiempo * _VelEro * ESCALA_LEJOS.z)) * fuerza * _LejosEro;
                float sube = smoothstep(_JironesDesde, _JironesHasta, y);
                Fl = max(Fl - (1.0 - sube) * JIRONES_LEJOS_BAJA, CAMPO_FUERA);
                Fb = max(Fb - (1.0 - sube) * JIRONES_ATRAS_BAJA, CAMPO_FUERA);
                F = max(F, CAMPO_FUERA);

                // Rendijas en la llama clara, que dejan ver la capa de atrás; vetas claras en la de atrás.
                float nr = FacetadoFbm(float2(xw * _RendijasX + DESVIO_RENDIJAS, y * _RendijasY - tiempo * _VelRendijas));
                float rendija = Dentro(nr - (_Rendijas + (1.0 - y) * RENDIJA_SUBE)) * saturate((RENDIJA_DENTRO - F) / max(fwidth(F), EPS) + 0.5);
                float nv = RuidoSuave(float2(xw * _VetaX + DESVIO_VETAS + semilla, y * _VetaY - tiempo * _VelVeta));
                float veta = Dentro(_AnchoVeta - abs(nv - 0.5)) * step(VETA_DESDE, y);

                float3 C = 0.0;
                float A = 0.0;
                Encima(C, A, _ColorSombra.rgb, Dentro(Fl) * _LejosAlfa);
                float atras = Dentro(Fb);
                Encima(C, A, _ColorCuerpo.rgb, atras);
                Encima(C, A, _ColorClaro.rgb, atras * veta);
                // Delante: la llama clara, con el calor que brilla desde la base y el núcleo casi blanco abajo.
                float calor = exp(-((xw / _CalorX) * (xw / _CalorX) + ((y - CALOR_Y) / _CalorY) * ((y - CALOR_Y) / _CalorY))) * _Calor;
                Encima(C, A, lerp(_ColorClaro.rgb, _ColorNucleo.rgb, calor), Dentro(F) * (1.0 - rendija));
                Encima(C, A, _ColorNucleo.rgb, Dentro(F - y * _CaidaNucleo - _CorteNucleo));

                // Pavesas: rombos que suben, se mecen y se encogen hasta desaparecer.
                float fwx = max(fwidth(x), EPS);
                [unroll]
                for (int k = 0; k < MAX_PAVESAS; k++)
                {
                    float viva = step(k + 0.5, _Pavesas);
                    float c = tiempo * _VelPavesas + k / max(_Pavesas, 1.0) + Hash(float2(k, 3.1 + semilla)) * PAV_FASE_AZAR;
                    float vuelta = fmod(floor(c), CICLO_PERIODO);
                    float p = frac(c);
                    float2 pc = float2((Hash(float2(k + vuelta * PAV_VUELTA, 1.3 + semilla)) - 0.5) * _Ancho * PAV_ANCHO + sin(p * PAV_MECE_FREQ + k) * PAV_MECE * p,
                                       PAV_DESDE + p * PAV_RECORRIDO);
                    float r = _RadioPavesa * (1.0 - p) * (PAV_RADIO_MIN + PAV_RADIO_AZAR * Hash(float2(k + vuelta * PAV_VUELTA, 9.9)));
                    float rombo = r - (abs(x - pc.x) + abs(y - pc.y) * PAV_ALTO);
                    Encima(C, A, lerp(_ColorClaro.rgb, _ColorNucleo.rgb, fmod(k, 2.0)), saturate(rombo / fwx + 0.5) * viva);
                }

                // Resplandor aditivo suave en la base (alfa 0: suma luz sin tapar).
                float2 dr = float2(x / (_RadioResplandor * RESPLANDOR_ANCHO), (y - RESPLANDOR_Y) / _RadioResplandor);
                C += _ColorClaro.rgb * exp(-dot(dr, dr)) * _Resplandor * (1.0 - A * RESPLANDOR_DENTRO) * smoothstep(0.0, RESPLANDOR_PIE, y);

                C *= i.color.rgb * _Brillo * i.color.a;
                return fixed4(C, A * i.color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
