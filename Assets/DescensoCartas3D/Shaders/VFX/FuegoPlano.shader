// Fuego plano dibujado a mano (Belmont's Curse): tres lenguas con el borde nítido, tres tonos sin
// degradado (base naranja, cuerpo amarillo, núcleo crema) y un ruido que sube y deshilacha las puntas.
// Se usa en el fondo (las llamas que asoman por abajo), detrás del Juez y donde haga falta una llama
// de tablero. Un quad con UV: x a lo ancho, y de la base (0) a la punta (1).
Shader "Descenso/VFX/FuegoPlano"
{
    Properties
    {
        _ColorBase ("Base (naranja)", Color) = (0.96, 0.44, 0.12, 1)
        _ColorBody ("Cuerpo (amarillo)", Color) = (1.0, 0.84, 0.36, 1)
        _ColorCore ("Núcleo (crema)", Color) = (1.0, 0.97, 0.84, 1)
        _ColorEdge ("Borde oscuro", Color) = (0.55, 0.12, 0.08, 1)
        _EdgeWidth ("Borde oscuro: grosor", Range(0, 0.3)) = 0.0
        _Width ("Ancho", Range(0.05, 0.6)) = 0.34
        _Taper ("Afinado de la punta", Range(0.2, 2.5)) = 0.8
        _Speed ("Velocidad de subida", Float) = 0.9
        _Scale ("Escala del ruido", Float) = 3.0
        _Distort ("Distorsión", Range(0, 1.5)) = 0.5
        _Sway ("Vaivén", Range(0, 0.3)) = 0.05
        _SwaySpeed ("Vaivén: velocidad", Float) = 1.3
        _Tongues ("Lenguas laterales", Range(0, 1)) = 1
        _CoreHeight ("Altura del núcleo", Range(0.1, 1)) = 0.6
        _Opacity ("Opacidad", Range(0, 1)) = 1
        _Brightness ("Brillo", Range(0, 3)) = 1
        _Seed ("Semilla", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            fixed4 _ColorBase;
            fixed4 _ColorBody;
            fixed4 _ColorCore;
            fixed4 _ColorEdge;
            float _EdgeWidth;
            float _Width;
            float _Taper;
            float _Speed;
            float _Scale;
            float _Distort;
            float _Sway;
            float _SwaySpeed;
            float _Tongues;
            float _CoreHeight;
            float _Opacity;
            float _Brightness;
            float _Seed;

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                output.color = input.color;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(cell);
                float b = Hash(cell + float2(1.0, 0.0));
                float c = Hash(cell + float2(0.0, 1.0));
                float d = Hash(cell + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return ValueNoise(p) * 0.6 + ValueNoise(p * 2.1 + 7.3) * 0.3 + ValueNoise(p * 4.3 + 1.7) * 0.1;
            }

            // Distancia normalizada al eje de una lengua: 0 en el eje, 1 en el borde, >1 fuera.
            float Tongue(float2 uv, float centerX, float heightScale, float phase, float time)
            {
                float y = uv.y / heightScale;
                if (y > 1.0) return 9.0;
                float sway = sin(time * _SwaySpeed + phase + y * 3.0) * _Sway * y;
                float noise = Fbm(float2(uv.x * _Scale + phase, y * _Scale - time * _Speed)) - 0.5;
                // Vientre ancho, base algo más estrecha y punta afilada.
                float width = _Width * heightScale * pow(saturate(1.0 - y), _Taper) * (0.55 + 0.45 * smoothstep(0.0, 0.3, y));
                width = max(width, 0.0001);
                float dx = uv.x - centerX - sway + noise * _Distort * (0.15 + y) * width * 2.0;
                return abs(dx) / width;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float time = _Time.y + _Seed * 7.31;
                float2 uv = input.uv;
                float d = Tongue(uv, 0.5, 1.0, _Seed, time);
                d = min(d, lerp(9.0, Tongue(uv, 0.30, 0.56, _Seed + 2.1, time * 1.1), _Tongues));
                d = min(d, lerp(9.0, Tongue(uv, 0.70, 0.68, _Seed + 4.7, time * 0.93), _Tongues));

                float aa = fwidth(d) * 1.2 + 0.01;
                float outer = 1.0 - smoothstep(1.0 - aa, 1.0 + aa, d);
                float body = 1.0 - smoothstep(0.70 - aa, 0.70 + aa, d);
                float core = (1.0 - smoothstep(0.38 - aa, 0.38 + aa, d)) * (1.0 - smoothstep(_CoreHeight * 0.7, _CoreHeight, uv.y));
                float inner = 1.0 - smoothstep(1.0 - _EdgeWidth - aa, 1.0 - _EdgeWidth + aa, d);

                float3 color = lerp(_ColorEdge.rgb, _ColorBase.rgb, inner);
                color = lerp(color, _ColorBody.rgb, body);
                color = lerp(color, _ColorCore.rgb, core);

                float baseFade = smoothstep(0.0, 0.05, uv.y);
                float alpha = outer * _Opacity * baseFade * input.color.a;
                return fixed4(color * _Brightness * input.color.rgb, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}
