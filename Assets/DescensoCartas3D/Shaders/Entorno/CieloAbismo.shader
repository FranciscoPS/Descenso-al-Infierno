// Cielo del abismo en tonos sólidos (material de Skybox, DAI-24): la cámara de la mesa mira hacia abajo, así que el
// "cielo" es el pozo. Sin texturas ni ruido: el degradado por dirección (bruma luminosa hacia el horizonte, fondo oscuro
// hacia abajo) se corta en tres zonas planas (_ColorHorizonte, _ColorMedio, _ColorFondo; _SuavizadoBandas > 0 funde
// los cortes) y encima abren en abanico, desde una dirección, rayos de luz de borde duro: el cielo se parte en
// _NumeroRayos sectores iguales alrededor de la luz y cada sector recibe, o no, el rayo según un hash de su número
// (_CorteRayos = cuántos se quedan sin rayo). Los bancos de niebla con ruido y su deriva ya no existen. Si el vector de
// los rayos es nulo se usa +Z, y si es casi vertical el eje de referencia pasa a Z (nada degenera en NaN).
//
// Destino: Built-in Render Pipeline, material de Skybox, una pasada, shader model 3.0. Sin texturas ni palabras clave.
Shader "Descenso/Entorno/CieloAbismo"
{
    Properties
    {
        [Header(Zonas de color)]
        _ColorHorizonte ("Bruma lejana (hacia el horizonte)", Color) = (0.27, 0.68, 0.66, 1)
        _ColorMedio ("Bruma media", Color) = (0.11, 0.38, 0.40, 1)
        _ColorFondo ("Fondo del pozo (hacia abajo)", Color) = (0.03, 0.15, 0.17, 1)
        _Curva ("Curva del degradado", Range(0.3, 4)) = 1.3
        _CorteMedio ("Donde empieza la bruma media (0 horizonte, 1 abajo)", Range(0, 1)) = 0.28
        _CorteFondo ("Donde empieza el fondo", Range(0, 1)) = 0.72
        _SuavizadoBandas ("Suavizado del corte entre zonas", Range(0, 0.5)) = 0

        [Header(Rayos de luz)]
        _ColorRayos ("Color de los rayos", Color) = (0.55, 0.95, 0.88, 1)
        _FuerzaRayos ("Fuerza de los rayos", Range(0, 1)) = 0.16
        _DirRayos ("De donde viene la luz", Vector) = (-0.45, 0.35, 0.82, 0)
        _NumeroRayos ("Numero de rayos", Range(1, 40)) = 11
        _CorteRayos ("Cuantos sectores se quedan sin rayo", Range(0, 1)) = 0.56
        _AperturaRayos ("Apertura (radianes)", Range(0.2, 3.2)) = 2.2
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _ColorHorizonte, _ColorMedio, _ColorFondo, _ColorRayos;
            float _Curva, _CorteMedio, _CorteFondo, _SuavizadoBandas;
            float4 _DirRayos;
            float _FuerzaRayos, _NumeroRayos, _CorteRayos, _AperturaRayos;

            static const float TAU = 6.2831853;
            // Suavizado minimo del corte: con 0 exacto smoothstep dividiria por cero; asi queda un corte seco.
            static const float SUAVIZADO_MINIMO = 0.0001;
            // Hash de seno del numero de sector para decidir cual lleva rayo.
            static const float2 HASH_RAYO = float2(12.9898, 78.233);
            static const float HASH_ESCALA = 43758.5453;
            // atan2(0, 0) no esta definido (NaN en glcore): se desplaza x un pelo, solo importa en el eje exacto.
            static const float EPSILON_ANGULO = 1e-6;
            // Direccion de los rayos: un vector (casi) nulo no se puede normalizar y se cae a esta direccion; y si es casi
            // vertical, cross(L, arriba) degenera y el eje de referencia pasa a ser Z.
            static const float EPSILON_DIRECCION = 1e-6;
            static const float3 DIRECCION_RAYOS_POR_DEFECTO = float3(0, 0, 1);
            static const float UMBRAL_VERTICAL = 0.999;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(-d.y);
                float g = pow(h, _Curva);
                float s = max(_SuavizadoBandas, SUAVIZADO_MINIMO);
                fixed3 col = lerp(_ColorHorizonte.rgb, _ColorMedio.rgb, smoothstep(_CorteMedio - s, _CorteMedio + s, g));
                col = lerp(col, _ColorFondo.rgb, smoothstep(_CorteFondo - s, _CorteFondo + s, g));

                // Rayos: sectores iguales alrededor de la dirección de la luz; cada uno lleva rayo o no según su hash.
                float3 L = dot(_DirRayos.xyz, _DirRayos.xyz) > EPSILON_DIRECCION ? normalize(_DirRayos.xyz) : DIRECCION_RAYOS_POR_DEFECTO;
                float3 referencia = abs(L.y) > UMBRAL_VERTICAL ? float3(0, 0, 1) : float3(0, 1, 0);
                float3 R = normalize(cross(L, referencia));
                float3 U = cross(R, L);
                float angle = atan2(dot(d, U), dot(d, R) + EPSILON_ANGULO);
                float sector = floor((angle / TAU + 0.5) * _NumeroRayos);
                float band = frac(sin(dot(float2(sector, 1.0), HASH_RAYO)) * HASH_ESCALA);
                float spread = saturate(1.0 - acos(clamp(dot(d, L), -1.0, 1.0)) / _AperturaRayos);
                col += _ColorRayos.rgb * (step(_CorteRayos, band) * spread * _FuerzaRayos);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
