// Humo, polvo y nubes de energía "con volumen" (remake de VFX del 24-11-2026, Descenso al Infierno).
//
// Cada partícula es un billboard de cara a la cámara que se dibuja como una bola grumosa iluminada:
//  · la normal sale de una esfera reconstruida en el plano de la cámara a partir del centro de la partícula (no gira
//    con la partícula, así la luz siempre llega del mismo lado), abollada con ruido;
//  · la luz viene de arriba a la izquierda en la pantalla (_LuzVista, en el espacio de la cámara), así cada bola
//    enseña siempre su lado claro y su lado oscuro desde la cámara cenital del juego; con _LuzEscenario = 1 usa en
//    cambio la luz del escenario (_AbLuzDir de AmbienteAbismo). Se corta en tres tonos planos, como la piedra, con un
//    contraluz en el borde de sombra y un núcleo que puede emitir (por encima de 1 entra en el resplandor de
//    PostBelmont);
//  · el contorno es grumoso (lóbulos grandes y grumos pequeños, nunca un círculo) y lleva una línea de tinta.
// El alfa del color de la partícula es VIDA, no opacidad (como en CelParticula): al bajar, la bola se erosiona con
// borde nítido. Donde corta la mesa o una carta se funde en un margen corto (profundidad de la cámara, que pide
// ContornoTinta), para que no se vea la línea recta del corte.
//
// Flujos de vértice que espera (los pone VfxVolumenBuilder): Position, Color, UV, AgePercent, StableRandom.x,
// Center. El renderer debe alinear las partículas con la vista (billboard "View").
// Destino: Built-in Render Pipeline, forward, transparente premultiplicado, shader model 3.0, sin variantes.
// Coste: tres fbm de tres octavas y un ruido por fragmento; pensado para decenas de partículas a la vez.
Shader "Descenso/VFX/Volumen"
{
    Properties
    {
        [Header(Luz en tres tonos)]
        _ColorLuz ("Luz", Color) = (0.95, 0.92, 0.85, 1)
        _ColorMedio ("Medio", Color) = (0.72, 0.68, 0.62, 1)
        _ColorSombra ("Sombra", Color) = (0.42, 0.40, 0.38, 1)
        _CorteLuz ("Corte de la luz", Range(-1, 1)) = 0.35
        _CorteSombra ("Corte de la sombra", Range(-1, 1)) = -0.1
        _LuzVista ("Luz en la pantalla (x derecha, y arriba, z hacia la camara)", Vector) = (-0.55, 0.62, 0.55, 0)
        [Toggle] _LuzEscenario ("Usar la luz del escenario en vez de la de pantalla", Float) = 0
        [HDR] _ColorBorde ("Contraluz del borde de sombra", Color) = (1, 1, 1, 1)
        _FuerzaBorde ("Fuerza del contraluz", Range(0, 1)) = 0.3
        [HDR] _ColorEmision ("Emision del nucleo", Color) = (0, 0, 0, 1)
        _Emision ("Fuerza de la emision", Range(0, 4)) = 0
        _EmisionCae ("La emision se apaga con la vida", Range(0, 1)) = 0.85

        [Header(Forma)]
        _Grumos ("Grumos del contorno", Range(0, 1)) = 0.45
        _EscalaGrumos ("Tamano de los grumos (mas alto = mas pequenos)", Range(0.5, 8)) = 2.4
        _Lobulos ("Lobulos grandes del contorno", Range(0, 1)) = 0.35
        _Relieve ("Relieve de la luz", Range(0, 2)) = 0.9
        _Tinta ("Grosor de la tinta", Range(0, 0.3)) = 0.05
        _ColorTinta ("Tinta (alfa = fuerza)", Color) = (0.08, 0.08, 0.1, 0.85)

        [Header(Vida)]
        _FiloErosion ("Irregularidad de la erosion", Range(0, 2)) = 1
        _Hervor ("Dibujos por segundo del hervor (0 = continuo)", Range(0, 24)) = 12
        _FundidoMesa ("Fundido al cortar la mesa (1 / unidades, 0 = no)", Range(0, 30)) = 8
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Prueba de profundidad", Float) = 4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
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

            fixed4 _ColorLuz, _ColorMedio, _ColorSombra, _ColorBorde, _ColorEmision, _ColorTinta;
            float _CorteLuz, _CorteSombra, _FuerzaBorde, _Emision, _EmisionCae, _LuzEscenario;
            float4 _LuzVista;
            float _Grumos, _EscalaGrumos, _Lobulos, _Relieve, _Tinta;
            float _FiloErosion, _Hervor, _FundidoMesa;
            // Globales: luz del escenario (AmbienteAbismo) y tiempo de las capturas de evidencia (0 en el juego).
            float4 _AbLuzDir;
            float _TiempoEvidencia;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            // Luz por defecto si AmbienteAbismo no está en la escena: la misma que usa PiedraCel.
            static const float3 LUZ_POR_DEFECTO = float3(-0.4, 0.8, -0.45);
            // Paso de la diferencia finita con la que se saca la pendiente del ruido (relieve de la luz).
            static const float PASO_PENDIENTE = 0.12;
            // Cuánto inclina la normal una unidad de pendiente del ruido.
            static const float ESCALA_RELIEVE = 4.0;
            // Deriva vertical del ruido por cada dibujo del hervor: los grumos "respiran" sin deslizarse.
            static const float DERIVA_HERVOR = 0.37;
            // Escala del ruido que decide qué parte de la bola se erosiona antes.
            static const float ESCALA_EROSION = 3.3;
            // A partir de qué fracción del radio (1 - z) empieza el contraluz.
            static const float INICIO_CONTRALUZ = 0.55;
            // Semillas de las partículas: dos números que separan los patrones de ruido de cada una.
            static const float SEMILLA_A = 61.7;
            static const float SEMILLA_B = 37.3;
            // Escala del ruido de los lóbulos grandes (dos o tres bultos por bola).
            static const float ESCALA_LOBULOS = 0.85;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;      // xy = uv, z = edad (0..1), w = azar estable
                float4 centro : TEXCOORD1;  // xyz = centro de la partícula
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                float2 esfera : TEXCOORD1;  // posición en la bola, sin el giro de la partícula (-1..1)
                float4 proj : TEXCOORD2;    // posición en pantalla; z = profundidad de la partícula
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                float3 mundo = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 centro = mul(unity_ObjectToWorld, float4(v.centro.xyz, 1.0)).xyz;
                float3 rel = mundo - centro;
                // En un billboard cuadrado cada esquina está a medio lado * raíz de 2 del centro, gire como gire:
                // de ahí sale el medio lado sin pedir el tamaño de la partícula.
                float medioLado = max(length(rel) * 0.70710678, 1e-5);
                o.esfera = float2(dot(rel, UNITY_MATRIX_V[0].xyz), dot(rel, UNITY_MATRIX_V[1].xyz)) / medioLado;
                o.proj = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.proj.z);
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
            }

            // Tres octavas, normalizado a 0..1.
            float fbm(float2 p)
            {
                return (vnoise(p) * 0.5714 + vnoise(p * 2.03 + 11.7) * 0.2857 + vnoise(p * 4.11 + 23.1) * 0.1429);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y + _TiempoEvidencia;
                float tick = lerp(t, floor(t * max(_Hervor, 1.0)) / max(_Hervor, 1.0), step(0.5, _Hervor));
                float semilla = i.uv.w;
                float2 p = i.uv.xy * 2.0 - 1.0;   // gira con la partícula: los grumos ruedan con ella
                float2 np = p * _EscalaGrumos + float2(semilla * SEMILLA_A, semilla * SEMILLA_B) + float2(0.0, tick * DERIVA_HERVOR);
                float n = fbm(np);

                // Silueta: la bola, deformada en lóbulos grandes y abollada por grumos pequeños; la erosión sube con la
                // falta de vida, de forma desigual.
                float2 q = i.esfera;
                float r = length(q);
                float life = i.color.a;
                float lobulos = vnoise(p * ESCALA_LOBULOS + float2(semilla * SEMILLA_B, semilla * SEMILLA_A));
                float borde = 1.0 - r + (n - 0.5) * _Grumos + (lobulos - 0.5) * _Lobulos;
                float ne = vnoise(p * ESCALA_EROSION + semilla * SEMILLA_B);
                float umbral = (1.0 - life) * (1.0 + _Grumos) * (1.0 + (ne - 0.5) * _FiloErosion);
                float f = borde - umbral;
                float aa = fwidth(f) * 0.75 + 1e-4;
                float alpha = smoothstep(-aa, aa, f);
                clip(alpha - 0.004);

                // Normal de la bola con el relieve del ruido, llevada del plano de la cámara al mundo.
                float nx = fbm(np + float2(PASO_PENDIENTE, 0.0)) - n;
                float ny = fbm(np + float2(0.0, PASO_PENDIENTE)) - n;
                float z = sqrt(saturate(1.0 - r * r));
                float3 nv = normalize(float3(q + float2(nx, ny) * (_Relieve * ESCALA_RELIEVE), z + 1e-4));
                // Luz de pantalla (en el espacio de la vista) o luz del escenario (en el mundo, llevada a la vista).
                float3 luzMundo = dot(_AbLuzDir.xyz, _AbLuzDir.xyz) > 0.01 ? normalize(_AbLuzDir.xyz) : normalize(LUZ_POR_DEFECTO);
                float3 luzEscenario = float3(dot(luzMundo, UNITY_MATRIX_V[0].xyz), dot(luzMundo, UNITY_MATRIX_V[1].xyz), dot(luzMundo, UNITY_MATRIX_V[2].xyz));
                float3 luzDir = normalize(lerp(normalize(_LuzVista.xyz + 1e-4), luzEscenario, _LuzEscenario));
                float ndl = dot(nv, luzDir);
                float w = fwidth(ndl) * 0.75 + 1e-4;
                float medio = smoothstep(_CorteSombra - w, _CorteSombra + w, ndl);
                float luz = smoothstep(_CorteLuz - w, _CorteLuz + w, ndl);
                fixed3 col = lerp(lerp(_ColorSombra.rgb, _ColorMedio.rgb, medio), _ColorLuz.rgb, luz);

                // Contraluz: una banda plana en el borde del lado de sombra (la nube se despega del fondo).
                float filo = 1.0 - z;
                float wr = fwidth(filo) * 0.75 + 1e-4;
                float contraluz = smoothstep(INICIO_CONTRALUZ - wr, INICIO_CONTRALUZ + wr, filo) * (1.0 - medio) * _FuerzaBorde;
                col = lerp(col, _ColorBorde.rgb, saturate(contraluz) * step(0.001, _FuerzaBorde));

                // Núcleo que emite (energía, fogonazos): más fuerte en el centro y se apaga con la vida.
                float nucleo = saturate(1.0 - r + (n - 0.5) * 0.35);
                nucleo *= nucleo;
                col += _ColorEmision.rgb * (_Emision * nucleo * lerp(1.0, life, _EmisionCae));

                // Tinta en el contorno.
                float tinta = (1.0 - smoothstep(_Tinta - aa, _Tinta + aa, f)) * _ColorTinta.a * step(0.001, _Tinta);
                col = lerp(col, _ColorTinta.rgb, tinta);
                col *= i.color.rgb;

                // Se funde donde corta lo que ya está dibujado (la mesa, una carta).
                float escena = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.proj)));
                float fundido = saturate((escena - i.proj.z) * _FundidoMesa);
                alpha *= lerp(1.0, fundido, step(0.001, _FundidoMesa));
                return fixed4(col * alpha, alpha);
            }
            ENDCG
        }
    }
}
