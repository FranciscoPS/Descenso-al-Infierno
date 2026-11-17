// Estela "cel": cinta para TrailRenderer, LineRenderer o las estelas de un sistema de partículas. Tres tonos planos
// a lo ancho (núcleo, cuerpo, sombra) con contorno de tinta; la cola se afila y se rompe en lenguas a saltos de
// dibujo. U corre a lo largo (0 = cabeza), V a lo ancho. El alfa del color es vida, como en CelParticula.
Shader "Descenso/VFX/CelEstela"
{
    Properties
    {
        [Header(Paleta)]
        _ColorNucleo ("Nucleo", Color) = (1, 0.96, 0.78, 1)
        _ColorCuerpo ("Cuerpo", Color) = (1, 0.78, 0.23, 1)
        _ColorSombra ("Sombra", Color) = (0.94, 0.45, 0.12, 1)
        _ColorTinta ("Tinta del contorno (alfa = fuerza)", Color) = (0.48, 0.08, 0.06, 1)

        [Header(Forma)]
        _CorteNucleo ("Corte del nucleo", Range(0, 1)) = 0.6
        _CorteCuerpo ("Corte del cuerpo", Range(0, 1)) = 0.3
        _Tinta ("Grosor de la tinta", Range(0, 0.5)) = 0.1
        _Afilado ("Afilado de la cola", Range(0.2, 4)) = 1.2
        _Rotura ("Rotura de la cola", Range(0, 1.5)) = 0.7
        _Frecuencia ("Frecuencia de las lenguas", Range(1, 30)) = 9
        _Velocidad ("Velocidad del dibujo", Range(-10, 10)) = 3
        _Fps ("Dibujos por segundo", Range(1, 30)) = 12
        [Toggle] _Invertir ("Invertir sentido (cabeza en U = 1)", Float) = 0
        _Brillo ("Brillo", Range(0.5, 3)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Prueba de profundidad", Float) = 8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+8" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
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

            fixed4 _ColorNucleo, _ColorCuerpo, _ColorSombra, _ColorTinta;
            float _CorteNucleo, _CorteCuerpo, _Tinta, _Afilado, _Rotura, _Frecuencia, _Velocidad, _Fps, _Invertir, _Brillo;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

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
                float u = _Invertir > 0.5 ? 1.0 - i.uv.x : i.uv.x;
                float across = 1.0 - abs(i.uv.y * 2.0 - 1.0);
                float time = floor(_Time.y * _Fps) / _Fps;
                float n = vnoise(float2(u * _Frecuencia - time * _Velocidad, i.uv.y * 3.0 + time * 0.7));
                float width = pow(saturate(1.0 - u), _Afilado);
                float life = i.color.a;
                float body = across - (1.0 - width) - n * u * _Rotura - (1.0 - life) * 0.9;
                float aa = fwidth(body) * 0.75 + 1e-4;
                float alpha = smoothstep(-aa, aa, body);
                clip(alpha - 0.004);
                fixed3 col = lerp(_ColorSombra.rgb, _ColorCuerpo.rgb, smoothstep(_CorteCuerpo - aa, _CorteCuerpo + aa, body));
                col = lerp(col, _ColorNucleo.rgb, smoothstep(_CorteNucleo - aa, _CorteNucleo + aa, body));
                float ink = 1.0 - smoothstep(_Tinta - aa, _Tinta + aa, body);
                col = lerp(col, _ColorTinta.rgb, ink * _ColorTinta.a);
                col *= i.color.rgb * _Brillo;
                return fixed4(col * alpha, alpha);
            }
            ENDCG
        }
    }
}
