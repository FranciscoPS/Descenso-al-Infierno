// Contorno de tinta en espacio de pantalla: dibuja una línea donde la profundidad o la normal dan un salto, es
// decir, en la silueta y en las aristas de todo lo sólido. Lo usa el componente ContornoTinta de la cámara, antes
// de los transparentes (cartas y efectos no reciben línea encima). Donde la máscara _MascaraSinAristas (que el
// componente dibuja con las piezas marcadas "sin aristas de tinta") vale 1, solo cuenta el salto de profundidad:
// esas piezas llevan línea en su silueta y no entre sus caras.
Shader "Hidden/Descenso/ContornoTinta"
{
    Properties { _MainTex ("", 2D) = "white" {} }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _CameraDepthNormalsTexture;
            sampler2D _MascaraSinAristas;   // 1 donde una pieza pide línea solo en su silueta
            float4 _MainTex_TexelSize;
            fixed4 _ColorTinta;
            float _Grosor, _UmbralProf, _UmbralNormal, _Fuerza, _FuerzaLejos, _Lejos;

            void Muestra(float2 uv, out float depth, out float3 normal)
            {
                DecodeDepthNormal(tex2D(_CameraDepthNormalsTexture, uv), depth, normal);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 src = tex2D(_MainTex, i.uv);
                float2 uv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1.0 - uv.y;
                #endif
                float2 o = abs(_MainTex_TexelSize.xy) * _Grosor;
                float dc, d0, d1, d2, d3;
                float3 nc, n0, n1, n2, n3;
                Muestra(uv, dc, nc);
                Muestra(uv + o, d0, n0);
                Muestra(uv - o, d1, n1);
                Muestra(uv + float2(-o.x, o.y), d2, n2);
                Muestra(uv + float2(o.x, -o.y), d3, n3);

                // Las superficies rasantes cambian de profundidad de píxel a píxel sin ser un borde: el umbral sube.
                float grazing = lerp(5.0, 1.0, saturate(abs(nc.z)));
                float depthEdge = (abs(d0 - d1) + abs(d2 - d3)) / max(min(dc, min(min(d0, d1), min(d2, d3))), 1e-5);
                float ed = smoothstep(_UmbralProf * grazing, _UmbralProf * grazing * 1.5, depthEdge);
                float normalEdge = (1.0 - dot(n0, n1)) + (1.0 - dot(n2, n3));
                float en = smoothstep(_UmbralNormal, _UmbralNormal * 1.5, normalEdge);
                // Las piezas sin aristas de tinta no reciben línea por cambio de normal; su silueta sigue saliendo
                // por el salto de profundidad.
                en *= 1.0 - tex2D(_MascaraSinAristas, uv).r;
                // El fondo (sin geometría) no tiene normales fiables: allí sólo cuenta la profundidad.
                float sky = step(0.9999, min(min(d0, d1), min(d2, d3)));
                float edge = saturate(max(ed, en * (1.0 - step(0.9999, max(max(d0, d1), max(d2, d3)))))) * (1.0 - sky);

                float dist = dc * _ProjectionParams.z;
                float strength = lerp(_Fuerza, _FuerzaLejos, saturate(dist / max(1.0, _Lejos)));
                return fixed4(lerp(src.rgb, _ColorTinta.rgb, edge * strength * _ColorTinta.a), src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
