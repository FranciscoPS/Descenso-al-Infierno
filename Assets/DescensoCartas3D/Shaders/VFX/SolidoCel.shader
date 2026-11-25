// Piezas sólidas de los efectos (remake de VFX del 24-11-2026, Descenso al Infierno): rocas y cascotes del Golem,
// losas de la muralla, esquirlas de cristal, la espada del Juez.
//
// Opacas y en tres tonos planos con la luz del escenario (_AbLuzDir de AmbienteAbismo), como PiedraCel, más un canto
// de luz en la silueta, una emisión opcional (cristales que brillan) y su propio contorno de tinta (casco invertido:
// la malla se dibuja otra vez, un poco hinchada desde su centro y por detrás).
//
// Por qué no usan el contorno de la cámara (ContornoTinta): las piezas vuelan por delante de cartas y losas, y el
// contorno de la cámara dibuja las aristas de lo que hay DETRÁS encima de ellas. Por eso se dibujan en la cola
// Transparent-1 (justo después del contorno de la cámara, antes de humo y energía), escriben profundidad para tapar
// lo transparente que quede detrás y su RenderType no entra en la textura de normales de la cámara.
//
// Las piezas de un sistema de partículas en modo Mesh necesitan los flujos Position, Normal, Color, UV, Center
// (Center en TEXCOORD1): el casco se hincha desde el centro de cada pieza. En un MeshRenderer el centro es el origen
// del objeto (_CentroDeParticula = 0). Las piezas pequeñas reciben una línea más fina (proporcional a su tamaño).
// Destino: Built-in Render Pipeline, forward, opaco, shader model 3.0, sin variantes.
Shader "Descenso/VFX/SolidoCel"
{
    Properties
    {
        [Header(Luz en tres tonos)]
        _ColorLuz ("Luz", Color) = (0.62, 0.70, 0.64, 1)
        _ColorMedio ("Medio", Color) = (0.40, 0.48, 0.44, 1)
        _ColorSombra ("Sombra", Color) = (0.22, 0.28, 0.27, 1)
        _CorteLuz ("Corte de la luz", Range(-1, 1)) = 0.45
        _CorteSombra ("Corte de la sombra", Range(-1, 1)) = 0.0
        [HDR] _ColorBorde ("Canto de luz en la silueta", Color) = (0.85, 1, 0.95, 1)
        _FuerzaBorde ("Fuerza del canto", Range(0, 1)) = 0.35
        _CorteBorde ("Ancho del canto (mas alto = mas fino)", Range(0, 1)) = 0.72
        [HDR] _ColorEmision ("Emision", Color) = (0, 0, 0, 1)
        [Toggle] _UsarVertice ("El color de la particula multiplica", Float) = 1

        [Header(Tinta)]
        _GrosorTinta ("Grosor de la tinta (unidades de mundo, 0 = sin tinta)", Range(0, 0.05)) = 0.012
        _ColorTinta ("Color de la tinta", Color) = (0.04, 0.07, 0.08, 1)
        [Toggle] _CentroDeParticula ("Hinchar desde el centro de la particula (Center en TEXCOORD1)", Float) = 1
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    fixed4 _ColorLuz, _ColorMedio, _ColorSombra, _ColorBorde, _ColorEmision, _ColorTinta;
    float _CorteLuz, _CorteSombra, _FuerzaBorde, _CorteBorde, _UsarVertice;
    float _GrosorTinta, _CentroDeParticula;
    float4 _AbLuzDir;

    // Luz por defecto si AmbienteAbismo no está en la escena: la misma que usa PiedraCel.
    static const float3 LUZ_POR_DEFECTO = float3(-0.4, 0.8, -0.45);
    // La tinta nunca pasa de esta fracción de la distancia al centro: un guijarro no se convierte en una mancha negra.
    static const float TINTA_MAXIMA_RELATIVA = 0.22;
    // Potencia del Fresnel que da el canto de luz.
    static const float POTENCIA_CANTO = 3.0;

    struct appdata
    {
        float4 vertex : POSITION;
        float3 normal : NORMAL;
        fixed4 color : COLOR;
        float4 uv : TEXCOORD0;
        float4 centro : TEXCOORD1;   // xyz = centro de la pieza (solo partículas)
    };
    ENDCG

    SubShader
    {
        Tags { "Queue" = "Transparent-1" "RenderType" = "VfxSolido" "IgnoreProjector" = "True" }

        // Pieza: tres tonos, canto y emisión.
        Pass
        {
            Name "Pieza"
            Cull Back
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 normal : TEXCOORD0;
                float3 mundo : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.mundo = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 luzDir = dot(_AbLuzDir.xyz, _AbLuzDir.xyz) > 0.01 ? normalize(_AbLuzDir.xyz) : normalize(LUZ_POR_DEFECTO);
                float ndl = dot(n, luzDir);
                float w = fwidth(ndl) * 0.5 + 1e-4;
                float medio = smoothstep(_CorteSombra - w, _CorteSombra + w, ndl);
                float luz = smoothstep(_CorteLuz - w, _CorteLuz + w, ndl);
                fixed3 col = lerp(lerp(_ColorSombra.rgb, _ColorMedio.rgb, medio), _ColorLuz.rgb, luz);

                // Canto de luz en la silueta, como una banda plana.
                float3 vista = normalize(_WorldSpaceCameraPos - i.mundo);
                float canto = pow(1.0 - saturate(dot(n, vista)), POTENCIA_CANTO);
                float wc = fwidth(canto) * 0.5 + 1e-4;
                col = lerp(col, _ColorBorde.rgb, smoothstep(1.0 - _CorteBorde - wc, 1.0 - _CorteBorde + wc, canto) * _FuerzaBorde);

                col *= lerp(fixed3(1, 1, 1), i.color.rgb, _UsarVertice);
                col += _ColorEmision.rgb;
                return fixed4(col, 1);
            }
            ENDCG
        }

        // Tinta: la pieza hinchada desde su centro, dibujada por detrás.
        Pass
        {
            Name "Tinta"
            Cull Front
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vertTinta
            #pragma fragment fragTinta
            #pragma target 3.0

            struct v2fTinta { float4 pos : SV_POSITION; };

            v2fTinta vertTinta(appdata v)
            {
                v2fTinta o;
                float3 mundo = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 centroObjeto = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float3 centroPieza = mul(unity_ObjectToWorld, float4(v.centro.xyz, 1)).xyz;
                float3 centro = lerp(centroObjeto, centroPieza, _CentroDeParticula);
                float3 dir = mundo - centro;
                float dist = length(dir);
                dir = dist > 1e-5 ? dir / dist : UnityObjectToWorldNormal(v.normal);
                float grosor = min(_GrosorTinta, dist * TINTA_MAXIMA_RELATIVA);
                o.pos = UnityWorldToClipPos(mundo + dir * grosor);
                return o;
            }

            fixed4 fragTinta(v2fTinta i) : SV_Target
            {
                clip(_GrosorTinta - 1e-5);
                return fixed4(_ColorTinta.rgb, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
