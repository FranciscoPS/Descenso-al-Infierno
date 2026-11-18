// Piedra "cel": sillería y roca del abismo. Luz en tres bandas planas (cenital, de lado, sombra) con una dirección
// fija, textura de canales (R = tono del bloque, G = tinta, B = filete de luz), canto cian en las caras que miran al
// abismo y niebla por distancia y por profundidad. La niebla y la luz vienen del componente AmbienteAbismo
// (globales), así todas las piezas se funden igual con el fondo.
//
// La textura no lee UVs: se proyecta en el espacio propio de la pieza (con su escala, para que el mosaico mida lo
// mismo en todas; así una roca que flota o gira se lleva su dibujo consigo), de una de tres maneras:
// - Por eje dominante (_ProyeccionPorCara 0, _Triplanar 0, por defecto): cada cara toma el plano xz, zy o xy del eje
//   al que más mira. El dibujo corre seguido entre caras vecinas que caen en el mismo plano: piezas curvas de muchos
//   tramos (el muro de la isla, M_Isla_Muro). En mallas facetadas salta y se gira donde cambia el plano.
// - Por cara (_ProyeccionPorCara 1): cada cara se proyecta sobre su propio plano, con la base orientada por el
//   "arriba" de la pieza (hiladas horizontales en las caras verticales, sin estirar las inclinadas); el dibujo se
//   corta justo en las aristas. Para mallas de caras grandes y planas: las ruinas (M_Ruina). En una roca de muchas
//   caras pequeñas fragmenta el dibujo, por eso las rocas no lo usan.
// - Triplanar (_Triplanar 1, palabra clave _TRIPLANAR): las tres proyecciones mezcladas según cuánto mira la cara a
//   cada eje; _NitidezTriplanar concentra la mezcla en las caras diagonales, así la mayoría lee una sola proyección y
//   no se ve doble. El dibujo fluye sin cortes alrededor de la pieza: las rocas (M_Roca) y la raíz de la isla
//   (M_Isla_Roca). Con _Triplanar y _ProyeccionPorCara activos a la vez gana el triplanar.
//
// _SuavizadoBandas funde el corte entre bandas de luz en un margen pequeño de ángulo (0 = corte seco, el aspecto
// original): una pieza que se mece (Flotacion) deja de cambiar de banda de golpe en las caras que rozan el corte.
//
// Destino: Built-in Render Pipeline, una sola pasada opaca, shader model 3.0. Variantes: dos, por la palabra clave
// local _TRIPLANAR (shader_feature_local: el build solo conserva las que usan sus materiales). Coste por fragmento:
// una muestra de _MainTex sin _TRIPLANAR, tres con ella. _ProyeccionPorCara y _UsarVertice son valores del material,
// no palabras clave.
Shader "Descenso/Entorno/PiedraCel"
{
    Properties
    {
        [Header(Textura)]
        _MainTex ("Canales (R tono, G tinta, B filete)", 2D) = "white" {}
        _Escala ("Tamano del mosaico (unidades de mundo)", Float) = 2.5
        [Toggle] _ProyeccionPorCara ("Proyectar sobre el plano de cada cara (ruinas)", Float) = 0
        [Toggle(_TRIPLANAR)] _Triplanar ("Mezclar las tres proyecciones (rocas)", Float) = 0
        _NitidezTriplanar ("Nitidez de la mezcla triplanar", Range(1, 16)) = 8
        [Header(Sombreado)]
        _ColorLuz ("Luz cenital", Color) = (0.36, 0.62, 0.58, 1)
        _ColorMedio ("Luz de lado", Color) = (0.20, 0.42, 0.42, 1)
        _ColorSombra ("Sombra", Color) = (0.07, 0.22, 0.24, 1)
        _ColorTinta ("Tinta", Color) = (0.03, 0.10, 0.11, 1)
        _ColorFilete ("Filete de luz", Color) = (0.56, 0.84, 0.78, 1)
        _CorteLuz ("Corte de la luz cenital", Range(-1, 1)) = 0.62
        _CorteSombra ("Corte de la sombra", Range(-1, 1)) = 0.02
        _SuavizadoBandas ("Suavizado del corte entre bandas", Range(0, 0.1)) = 0
        _Variacion ("Variacion de tono de la textura", Range(0, 1)) = 0.45
        _TintaTextura ("Fuerza de la tinta", Range(0, 1)) = 0.9
        _Filetes ("Fuerza de los filetes", Range(0, 1)) = 0.6
        _ColorCanto ("Canto de luz del abismo", Color) = (0.36, 0.91, 0.85, 1)
        _FuerzaCanto ("Fuerza del canto", Range(0, 1)) = 0.35
        _Niebla ("Cuanta niebla recibe", Range(0, 1.5)) = 1
        [Toggle] _UsarVertice ("El color de vertice multiplica", Float) = 1
        [Header(Contorno)]
        // Lo lee el componente ContornoTinta de la camara, no este shader: con 1, la pieza se dibuja en la mascara
        // (paso MascaraSinAristas) y el contorno solo le pinta la silueta, no las aristas entre sus caras.
        [Toggle] _SinAristasDeTinta ("Sin aristas de tinta (solo silueta)", Float) = 0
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
            #pragma shader_feature_local _TRIPLANAR
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Escala;
            fixed4 _ColorLuz, _ColorMedio, _ColorSombra, _ColorTinta, _ColorFilete, _ColorCanto;
            float _CorteLuz, _CorteSombra, _SuavizadoBandas, _Variacion, _TintaTextura, _Filetes, _FuerzaCanto, _Niebla, _UsarVertice;
            float _ProyeccionPorCara;  // 0 = por eje dominante, 1 = sobre el plano de cada cara
            float _NitidezTriplanar;   // exponente de los pesos de la mezcla triplanar

            // Proyeccion por cara: |n.y| de la normal (espacio de objeto) a partir del cual la cara cuenta como horizontal.
            // Ahi el "arriba" de la pieza es casi paralelo a la normal y su producto vectorial degenera, asi que la base de
            // la cara se orienta por el fondo de la pieza en su lugar.
            static const float UMBRAL_CARA_HORIZONTAL = 0.99;
            static const float3 REFERENCIA_CARA_VERTICAL = float3(0, 1, 0);    // "arriba" de la pieza
            static const float3 REFERENCIA_CARA_HORIZONTAL = float3(0, 0, 1);  // fondo de la pieza (suelos y techos)
            // Suavizado minimo de las bandas: con 0 exacto smoothstep dividiria por cero; asi queda un corte seco.
            static const float SUAVIZADO_MINIMO = 0.0001;
            static const float ESCALA_MINIMA = 0.01;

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
                // Espacio propio de la pieza, con su escala: el mosaico mide lo mismo en todas y va pegado a la pieza.
                // La normal se lleva al mismo espacio (dividida por la escala, como la inversa traspuesta), para que la
                // base de cada cara y los pesos triplanares sigan siendo correctos con una escala no uniforme.
                float3 escala = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                o.opos = v.vertex.xyz * escala;
                o.onormal = v.normal / max(escala, ESCALA_MINIMA);
                return o;
            }

            // Textura de canales en el punto p (espacio de la pieza, ya dividido por el mosaico) para una cara de
            // normal nObjeto (constante en toda la cara en las mallas de MallaCel).
            fixed4 Canales(float3 p, float3 nObjeto)
            {
            #ifdef _TRIPLANAR
                // Tres proyecciones mezcladas por cuanto mira la cara a cada eje. La nitidez concentra la mezcla en las
                // caras diagonales: casi todas leen una sola proyeccion y el dibujo no se ve doble.
                // Los pesos se miden contra el eje mayor antes de elevarlos: la suma queda entre 1 y 3, asi la
                // normalizacion no necesita guarda y una normal nula no produce NaN.
                float3 a = abs(nObjeto);
                float3 w = pow(a / max(max(a.x, max(a.y, a.z)), ESCALA_MINIMA), _NitidezTriplanar);
                w /= w.x + w.y + w.z;
                return tex2D(_MainTex, p.zy) * w.x + tex2D(_MainTex, p.xz) * w.y + tex2D(_MainTex, p.xy) * w.z;
            #else
                // Por eje dominante: el plano xz, zy o xy del eje al que mas mira la cara.
                float3 a = abs(nObjeto);
                float2 uvEje = a.y >= a.x && a.y >= a.z ? p.xz : (a.x >= a.z ? p.zy : p.xy);
                // Por cara: el plano de la propia cara. Base (u, v) dentro de ese plano: u = referencia x normal queda
                // horizontal y v = normal x u sube por la cara, asi las hiladas no se tuercen ni se estiran en las caras
                // inclinadas. En caras alineadas con los ejes sale el mismo plano que por eje dominante (a veces en espejo).
                float3 referencia = lerp(REFERENCIA_CARA_VERTICAL, REFERENCIA_CARA_HORIZONTAL, step(UMBRAL_CARA_HORIZONTAL, abs(nObjeto.y)));
                float3 ejeU = normalize(cross(referencia, nObjeto));
                float3 ejeV = cross(nObjeto, ejeU);
                float2 uvCara = float2(dot(p, ejeU), dot(p, ejeV));
                // Seleccion por un valor uniforme del material (no una rama por fragmento): con el modo apagado no se
                // mezcla nada de uvCara, asi una normal degenerada no contamina el resultado.
                float2 uv = _ProyeccionPorCara > 0.5 ? uvCara : uvEje;
                return tex2D(_MainTex, uv);
            #endif
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 nObjeto = normalize(i.onormal);
                fixed4 t = Canales(i.opos / max(ESCALA_MINIMA, _Escala), nObjeto);

                float3 lightDir = dot(_AbLuzDir.xyz, _AbLuzDir.xyz) > 0.01 ? normalize(_AbLuzDir.xyz) : normalize(float3(-0.4, 0.8, -0.45));
                float ndl = dot(n, lightDir);
                // Tres bandas con un corte seco (suavizado 0) o fundido en un margen pequeno alrededor de cada corte.
                float suavizado = max(_SuavizadoBandas, SUAVIZADO_MINIMO);
                float luz = smoothstep(_CorteLuz - suavizado, _CorteLuz + suavizado, ndl);
                float medio = smoothstep(_CorteSombra - suavizado, _CorteSombra + suavizado, ndl);
                fixed3 col = lerp(lerp(_ColorSombra.rgb, _ColorMedio.rgb, medio), _ColorLuz.rgb, luz);
                col *= lerp(1.0 - _Variacion, 1.0, t.r);
                // El filete sigue el mismo fundido que la banda media: con suavizado no parpadea en el corte de sombra.
                col = lerp(col, _ColorFilete.rgb, t.b * _Filetes * medio);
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
