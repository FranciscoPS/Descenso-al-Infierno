// Cadena en tonos sólidos (DAI-24): una línea (LineRenderer) de un solo color plano con una franja de sombra por el
// lado de abajo, sin eslabones ni textura. Sustituye a LineaPintada en M_Cadena; LineaPintada (con su textura en
// mosaico) sigue siendo el shader de la línea de apuntado y otros efectos, que no cambian.
// La coordenada v del LineRenderer cruza el ancho de la línea (0 en un borde, 1 en el otro): _CorteSombra dice cuánto
// del ancho es sombra. El color de vértice del LineRenderer y _Color multiplican.
//
// Destino: Built-in Render Pipeline, una pasada con mezcla alfa en la cola de los efectos (la misma que LineaPintada,
// así la cadena se ordena igual que antes), sin texturas ni palabras clave.
Shader "Descenso/Entorno/CadenaSolida"
{
    Properties
    {
        [Header(Tonos)]
        _Color ("Tono de la cadena", Color) = (0.36, 0.55, 0.54, 1)
        _ColorSombra ("Franja de sombra", Color) = (0.12, 0.27, 0.29, 1)
        _CorteSombra ("Parte del ancho que es sombra", Range(0, 1)) = 0.4
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Prueba de profundidad", Float) = 4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+6" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest [_ZTest]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color, _ColorSombra;
            float _CorteSombra;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float ancho : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.ancho = v.uv.y;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed3 col = lerp(_Color.rgb, _ColorSombra.rgb, step(i.ancho, _CorteSombra));
                return fixed4(col * i.color.rgb, _Color.a * i.color.a);
            }
            ENDCG
        }
    }
}
