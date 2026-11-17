// Cielo del abismo (material de Skybox): la cámara de la mesa mira hacia abajo, así que el "cielo" es el pozo.
// Degradado por dirección (bruma luminosa hacia el horizonte, fondo oscuro hacia abajo), dos capas de bancos de
// niebla en tonos planos proyectados sobre planos horizontales (se ven como un mar de nubes desde arriba, con su
// perspectiva) y rayos de luz de borde duro que abren en abanico desde una dirección.
Shader "Descenso/Entorno/CieloAbismo"
{
    Properties
    {
        [Header(Degradado)]
        _ColorHorizonte ("Bruma lejana (hacia el horizonte)", Color) = (0.27, 0.68, 0.66, 1)
        _ColorMedio ("Bruma media", Color) = (0.11, 0.38, 0.40, 1)
        _ColorFondo ("Fondo del pozo (hacia abajo)", Color) = (0.03, 0.15, 0.17, 1)
        _Curva ("Curva del degradado", Range(0.3, 4)) = 1.3

        [Header(Bancos de niebla)]
        _Ruido ("Ruido (R, G en mosaico)", 2D) = "gray" {}
        _ColorBancoClaro ("Banco: tono claro", Color) = (0.38, 0.80, 0.76, 1)
        _ColorBancoMedio ("Banco: tono medio", Color) = (0.19, 0.54, 0.55, 1)
        _ColorBancoSombra ("Banco: sombra", Color) = (0.07, 0.29, 0.31, 1)
        _Profundidad ("Profundidad de la capa lejana", Float) = 30
        _ProfundidadCerca ("Profundidad de la capa cercana", Float) = 17
        _EscalaBancos ("Tamano de los bancos", Float) = 42
        _CorteBancos ("Cantidad de niebla lejana", Range(0, 1)) = 0.50
        _CorteCerca ("Cantidad de niebla cercana", Range(0, 1)) = 0.58
        _Alcance ("Alcance de los bancos", Float) = 110
        _Deriva ("Deriva (x, z) por segundo", Vector) = (0.006, 0.002, 0, 0)

        [Header(Rayos de luz)]
        _ColorRayos ("Color de los rayos", Color) = (0.55, 0.95, 0.88, 1)
        _FuerzaRayos ("Fuerza de los rayos", Range(0, 1)) = 0.16
        _DirRayos ("De donde viene la luz", Vector) = (-0.45, 0.35, 0.82, 0)
        _NumeroRayos ("Numero de rayos", Range(1, 40)) = 11
        _CorteRayos ("Cuanto hueco entre rayos", Range(0, 1)) = 0.56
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

            fixed4 _ColorHorizonte, _ColorMedio, _ColorFondo, _ColorBancoClaro, _ColorBancoMedio, _ColorBancoSombra, _ColorRayos;
            sampler2D _Ruido;
            float _Curva, _Profundidad, _ProfundidadCerca, _EscalaBancos, _CorteBancos, _CorteCerca, _Alcance;
            float4 _Deriva, _DirRayos;
            float _FuerzaRayos, _NumeroRayos, _CorteRayos, _AperturaRayos;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            // Un banco de niebla en tres tonos planos: sombra en el borde de abajo, cuerpo y cresta clara.
            fixed3 Banco(fixed3 under, float2 p, float depth, float cut, float seed, float2 drift, out float cover)
            {
                float2 uv = p * (depth / _EscalaBancos) + drift + seed;
                float n = tex2D(_Ruido, uv).r * 0.62 + tex2D(_Ruido, uv * 2.7 + 0.31).g * 0.38;
                // La luz viene de arriba-izquierda: la cresta se decide con el ruido desplazado.
                float lit = tex2D(_Ruido, uv + float2(-0.012, 0.016)).r * 0.62 + tex2D(_Ruido, (uv + float2(-0.012, 0.016)) * 2.7 + 0.31).g * 0.38;
                float lejania = saturate(1.0 - length(p) * depth / _Alcance);
                cover = step(cut, n) * lejania;
                fixed3 col = _ColorBancoMedio.rgb;
                col = lerp(col, _ColorBancoSombra.rgb, step(n, cut + 0.035));
                col = lerp(col, _ColorBancoClaro.rgb, step(cut + 0.06, n) * step(n + 0.008, lit));
                return lerp(under, col, cover);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(-d.y);
                float g = pow(h, _Curva);
                fixed3 col = lerp(_ColorHorizonte.rgb, _ColorMedio.rgb, smoothstep(0.0, 0.55, g));
                col = lerp(col, _ColorFondo.rgb, smoothstep(0.45, 1.0, g));

                // Bancos: el rayo de vista corta un plano horizontal bajo la cámara.
                float2 p = d.xz / max(0.08, -d.y);
                float2 drift = _Time.y * _Deriva.xy;
                float cover;
                col = Banco(col, p, _Profundidad, _CorteBancos, 0.0, drift, cover);
                // La bruma lejana vela la capa de atrás.
                col = lerp(col, _ColorHorizonte.rgb, (1.0 - h) * (1.0 - h) * 0.55);
                col = Banco(col, p, _ProfundidadCerca, _CorteCerca, 0.43, drift * -1.6, cover);

                // Rayos: bandas de borde duro alrededor de la dirección de la luz.
                float3 L = normalize(_DirRayos.xyz);
                float3 R = normalize(cross(L, float3(0, 1, 0)));
                float3 U = cross(R, L);
                float angle = atan2(dot(d, U), dot(d, R));
                float band = tex2D(_Ruido, float2(angle * _NumeroRayos / 6.2832, 0.37)).r;
                float spread = saturate(1.0 - acos(clamp(dot(d, L), -1.0, 1.0)) / _AperturaRayos);
                col += _ColorRayos.rgb * (step(_CorteRayos, band) * spread * _FuerzaRayos);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
