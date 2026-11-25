// Sello arcano procedural (remake de VFX del 24-11-2026, Descenso al Infierno): el círculo del Pacto Arcano del Mago,
// tumbado en la mesa bajo su carta.
//
// No es un anillo de adorno: es el sello de un pacto, y se DIBUJA mientras se lanza el hechizo. En el primer tramo de
// la vida (_Trazado) el anillo exterior se cierra girando, la estrella de cinco puntas se traza punta a punta y las
// runas aparecen una tras otra; después late y, al acabarse la vida (alfa del color de la partícula), se rompe en
// jirones. Líneas nítidas de luz con un halo suave debajo (el único degradado que el estilo permite).
// Una sola partícula cuadrada, tumbada (renderer alineado en Local sobre un hijo girado 90° en X).
//
// Flujos de vértice: Position, Color, UV, AgePercent (TEXCOORD0.z), StableRandom.x (TEXCOORD0.w).
// Destino: Built-in Render Pipeline, forward, aditivo, shader model 3.0, sin variantes, sin texturas.
Shader "Descenso/VFX/Sello"
{
    Properties
    {
        [HDR] _ColorNucleo ("Linea", Color) = (2.4, 1.7, 2.8, 1)
        [HDR] _ColorHalo ("Halo", Color) = (0.7, 0.25, 1.1, 1)
        _Grosor ("Grosor de las lineas", Range(0.005, 0.06)) = 0.02
        _Halo ("Alcance del halo", Range(1, 40)) = 14
        _Trazado ("Fraccion de vida que tarda en dibujarse", Range(0.05, 1)) = 0.35
        _Runas ("Runas en la banda", Range(6, 24)) = 14
        _Latido ("Latido por segundo", Range(0, 6)) = 2.2
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Prueba de profundidad", Float) = 4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+2" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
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

            fixed4 _ColorNucleo, _ColorHalo;
            float _Grosor, _Halo, _Trazado, _Runas, _Latido;
            float _TiempoEvidencia;

            static const float TAU = 6.28318530718;
            // Radios (en unidades del cuadrado, 1 = borde): anillo exterior, anillo interior, puntas de la estrella,
            // círculo del centro y centro de la banda de runas.
            static const float R_EXTERIOR = 0.93;
            static const float R_INTERIOR = 0.80;
            static const float R_ESTRELLA = 0.78;
            static const float R_CENTRO = 0.34;
            static const float R_RUNAS = 0.865;
            // Media altura de una runa dentro de la banda.
            static const float ALTO_RUNA = 0.035;
            // Las runas aparecen en la segunda mitad del trazado.
            static const float INICIO_RUNAS = 0.55;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float4 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float4 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float hash11(float x) { return frac(sin(x * 127.1) * 43758.5453); }

            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = frac(sin(dot(i, float2(12.9898, 78.233))) * 43758.5453);
                float b = frac(sin(dot(i + float2(1, 0), float2(12.9898, 78.233))) * 43758.5453);
                float c = frac(sin(dot(i + float2(0, 1), float2(12.9898, 78.233))) * 43758.5453);
                float d = frac(sin(dot(i + float2(1, 1), float2(12.9898, 78.233))) * 43758.5453);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Distancia a un segmento y, en s, cuánto de él se ha recorrido (0..1).
            float segmento(float2 p, float2 a, float2 b, out float s)
            {
                float2 pa = p - a, ba = b - a;
                s = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * s);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y + _TiempoEvidencia;
                float2 p = i.uv.xy * 2.0 - 1.0;
                float r = length(p);
                float ang = atan2(p.y, p.x);                 // -pi..pi
                float vuelta = frac(ang / TAU + 0.25);       // 0 arriba, crece en sentido horario
                float edad = i.uv.z;
                float trazo = saturate(edad / _Trazado);     // 0..1 mientras se dibuja

                // Anillos: se cierran girando (el exterior primero).
                float dAnillos = abs(r - R_EXTERIOR);
                dAnillos = lerp(1.0, dAnillos, step(vuelta, trazo * 1.6));
                float dInterior = abs(r - R_INTERIOR) + _Grosor * 0.35;
                dInterior = lerp(1.0, dInterior, step(vuelta, trazo * 1.3 - 0.2));
                float dCentro = abs(r - R_CENTRO) + _Grosor * 0.25;
                dCentro = lerp(1.0, dCentro, step(vuelta, trazo * 1.2 - 0.35));

                // Estrella de cinco puntas: cada trazo empieza cuando acaba el anterior.
                float dEstrella = 1.0;
                for (int k = 0; k < 5; k++)
                {
                    float a0 = TAU * (0.25 + k * 0.4);
                    float a1 = TAU * (0.25 + (k + 1) * 0.4);
                    float2 pa = float2(cos(a0), sin(a0)) * R_ESTRELLA;
                    float2 pb = float2(cos(a1), sin(a1)) * R_ESTRELLA;
                    float s;
                    float d = segmento(p, pa, pb, s);
                    float avance = saturate(trazo * 5.5 - k * 0.9);
                    dEstrella = min(dEstrella, lerp(1.0, d, step(s, avance)));
                }

                // Runas: una por sector de la banda, de forma elegida por azar, encendiéndose en orden.
                float sectores = floor(_Runas);
                float sector = floor(vuelta * sectores);
                float local = (frac(vuelta * sectores) - 0.5) * TAU * R_RUNAS / sectores;
                float2 q = float2(local, r - R_RUNAS);
                float forma = hash11(sector + 3.0);
                float s0;
                float dRuna = segmento(q, float2(0, -ALTO_RUNA), float2(0, ALTO_RUNA), s0);
                float2 brazoA = forma < 0.33 ? float2(-ALTO_RUNA * 0.8, ALTO_RUNA) : (forma < 0.66 ? float2(ALTO_RUNA * 0.8, 0) : float2(-ALTO_RUNA * 0.7, -ALTO_RUNA * 0.2));
                float2 brazoB = forma < 0.33 ? float2(ALTO_RUNA * 0.8, ALTO_RUNA) : (forma < 0.66 ? float2(ALTO_RUNA * 0.8, ALTO_RUNA) : float2(ALTO_RUNA * 0.7, ALTO_RUNA * 0.5));
                dRuna = min(dRuna, segmento(q, brazoA, brazoB, s0));
                float encendida = step(sector / sectores, saturate((trazo - INICIO_RUNAS) / (1.0 - INICIO_RUNAS)));
                dRuna = lerp(1.0, dRuna + _Grosor * 0.3, encendida);

                float d = min(min(min(dAnillos, dInterior), min(dCentro, dEstrella)), dRuna);

                // Línea nítida y halo debajo; late un poco una vez dibujado.
                float aa = fwidth(d) * 0.75 + 1e-4;
                float linea = 1.0 - smoothstep(_Grosor - aa, _Grosor + aa, d);
                float halo = exp(-max(d - _Grosor, 0.0) * _Halo);
                float latido = 1.0 + 0.18 * sin(t * TAU * _Latido) * step(0.999, trazo);

                // Vida: al final las líneas se rompen en tramos (ruido a lo largo del círculo).
                float life = i.color.a;
                float corte = step(1.0 - life, vnoise(float2(vuelta * 24.0, r * 9.0) + i.uv.w * 13.0) * 0.98 + 0.01);

                fixed3 col = (_ColorNucleo.rgb * linea + _ColorHalo.rgb * halo * 0.6) * latido * corte * i.color.rgb;
                return fixed4(col, 0);
            }
            ENDCG
        }
    }
}
