// Piedra "cel" en tonos sólidos: ruinas, muro de la isla, rocas, braseros y cristales. Sin texturas ni dibujos (DAI-24):
// la pieza es luz en tres bandas planas (cenital, de lado, sombra) con una dirección fija, un canto cian en las caras
// que miran al abismo y niebla por distancia y por profundidad. La niebla y la luz vienen del componente AmbienteAbismo
// (globales), así todas las piezas se funden igual con el fondo. Con el medio igual que la sombra (como M_Roca) la
// pieza queda en dos tonos.
//
// Variedad por pieza (_VariacionPieza, 0 = todas iguales): cada objeto desplaza su tono dentro de la paleta del
// material según su posición en el mundo. La semilla sale de la traslación de unity_ObjectToWorld, solo de x y z, y
// no de la altura: las rocas flotan (Flotacion sube y baja y las inclina, sin moverlas de lado), y con la altura en
// la semilla cambiarían de tono al mecerse. Dos piezas del mismo material en el mismo punto del suelo (poco
// frecuente) saldrían igual. Pierde sentido si la pieza se agrupa en un lote estático o dinámico (el lote deja la
// matriz en la identidad): por eso el SubShader lleva DisableBatching, y las piezas no se marcan Static.
// El desplazamiento tiene dos partes: brillo (más claro o más oscuro) y un empuje hacia _TonoVariante, un
// multiplicador de color (por defecto, hacia un verde musgo).
//
// _SuavizadoBandas funde el corte entre bandas de luz en un margen pequeño de ángulo (0 = corte seco): una pieza que
// se mece (Flotacion) deja de cambiar de banda de golpe en las caras que rozan el corte.
//
// Destino: Built-in Render Pipeline, una sola pasada opaca, shader model 3.0. Sin variantes (sin palabras clave) y
// sin muestras de textura: coste por fragmento = la luz y la niebla. _UsarVertice es un valor del material, no una
// palabra clave.
Shader "Descenso/Entorno/PiedraCel"
{
    Properties
    {
        [Header(Sombreado)]
        _ColorLuz ("Luz cenital", Color) = (0.25, 0.52, 0.50, 1)
        _ColorMedio ("Luz de lado (igual que la sombra = dos tonos)", Color) = (0.12, 0.33, 0.33, 1)
        _ColorSombra ("Sombra", Color) = (0.12, 0.33, 0.33, 1)
        _CorteLuz ("Corte de la luz cenital", Range(-1, 1)) = 0.62
        _CorteSombra ("Corte de la sombra", Range(-1, 1)) = 0.02
        _SuavizadoBandas ("Suavizado del corte entre bandas", Range(0, 0.1)) = 0
        _ColorCanto ("Canto de luz del abismo", Color) = (0.36, 0.91, 0.85, 1)
        _FuerzaCanto ("Fuerza del canto", Range(0, 1)) = 0
        _Niebla ("Cuanta niebla recibe", Range(0, 1.5)) = 1
        [Toggle] _UsarVertice ("El color de vertice multiplica", Float) = 1
        [Header(Variedad por pieza)]
        _VariacionPieza ("Variacion entre piezas (0 = todas iguales)", Range(0, 1)) = 0
        _TonoVariante ("Hacia donde se desplaza el tono (multiplicador)", Color) = (1.3, 1.12, 0.82, 1)
        [Header(Contorno)]
        // Lo lee el componente ContornoTinta de la camara, no este shader: con 1, la pieza se dibuja en la mascara
        // (paso MascaraSinAristas) y el contorno solo le pinta la silueta, no las aristas entre sus caras.
        [Toggle] _SinAristasDeTinta ("Sin aristas de tinta (solo silueta)", Float) = 1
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

            fixed4 _ColorLuz, _ColorMedio, _ColorSombra, _ColorCanto, _TonoVariante;
            float _CorteLuz, _CorteSombra, _SuavizadoBandas, _FuerzaCanto, _Niebla, _UsarVertice, _VariacionPieza;

            // Suavizado minimo de las bandas: con 0 exacto smoothstep dividiria por cero; asi queda un corte seco.
            static const float SUAVIZADO_MINIMO = 0.0001;
            // Semilla por posicion: hash clasico de seno (dos coeficientes distintos para dos numeros independientes).
            static const float2 SEMILLA_A = float2(12.9898, 78.233);
            static const float2 SEMILLA_B = float2(39.3468, 11.135);
            static const float HASH_ESCALA = 43758.5453;
            // Cuanto puede aclarar y oscurecer el brillo de una pieza con _VariacionPieza = 1.
            static const float BRILLO_MAS = 0.25;
            static const float BRILLO_MENOS = 0.35;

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
                float2 semilla : TEXCOORD2;   // dos numeros 0..1 de la posicion base de la pieza
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                // Posicion base de la pieza (traslacion de la matriz), sin la altura: ver la cabecera.
                float2 posBase = float2(unity_ObjectToWorld._m03, unity_ObjectToWorld._m23);
                o.semilla = float2(frac(sin(dot(posBase, SEMILLA_A)) * HASH_ESCALA), frac(sin(dot(posBase, SEMILLA_B)) * HASH_ESCALA));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 lightDir = dot(_AbLuzDir.xyz, _AbLuzDir.xyz) > 0.01 ? normalize(_AbLuzDir.xyz) : normalize(float3(-0.4, 0.8, -0.45));
                float ndl = dot(n, lightDir);
                // Tres bandas con un corte seco (suavizado 0) o fundido en un margen pequeno alrededor de cada corte.
                float suavizado = max(_SuavizadoBandas, SUAVIZADO_MINIMO);
                float luz = smoothstep(_CorteLuz - suavizado, _CorteLuz + suavizado, ndl);
                float medio = smoothstep(_CorteSombra - suavizado, _CorteSombra + suavizado, ndl);
                fixed3 col = lerp(lerp(_ColorSombra.rgb, _ColorMedio.rgb, medio), _ColorLuz.rgb, luz);
                col = lerp(col, _ColorCanto.rgb, saturate(-n.y * 1.6 - 0.2) * _FuerzaCanto);
                if (_UsarVertice > 0.5) col *= i.color.rgb;

                // Variedad por pieza: brillo entre (1 - menos) y (1 + mas), y un empuje hacia el tono variante.
                col *= 1.0 + _VariacionPieza * lerp(-BRILLO_MENOS, BRILLO_MAS, i.semilla.x);
                col = lerp(col, col * _TonoVariante.rgb, i.semilla.y * _VariacionPieza);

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

        // Mascara "sin aristas de tinta": ContornoTinta dibuja con este paso (por nombre, desde un CommandBuffer) las
        // piezas cuyo material tiene _SinAristasDeTinta = 1. El pipeline normal nunca lo ejecuta (LightMode propio).
        // Escribe 1 donde la pieza esta delante de lo ya dibujado, comprobando contra la textura de profundidad de la
        // camara: una roca tapada por una torre no le quita a la torre sus aristas.
        Pass
        {
            Name "MascaraSinAristas"
            Tags { "LightMode" = "MascaraSinAristas" }
            ZWrite Off
            ZTest Always
            Cull Back

            CGPROGRAM
            #pragma vertex vertMascara
            #pragma fragment fragMascara
            #pragma target 3.0
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            // Margen relativo de profundidad para aceptar la propia superficie de la pieza (la textura de profundidad
            // se escribio con otro paso y otra precision).
            static const float TOLERANCIA_PROFUNDIDAD = 0.004;

            struct v2fMascara { float4 pos : SV_POSITION; float4 scr : TEXCOORD0; float eye : TEXCOORD1; };

            v2fMascara vertMascara(appdata_base v)
            {
                v2fMascara o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.scr = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.eye);
                return o;
            }

            fixed4 fragMascara(v2fMascara i) : SV_Target
            {
                float escena = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.scr)));
                clip(escena * (1.0 + TOLERANCIA_PROFUNDIDAD) - i.eye);
                return fixed4(1, 1, 1, 1);
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
