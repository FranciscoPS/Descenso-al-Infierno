// Llama "cel": UNA llama grande dibujada entera en un quad (no muchas lenguas pequeñas). La silueta nace ancha en la
// base, se afila hacia la punta, se mece y el ruido que sube la rasga en picos; por dentro lleva tonos planos
// (sombra, cuerpo, claro, núcleo) cuyas fronteras también son llamas, que es lo que le da volumen.
// UV del quad: x a lo ancho, y de la base (0) a la punta (1).
// Como en CelParticula, el alfa del color de la partícula NO es opacidad: es VIDA (1 = entera; al bajar, la llama se
// deshace en jirones con el borde nítido). En un MeshRenderer normal el color de vértice es blanco y arde sin fin.
// Flujos de vértice si se usa en partículas: Position, Color, UV, AgePercent, StableRandom.x
Shader "Descenso/VFX/LlamaCel"
{
    Properties
    {
        [Header(Paleta)]
        _ColorNucleo ("Nucleo", Color) = (1, 0.98, 0.86, 1)
        _ColorClaro ("Claro", Color) = (1, 0.90, 0.42, 1)
        _ColorCuerpo ("Cuerpo", Color) = (1, 0.66, 0.16, 1)
        _ColorSombra ("Sombra (borde)", Color) = (0.93, 0.36, 0.10, 1)
        _ColorTinta ("Tinta del contorno (alfa = fuerza)", Color) = (0.42, 0.07, 0.05, 1)

        [Header(Cortes de tono)]
        _CorteCuerpo ("Donde empieza el cuerpo", Range(0, 1)) = 0.2
        _CorteClaro ("Donde empieza el claro", Range(0, 1)) = 0.45
        _CorteNucleo ("Donde empieza el nucleo", Range(0, 1)) = 0.7
        _AlturaNucleo ("Hasta donde sube el nucleo", Range(0.05, 1)) = 0.42
        _Volumen ("Lenguas interiores (volumen)", Range(0, 0.6)) = 0.3
        _Tinta ("Grosor de la tinta", Range(0, 0.3)) = 0.05

        [Header(Forma)]
        _Ancho ("Ancho", Range(0.1, 1)) = 0.5
        _Afinado ("Afinado de la punta", Range(0.3, 3)) = 1.35
        _Base ("Estrechez de la base", Range(0, 1)) = 0.55
        _Rasgado ("Cuanto la rasga el ruido en picos", Range(0, 2)) = 0.85
        _Deforma ("Cuanto la tuerce el ruido", Range(0, 1)) = 0.55
        _Hombros ("Separacion de las lenguas laterales", Range(0, 0.8)) = 0.36
        _Laterales ("Lenguas laterales (0 = una sola)", Range(0, 1)) = 1

        [Header(Movimiento)]
        _Velocidad ("Velocidad de subida", Float) = 1.5
        _Escala ("Escala del ruido", Float) = 3.4
        _Vaiven ("Vaiven", Range(0, 0.5)) = 0.22
        _VelVaiven ("Velocidad del vaiven", Float) = 2.2
        _Cuadros ("Dibujos por segundo (0 = continuo)", Range(0, 30)) = 0
        _Semilla ("Semilla", Float) = 0

        _Brillo ("Brillo", Range(0.5, 3)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Prueba de profundidad", Float) = 8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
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
            float _CorteCuerpo, _CorteClaro, _CorteNucleo, _AlturaNucleo, _Volumen, _Tinta;
            float _Ancho, _Afinado, _Base, _Rasgado, _Deforma;
            float _Velocidad, _Escala, _Vaiven, _VelVaiven, _Cuadros, _Semilla, _Brillo;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;      // xy = uv, z = edad (0..1), w = azar estable
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ruido(float2 p)
            {
                float2 c = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(c), hash(c + float2(1, 0)), f.x), lerp(hash(c + float2(0, 1)), hash(c + float2(1, 1)), f.x), f.y);
            }

            float _Hombros, _Laterales;

            // Una lengua: base algo recogida, vientre ancho, punta afilada que se mece. 1 en el eje, 0 en el borde.
            float Lengua(float x, float y, float centro, float alto, float fase, float tiempo, float tuerce)
            {
                float h = y / alto;
                float mece = sin(h * 3.3 - tiempo * _VelVaiven + fase) * 0.65 + sin(h * 6.1 - tiempo * _VelVaiven * 1.7 + fase * 2.0) * 0.35;
                float dx = x - centro - mece * _Vaiven * h * alto + (tuerce - 0.5) * _Deforma * (0.15 + h) * alto;
                float ancho = _Ancho * alto * lerp(1.0 - _Base, 1.0, smoothstep(0.0, 0.25, h)) * pow(saturate(1.0 - h), _Afinado);
                return 1.0 - abs(dx) / max(ancho, 0.0005);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float semilla = _Semilla + i.uv.w * 37.0;
                float tiempo = _Time.y + semilla * 3.17;
                if (_Cuadros > 0.5) tiempo = floor(tiempo * _Cuadros) / _Cuadros;
                float sube = tiempo * _Velocidad;

                float x = (i.uv.x - 0.5) * 2.0;
                float y = i.uv.y;

                // Ruido que sube: uno grande que tuerce y rasga, otro fino que dibuja las lenguas de dentro.
                float2 q = float2(x * _Escala + semilla, y * _Escala * 0.75 - sube);
                float grande = ruido(q);
                float fino = ruido(q * 2.2 + float2(7.3, -sube * 0.7));

                // Tres lenguas unidas en una sola llama: la central alta y dos hombros más bajos, cada una con su vaivén.
                float v = max(Lengua(x, y, 0.0, 1.0, semilla, tiempo, grande), max(
                    Lengua(x, y, -_Hombros, 0.58, semilla + 2.1, tiempo * 1.13, grande) * _Laterales + (_Laterales - 1.0) * 9.0,
                    Lengua(x, y, _Hombros * 0.9, 0.72, semilla + 4.7, tiempo * 0.91, grande) * _Laterales + (_Laterales - 1.0) * 9.0));
                // El ruido se come la parte alta en valles: lo que queda entre ellos son los picos de la llama.
                v -= (grande * 0.55 + fino * 0.45) * _Rasgado * smoothstep(0.1, 0.9, y);
                // Vida: al acabarse, la llama se deshace en jirones de arriba abajo.
                float vida = saturate(i.color.a);
                v -= (1.0 - vida) * (0.55 + fino * 0.9 + y * 0.6);
                v *= smoothstep(0.0, 0.03, y);

                float aa = max(fwidth(v) * 0.9, 0.004);
                float dentro = smoothstep(-aa, aa, v);
                if (dentro <= 0.001) return fixed4(0, 0, 0, 0);

                // Tonos: las fronteras se desplazan con el ruido fino, así cada tono tiene su propia silueta de llama.
                float t = v + (fino - 0.5) * _Volumen;
                                fixed3 col = _ColorSombra.rgb;
                col = lerp(col, _ColorCuerpo.rgb, smoothstep(_CorteCuerpo - aa, _CorteCuerpo + aa, t));
                col = lerp(col, _ColorClaro.rgb, smoothstep(_CorteClaro - aa, _CorteClaro + aa, t));
                col = lerp(col, _ColorNucleo.rgb, smoothstep(_CorteNucleo - 0.25 - aa, _CorteNucleo - 0.25 + aa, t - y * (0.5 / _AlturaNucleo)));
                col = lerp(col, _ColorTinta.rgb, (1.0 - smoothstep(_Tinta - aa, _Tinta + aa, v)) * _ColorTinta.a * step(0.001, _Tinta));

                col *= i.color.rgb * _Brillo;
                return fixed4(col * dentro, dentro);
            }
            ENDCG
        }
    }
    Fallback Off
}
