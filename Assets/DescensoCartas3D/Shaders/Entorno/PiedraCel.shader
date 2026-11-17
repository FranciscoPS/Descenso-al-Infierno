// Piedra "cel": sillería y roca del abismo. Luz en tres bandas planas (cenital, de lado, sombra) con una dirección
// fija, textura de canales proyectada por el eje dominante (R = tono del bloque, G = tinta, B = filete de luz),
// canto cian en las caras que miran al abismo y niebla por distancia y por profundidad. La niebla y la luz vienen
// del componente AmbienteAbismo (globales), así todas las piezas se funden igual con el fondo.
Shader "Descenso/Entorno/PiedraCel"
{
    Properties
    {
        _MainTex ("Canales (R tono, G tinta, B filete)", 2D) = "white" {}
        _Escala ("Tamano del mosaico (unidades de mundo)", Float) = 2.5
        _ColorLuz ("Luz cenital", Color) = (0.36, 0.62, 0.58, 1)
        _ColorMedio ("Luz de lado", Color) = (0.20, 0.42, 0.42, 1)
        _ColorSombra ("Sombra", Color) = (0.07, 0.22, 0.24, 1)
        _ColorTinta ("Tinta", Color) = (0.03, 0.10, 0.11, 1)
        _ColorFilete ("Filete de luz", Color) = (0.56, 0.84, 0.78, 1)
        _CorteLuz ("Corte de la luz cenital", Range(-1, 1)) = 0.62
        _CorteSombra ("Corte de la sombra", Range(-1, 1)) = 0.02
        _Variacion ("Variacion de tono de la textura", Range(0, 1)) = 0.45
        _TintaTextura ("Fuerza de la tinta", Range(0, 1)) = 0.9
        _Filetes ("Fuerza de los filetes", Range(0, 1)) = 0.6
        _ColorCanto ("Canto de luz del abismo", Color) = (0.36, 0.91, 0.85, 1)
        _FuerzaCanto ("Fuerza del canto", Range(0, 1)) = 0.35
        _Niebla ("Cuanta niebla recibe", Range(0, 1.5)) = 1
        [Toggle] _UsarVertice ("El color de vertice multiplica", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "DisableBatching" = "True" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Escala;
            fixed4 _ColorLuz, _ColorMedio, _ColorSombra, _ColorTinta, _ColorFilete, _ColorCanto;
            float _CorteLuz, _CorteSombra, _Variacion, _TintaTextura, _Filetes, _FuerzaCanto, _Niebla, _UsarVertice;
            // Globales de AmbienteAbismo.
            float4 _AbLuzDir;          // xyz = hacia la luz
            fixed4 _AbNieblaCerca, _AbNieblaLejos;
            float4 _AbNieblaRango;     // x = inicio, y = fin (distancia a la cámara), z = máximo
            float4 _AbNieblaAltura;    // x = altura donde empieza, y = espesor hacia abajo, z = fuerza

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 opos : TEXCOORD2;
                float3 onormal : TEXCOORD3;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                // La textura va pegada a la pieza: se proyecta en su espacio propio (con su escala, para que el mosaico
                // mida lo mismo en todas), no en el del mundo. Asi una roca que flota o gira se lleva su dibujo consigo.
                float3 escala = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                o.opos = v.vertex.xyz * escala;
                o.onormal = v.normal;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 a = abs(normalize(i.onormal));
                float2 uv = a.y >= a.x && a.y >= a.z ? i.opos.xz : (a.x >= a.z ? i.opos.zy : i.opos.xy);
                fixed4 t = tex2D(_MainTex, uv / max(0.01, _Escala));

                float3 lightDir = dot(_AbLuzDir.xyz, _AbLuzDir.xyz) > 0.01 ? normalize(_AbLuzDir.xyz) : normalize(float3(-0.4, 0.8, -0.45));
                float ndl = dot(n, lightDir);
                fixed3 col = ndl > _CorteLuz ? _ColorLuz.rgb : (ndl > _CorteSombra ? _ColorMedio.rgb : _ColorSombra.rgb);
                col *= lerp(1.0 - _Variacion, 1.0, t.r);
                col = lerp(col, _ColorFilete.rgb, t.b * _Filetes * step(_CorteSombra, ndl));
                col = lerp(col, _ColorTinta.rgb, t.g * _TintaTextura);
                col = lerp(col, _ColorCanto.rgb, saturate(-n.y * 1.6 - 0.2) * _FuerzaCanto);
                if (_UsarVertice > 0.5) col *= i.color.rgb;

                float dist = distance(_WorldSpaceCameraPos, i.wpos);
                float span = max(0.01, _AbNieblaRango.y - _AbNieblaRango.x);
                float fd = _AbNieblaRango.y > 0.0 ? saturate((dist - _AbNieblaRango.x) / span) : 0.0;
                float fh = _AbNieblaAltura.y > 0.0 ? saturate((_AbNieblaAltura.x - i.wpos.y) / _AbNieblaAltura.y) * _AbNieblaAltura.z : 0.0;
                float fog = saturate(1.0 - (1.0 - fd) * (1.0 - fh)) * _Niebla;
                fog = min(fog, _AbNieblaRango.z > 0.0 ? _AbNieblaRango.z : 1.0);
                col = lerp(col, lerp(_AbNieblaCerca.rgb, _AbNieblaLejos.rgb, fd), fog);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
