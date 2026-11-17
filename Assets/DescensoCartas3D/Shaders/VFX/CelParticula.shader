// Partícula "cel": corta un campo del atlas T_Vfx_Atlas en tinta + tres tonos planos y lo erosiona con la vida.
//   R = tono, G = orden de erosión, B = hebras, A = distancia a la silueta (0.5 = borde).
// El alfa del color de la partícula NO es opacidad: es VIDA. Con alfa 1 la forma está entera; al bajar, la erosión
// se la come en el orden pintado en G, siempre con borde nítido y contorno de tinta. El RGB del color tiñe.
// Flujos de vértice que espera (los pone el constructor de prefabs): Position, Color, UV, AgePercent, StableRandom.x
Shader "Descenso/VFX/CelParticula"
{
    Properties
    {
        _MainTex ("Atlas de campos", 2D) = "white" {}
        _Celdas ("Celdas por lado del atlas", Float) = 8

        [Header(Paleta)]
        _ColorNucleo ("Nucleo", Color) = (1, 0.96, 0.78, 1)
        _ColorCuerpo ("Cuerpo", Color) = (1, 0.78, 0.23, 1)
        _ColorSombra ("Sombra", Color) = (0.94, 0.45, 0.12, 1)
        _ColorTinta ("Tinta del contorno (alfa = fuerza)", Color) = (0.48, 0.08, 0.06, 1)
        _ColorHebra ("Hebras", Color) = (1, 1, 0.9, 1)

        [Header(Cortes)]
        _CorteNucleo ("Corte del nucleo", Range(0, 1)) = 0.66
        _CorteCuerpo ("Corte del cuerpo", Range(0, 1)) = 0.33
        _Tinta ("Grosor de la tinta", Range(0, 1)) = 0.22
        _Hebras ("Fuerza de las hebras", Range(0, 1)) = 0.85

        [Header(Vida)]
        _FiloErosion ("Filo de la erosion", Range(1, 16)) = 6
        _NucleoCae ("El nucleo se apaga con la vida", Range(0, 1)) = 0.25
        _Entrada ("Entrada del trazo (fraccion de vida, 0 = no)", Range(0, 1)) = 0
        _Pasos ("Pasos de erosion (0 = continuo)", Range(0, 24)) = 0

        [Header(Dibujo a mano)]
        _Hervor ("Hervor del contorno", Range(0, 0.06)) = 0.012
        _FpsHervor ("Dibujos por segundo", Range(1, 30)) = 12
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

            sampler2D _MainTex;
            float _Celdas;
            fixed4 _ColorNucleo, _ColorCuerpo, _ColorSombra, _ColorTinta, _ColorHebra;
            float _CorteNucleo, _CorteCuerpo, _Tinta, _Hebras;
            float _FiloErosion, _NucleoCae, _Entrada, _Pasos;
            float _Hervor, _FpsHervor, _Brillo;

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

            fixed4 frag(v2f i) : SV_Target
            {
                // Hervor: el contorno tiembla a saltos, como dibujos sucesivos.
                float2 cell = frac(i.uv.xy * _Celdas);
                float tick = floor(_Time.y * _FpsHervor + i.uv.w * 7.0);
                float2 q = cell * 5.0 + tick * 3.71 + i.uv.w * 19.0;
                float2 boil = (float2(vnoise(q), vnoise(q + 17.3)) - 0.5) * 2.0 * _Hervor / _Celdas;
                fixed4 t = tex2D(_MainTex, i.uv.xy + boil);

                float life = i.color.a;
                if (_Pasos > 0.5) life = ceil(life * _Pasos) / _Pasos;
                float f = min((t.a - 0.5) * 2.0, (t.g - (1.0 - life) * 1.05) * _FiloErosion);
                if (_Entrada > 0.001)
                {
                    float appear = saturate(i.uv.z / _Entrada) * 1.08;
                    f = min(f, (appear - t.g) * _FiloErosion);
                }
                float aa = fwidth(f) * 0.75 + 1e-4;
                float alpha = smoothstep(-aa, aa, f);
                clip(alpha - 0.004);

                float tone = t.r - (1.0 - life) * _NucleoCae;
                float ta = fwidth(tone) * 0.75 + 1e-4;
                fixed3 col = lerp(_ColorSombra.rgb, _ColorCuerpo.rgb, smoothstep(_CorteCuerpo - ta, _CorteCuerpo + ta, tone));
                col = lerp(col, _ColorNucleo.rgb, smoothstep(_CorteNucleo - ta, _CorteNucleo + ta, tone));
                col = lerp(col, _ColorHebra.rgb, step(0.5, t.b) * _Hebras);
                float ink = 1.0 - smoothstep(_Tinta - aa, _Tinta + aa, f);
                col = lerp(col, _ColorTinta.rgb, ink * _ColorTinta.a);
                col *= i.color.rgb * _Brillo;
                return fixed4(col * alpha, alpha);
            }
            ENDCG
        }
    }
}
