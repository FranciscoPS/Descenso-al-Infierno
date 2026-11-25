// Energía con volumen (remake de VFX del 24-11-2026, Descenso al Infierno): orbes, columnas de luz, cúpulas de escudo,
// lanzas, espirales de curación y el filo de la espada del Juez.
//
// Va sobre mallas: una pieza de un sistema de partículas en modo Mesh o un MeshRenderer. Se SUMA a la escena (luz):
//  · la cara que mira a la cámara lleva el núcleo y el borde se enciende (Fresnel), así una esfera se lee como esfera
//    y no como un disco;
//  · un ruido fluye por la malla siguiendo su UV (V = a lo alto de una columna o de una espiral), para que la energía
//    se vea correr;
//  · el brillo se corta en escalones, como el resto del dibujo cel (0 = degradado suave);
//  · por encima de 1 los colores entran en el resplandor de PostBelmont.
// El alfa del color (de la partícula o del vértice) es VIDA: al bajar, la energía se rompe en jirones con borde
// nítido, no se funde.
//
// Flujos de vértice de las partículas (los pone VfxVolumenBuilder): Position, Normal, Color, UV, AgePercent,
// StableRandom.x. Un MeshRenderer usa la normal, el UV y el color de su malla (blanco = vida entera).
// Destino: Built-in Render Pipeline, forward, aditivo, shader model 3.0, sin variantes. Caras configurables (las
// columnas y cúpulas abiertas se ven por dentro con Cull Off).
Shader "Descenso/VFX/Energia"
{
    Properties
    {
        [Header(Color)]
        [HDR] _ColorNucleo ("Nucleo (lo mas brillante)", Color) = (1, 1, 1, 1)
        [HDR] _ColorCuerpo ("Cuerpo", Color) = (0.7, 0.35, 1, 1)
        [HDR] _ColorBorde ("Borde (Fresnel)", Color) = (1, 0.6, 1, 1)
        _Intensidad ("Intensidad", Range(0, 8)) = 1.5
        _Fresnel ("Potencia del Fresnel (mas alto = borde mas fino)", Range(0.5, 8)) = 2.5
        _Nucleo ("Peso de la cara frontal", Range(0, 2)) = 0.5
        _Escalones ("Escalones del brillo (0 = suave)", Range(0, 8)) = 4

        [Header(Flujo)]
        _EscalaRuido ("Escala del ruido en U y V (o en el espacio, x)", Vector) = (3, 2, 0, 0)
        _Flujo ("Flujo del ruido (U, V por segundo; en el espacio, hacia arriba = y)", Vector) = (0, 1.2, 0, 0)
        _FuerzaRuido ("Fuerza del ruido", Range(0, 1)) = 0.6
        [Toggle] _RuidoEnEspacio ("Ruido en el espacio, no en el UV (esferas: sin costura)", Float) = 0

        [Header(Bordes de la malla)]
        _FundidoBase ("Fundido hacia V = 0", Range(0, 1)) = 0
        _FundidoPunta ("Fundido hacia V = 1", Range(0, 1)) = 0

        [Header(Vida)]
        _FiloErosion ("Filo de la erosion", Range(1, 16)) = 6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Caras que se dibujan", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Prueba de profundidad", Float) = 4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Sphere" }
        Blend One One
        Cull [_Cull]
        ZWrite Off
        ZTest [_ZTest]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _ColorNucleo, _ColorCuerpo, _ColorBorde;
            float _Intensidad, _Fresnel, _Nucleo, _Escalones;
            float4 _EscalaRuido, _Flujo;
            float _FuerzaRuido, _RuidoEnEspacio, _FundidoBase, _FundidoPunta, _FiloErosion;
            float _TiempoEvidencia;

            // Margen mínimo de los fundidos de borde (evita dividir por cero cuando valen 0).
            static const float MARGEN_MINIMO = 1e-4;
            // Desfase del ruido por partícula, para que dos piezas iguales no fluyan a la vez.
            static const float SEMILLA_RUIDO = 17.13;
            // La erosión empieza con un poco de ruido a favor (el cuerpo aguanta) y termina por debajo de cero.
            static const float VENTAJA_EROSION = 0.25;
            static const float ALCANCE_EROSION = 1.3;
            // A partir de qué brillo el color pasa al núcleo (blanco caliente).
            static const float INICIO_NUCLEO = 1.0;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;      // xy = uv, z = edad (0..1), w = azar estable
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 mundo : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.mundo = mul(unity_ObjectToWorld, v.vertex).xyz;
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

            float fbm(float2 p)
            {
                return (vnoise(p) * 0.5714 + vnoise(p * 2.03 + 11.7) * 0.2857 + vnoise(p * 4.11 + 23.1) * 0.1429);
            }

            float hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(hash31(i), hash31(i + float3(1, 0, 0)), f.x), lerp(hash31(i + float3(0, 1, 0)), hash31(i + float3(1, 1, 0)), f.x), f.y);
                float b = lerp(lerp(hash31(i + float3(0, 0, 1)), hash31(i + float3(1, 0, 1)), f.x), lerp(hash31(i + float3(0, 1, 1)), hash31(i + float3(1, 1, 1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            // Dos octavas en el espacio: suficiente para que una esfera hierva sin costura.
            float fbm3(float3 p)
            {
                return vnoise3(p) * 0.6667 + vnoise3(p * 2.07 + 17.3) * 0.3333;
            }

            fixed4 frag(v2f i, fixed cara : VFACE) : SV_Target
            {
                float t = _Time.y + _TiempoEvidencia;
                float3 nrm = normalize(i.normal) * (cara > 0 ? 1.0 : -1.0);
                float3 vista = normalize(_WorldSpaceCameraPos - i.mundo);
                float ndv = saturate(abs(dot(nrm, vista)));
                float fresnel = pow(1.0 - ndv, _Fresnel);

                float2 uvn = i.uv.xy * _EscalaRuido.xy + _Flujo.xy * t + i.uv.w * SEMILLA_RUIDO;
                float3 espacio = i.mundo * _EscalaRuido.x - float3(0.0, _Flujo.y * t, 0.0) + i.uv.w * SEMILLA_RUIDO;
                float n = lerp(fbm(uvn), fbm3(espacio), _RuidoEnEspacio);
                float energia = (_Nucleo * ndv * ndv + fresnel) * lerp(1.0, n * 2.0, _FuerzaRuido);

                // Fundidos en los extremos de la malla (base y punta de una columna), sólo si están activos: las mallas de
                // caras planas (emblema, lanza, espada) tienen el UV a 0 y no deben apagarse.
                energia *= lerp(1.0, smoothstep(0.0, _FundidoBase + MARGEN_MINIMO, i.uv.y), step(MARGEN_MINIMO, _FundidoBase));
                energia *= lerp(1.0, 1.0 - smoothstep(1.0 - _FundidoPunta - MARGEN_MINIMO, 1.0, i.uv.y), step(MARGEN_MINIMO, _FundidoPunta));

                // Vida: la energía se rompe en jirones siguiendo el mismo ruido.
                float life = i.color.a;
                float corte = saturate((n + VENTAJA_EROSION - (1.0 - life) * ALCANCE_EROSION) * _FiloErosion);
                energia *= corte;

                // Escalones de brillo (dibujo cel); con 0 queda el degradado.
                float escalones = max(_Escalones, 1.0);
                float conEscalones = floor(energia * escalones + 0.5) / escalones;
                energia = lerp(energia, conEscalones, step(0.5, _Escalones));

                fixed3 col = lerp(_ColorCuerpo.rgb, _ColorBorde.rgb, saturate(fresnel * 1.5));
                col = lerp(col, _ColorNucleo.rgb, saturate(energia - INICIO_NUCLEO));
                col *= energia * _Intensidad * i.color.rgb;
                return fixed4(col, 0);
            }
            ENDCG
        }
    }
}
