// Suelo del abismo bajo la mesa: un mar de fuego plano a dos tonos (estratos de ruido estirado que
// derivan despacio) que se funde con la bruma carmesí del cielo a lo lejos. Opaco, sin luz, pensado para
// un quad horizontal enorme visto desde la cámara picada del tablero: la bruma por distancia es lo que da
// la perspectiva atmosférica que un telón frontal no puede dar.
Shader "Descenso/VFX/Abismo"
{
    Properties
    {
        _ColorDark ("Estrato oscuro", Color) = (0.36, 0.045, 0.14, 1)
        _ColorLight ("Estrato claro", Color) = (0.47, 0.07, 0.19, 1)
        _ColorEmber ("Vetas de brasa", Color) = (0.86, 0.26, 0.20, 1)
        _Haze ("Bruma (color del cielo)", Color) = (0.62, 0.10, 0.27, 1)
        _HazeStart ("Bruma: empieza (distancia)", Float) = 34
        _HazeEnd ("Bruma: completa (distancia)", Float) = 95
        _Scale ("Escala de los estratos", Float) = 0.045
        _Stretch ("Estirado a lo ancho", Float) = 0.18
        _Speed ("Velocidad", Float) = 0.02
        _CutLight ("Corte claro", Range(0, 1)) = 0.56
        _CutEmber ("Corte de brasa", Range(0, 1)) = 0.78
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-10" }
        Cull Off
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            fixed4 _ColorDark;
            fixed4 _ColorLight;
            fixed4 _ColorEmber;
            fixed4 _Haze;
            float _HazeStart;
            float _HazeEnd;
            float _Scale;
            float _Stretch;
            float _Speed;
            float _CutLight;
            float _CutEmber;

            struct Attributes
            {
                float4 vertex : POSITION;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 worldPosition : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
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

            fixed4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.worldPosition.xz * _Scale;
                uv.x *= _Stretch;
                uv.x += _Time.y * _Speed;
                float n = ValueNoise(uv) * 0.65 + ValueNoise(uv * 2.3 + 7.1) * 0.35;
                float aa = fwidth(n) * 1.5 + 0.004;
                float light = smoothstep(_CutLight - aa, _CutLight + aa, n);
                float ember = smoothstep(_CutEmber - aa, _CutEmber + aa, n);
                float3 color = lerp(_ColorDark.rgb, _ColorLight.rgb, light);
                color = lerp(color, _ColorEmber.rgb, ember * 0.6);

                float distanceToCamera = distance(input.worldPosition, _WorldSpaceCameraPos);
                float haze = smoothstep(_HazeStart, _HazeEnd, distanceToCamera);
                color = lerp(color, _Haze.rgb, haze);
                return fixed4(color, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
