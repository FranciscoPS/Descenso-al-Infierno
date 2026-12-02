// Las paredes de las hendiduras de la isla rota (DAI-31): donde la isla se parte, la piedra se ve por dentro. Arriba, el
// canto de piedra con la misma luz en bandas que la losa (PiedraCel); debajo, la luz carmesí que sube del fondo, en bandas
// planas que se encienden hacia abajo hasta la brasa junto a la cinta de la grieta; más abajo de la brasa, oscuro.
//
// La malla es IslaRota (la genera IslaRotaBuilder): UV.x es la profundidad del punto bajo la losa, en unidades de la isla
// (0 en el labio, ~0,77 al pie del muro de arriba). Cerrada la isla, las paredes de las dos orillas quedan pegadas de
// espaldas bajo la losa y no se ven: el Offset las empuja un pelo hacia atrás para que la losa gane siempre en su borde.
//
// Va en la cola opaca con RenderType propio, sin paso de sombras y sin Fallback: queda fuera de las texturas de
// profundidad y de normales de la cámara, así que ContornoTinta ve el hueco de la hendidura y entinta los dos labios.
// La niebla es la de AmbienteAbismo, como en PiedraCel; las bandas de luz reciben menos (brillan desde abajo).
//
// Pipeline: Built-in (forward), PC. Presupuesto: una pasada sin texturas ni variantes; las bandas HDR (> 1) entran en el
// resplandor de PostBelmont.
Shader "Descenso/Entorno/Hendidura"
{
    Properties
    {
        [Header(Canto de piedra (los valores de M_Losa))]
        _ColorLuz ("Luz cenital", Color) = (0.43, 0.62, 0.49, 1)
        _ColorMedio ("Luz de lado", Color) = (0.25, 0.42, 0.34, 1)
        _ColorSombra ("Sombra", Color) = (0.25, 0.42, 0.34, 1)
        _CorteLuz ("Corte de la luz cenital", Range(-1, 1)) = 0.62
        _CorteSombra ("Corte de la sombra", Range(-1, 1)) = 0.02
        _VariacionPieza ("Variacion entre piezas (como la losa)", Range(0, 1)) = 0.4
        _TonoVariante ("Hacia donde se desplaza el tono (multiplicador)", Color) = (1.3, 1.12, 0.82, 1)

        [Header(Luz desde abajo (bandas por profundidad bajo la losa))]
        _FinPiedra ("Fin del canto de piedra", Range(0, 0.5)) = 0.07
        _ColorCarmesiOscuro ("Carmesi oscuro", Color) = (0.2, 0.025, 0.045, 1)
        _FinCarmesiOscuro ("Fin del carmesi oscuro", Range(0, 1)) = 0.22
        [HDR] _ColorCarmesi ("Carmesi", Color) = (0.62, 0.05, 0.09, 1)
        _FinCarmesi ("Fin del carmesi", Range(0, 1)) = 0.5
        [HDR] _ColorBrasa ("Brasa (junto al fondo)", Color) = (1.9, 0.5, 0.16, 1)
        _FinBrasa ("Fin de la brasa (el fondo de la grieta)", Range(0, 1.5)) = 0.75
        _ColorFondo ("Bajo el fondo", Color) = (0.05, 0.01, 0.02, 1)

        [Header(Niebla)]
        _Niebla ("Niebla en el canto de piedra", Range(0, 1.5)) = 0.55
        _NieblaLuz ("Niebla en las bandas de luz", Range(0, 1.5)) = 0.2
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Hendidura" "DisableBatching" = "True" "IgnoreProjector" = "True" }

        Pass
        {
            Cull Back
            ZWrite On
            // Cerrada, la losa gana en el borde común.
            Offset 1, 1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _ColorLuz, _ColorMedio, _ColorSombra, _TonoVariante;
            float _CorteLuz, _CorteSombra, _VariacionPieza;
            fixed4 _ColorCarmesiOscuro, _ColorFondo;
            half4 _ColorCarmesi, _ColorBrasa;
            float _FinPiedra, _FinCarmesiOscuro, _FinCarmesi, _FinBrasa, _Niebla, _NieblaLuz;

            // Los mismos que PiedraCel: la variedad por pieza sale igual que en la losa.
            static const float2 SEMILLA_A = float2(12.9898, 78.233);
            static const float2 SEMILLA_B = float2(39.3468, 11.135);
            static const float HASH_ESCALA = 43758.5453;
            static const float BRILLO_MAS = 0.25;
            static const float BRILLO_MENOS = 0.35;

            // Globales de AmbienteAbismo.
            float4 _AbLuzDir;
            fixed4 _AbNieblaCerca, _AbNieblaLejos;
            float4 _AbNieblaRango;
            float4 _AbNieblaAltura;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float2 semilla : TEXCOORD2;
                float profundidad : TEXCOORD3;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.profundidad = v.uv.x;
                float2 posBase = float2(unity_ObjectToWorld._m03, unity_ObjectToWorld._m23);
                o.semilla = float2(frac(sin(dot(posBase, SEMILLA_A)) * HASH_ESCALA), frac(sin(dot(posBase, SEMILLA_B)) * HASH_ESCALA));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float d = i.profundidad;

                // El canto: la piedra de la losa con su luz en bandas.
                float3 n = normalize(i.normal);
                float3 lightDir = dot(_AbLuzDir.xyz, _AbLuzDir.xyz) > 0.01 ? normalize(_AbLuzDir.xyz) : normalize(float3(-0.4, 0.8, -0.45));
                float ndl = dot(n, lightDir);
                half3 piedra = lerp(lerp(_ColorSombra.rgb, _ColorMedio.rgb, step(_CorteSombra, ndl)), _ColorLuz.rgb, step(_CorteLuz, ndl));
                piedra *= 1.0 + _VariacionPieza * lerp(-BRILLO_MENOS, BRILLO_MAS, i.semilla.x);
                piedra = lerp(piedra, piedra * _TonoVariante.rgb, i.semilla.y * _VariacionPieza);

                // La luz de abajo: bandas planas que se encienden con la profundidad, y oscuro bajo el fondo.
                half3 luz = _ColorCarmesiOscuro.rgb;
                luz = lerp(luz, _ColorCarmesi.rgb, step(_FinCarmesiOscuro, d));
                luz = lerp(luz, _ColorBrasa.rgb, step(_FinCarmesi, d));
                luz = lerp(luz, _ColorFondo.rgb, step(_FinBrasa, d));

                float esPiedra = step(d, _FinPiedra);
                half3 col = lerp(luz, piedra, esPiedra);

                float dist = distance(_WorldSpaceCameraPos, i.wpos);
                float span = max(0.01, _AbNieblaRango.y - _AbNieblaRango.x);
                float fd = _AbNieblaRango.y > 0.0 ? saturate((dist - _AbNieblaRango.x) / span) : 0.0;
                float fh = _AbNieblaAltura.y > 0.0 ? saturate((_AbNieblaAltura.x - i.wpos.y) / _AbNieblaAltura.y) * _AbNieblaAltura.z : 0.0;
                float fog = saturate(1.0 - (1.0 - fd) * (1.0 - fh)) * lerp(_NieblaLuz, _Niebla, esPiedra);
                fog = min(fog, _AbNieblaRango.z > 0.0 ? _AbNieblaRango.z : 1.0);
                col = lerp(col, lerp(_AbNieblaCerca.rgb, _AbNieblaLejos.rgb, fd), fog);
                return half4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
