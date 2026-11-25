// Una grieta abierta en la losa de la isla por la furia del Juez (su segunda fase): un surco con borde de tinta, luz
// carmesí que sube desde abajo y un hilo de brasa en el centro, en bandas planas como el resto del estilo.
//
// La malla es una cinta tumbada sobre la losa (la genera VfxVolumenBuilder): UV.x recorre la grieta desde su origen
// (0, junto al Juez) hasta la punta (1, en el borde de la isla; las ramas siguen la cuenta desde donde nacen) y UV.y
// cruza la cinta de un borde al otro (-1..1). La cinta ya se estrecha hacia las puntas.
//
// _Avance abre la grieta corriendo desde su origen y _Apertura la ensancha desde el centro: los dos los anima
// EscaladaJuez con un MaterialPropertyBlock. El brillo late despacio a lo largo de la grieta.
//
// Va en la cola opaca (con recorte) y con RenderType propio para quedar fuera de la textura de profundidad y normales
// de la cámara: el contorno de tinta de la cámara (ContornoTinta) no le dibuja líneas encima.
//
// Pipeline: Built-in (forward), PC. Presupuesto: una pasada sin texturas ni variantes, unas pocas operaciones por
// píxel sobre cintas finas; el brillo HDR (> 1) entra en el resplandor de PostBelmont.
Shader "Descenso/VFX/Grieta"
{
    Properties
    {
        [Header(Colores en bandas)]
        _ColorTinta ("Tinta (borde)", Color) = (0.07, 0.01, 0.02, 1)
        [HDR] _ColorCarmesi ("Carmesí (luz de abajo)", Color) = (1.7, 0.09, 0.12, 1)
        [HDR] _ColorBrasa ("Brasa (centro)", Color) = (3.4, 1.35, 0.42, 1)
        _AnchoTinta ("Ancho de la tinta (fracción desde el borde)", Range(0, 1)) = 0.42
        _AnchoBrasa ("Ancho de la brasa (fracción desde el centro)", Range(0, 1)) = 0.26

        [Header(Apertura (la anima EscaladaJuez))]
        _Avance ("Avance (0 = cerrada, 1 = abierta hasta la punta)", Range(0, 1.2)) = 1
        _Apertura ("Apertura (ancho visible)", Range(0, 1)) = 1

        [Header(Latido del brillo)]
        _Latido ("Fuerza del latido", Range(0, 1)) = 0.3
        _Velocidad ("Velocidad del latido (radianes por segundo)", Float) = 1.4
        _Ondas ("Ondas del latido a lo largo de la grieta", Float) = 7
    }

    SubShader
    {
        Tags { "Queue" = "Geometry+20" "RenderType" = "VfxSolido" "IgnoreProjector" = "True" }

        Pass
        {
            ZWrite On
            Cull Off
            // Sobre la losa sin pelearse con ella.
            Offset -1, -2

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _ColorTinta, _ColorCarmesi, _ColorBrasa;
            float _AnchoTinta, _AnchoBrasa, _Avance, _Apertura, _Latido, _Velocidad, _Ondas;
            float _TiempoEvidencia;

            // Largo (en UV.x) del borde blando de la punta que avanza: la grieta se abre sin un corte recto.
            static const float CABEZA = 0.035;
            // Lo mínimo que se recorta: evita dividir por cero y que un ancho nulo deje píxeles sueltos.
            static const float EPSILON = 1e-3;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // La punta avanza con un borde corto: delante de ella la grieta aún no se abrió.
                float abierta = saturate((_Avance - i.uv.x) / CABEZA);
                float ancho = _Apertura * abierta;
                float d = abs(i.uv.y);
                clip(ancho - d - EPSILON);

                // Distancia al centro relativa al ancho abierto: 0 en el centro, 1 en el borde.
                float rel = d / max(ancho, EPSILON);
                float tiempo = _Time.y + _TiempoEvidencia;
                // El brillo late en ondas que corren de la punta hacia el origen.
                float latido = 1.0 + _Latido * sin(tiempo * _Velocidad - i.uv.x * _Ondas);

                // Tres bandas planas, sin degradado: brasa en el centro, carmesí, tinta en el borde.
                float esBrasa = step(rel, _AnchoBrasa);
                float esTinta = step(1.0 - _AnchoTinta, rel);
                fixed3 col = lerp(_ColorCarmesi.rgb, _ColorBrasa.rgb, esBrasa) * latido;
                col = lerp(col, _ColorTinta.rgb, esTinta);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
