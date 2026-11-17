// Resplandor aditivo: el único degradado que el estilo permite, siempre debajo de las formas planas.
// Sirve para partículas (el color de la partícula tiñe y su alfa apaga) y para halos fijos (casillas, braseros).
Shader "Descenso/VFX/Resplandor"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.8, 0.4, 1)
        _Intensidad ("Intensidad", Range(0, 4)) = 1
        _Caida ("Caida (mas alto = mas concentrado)", Range(0.5, 6)) = 2
        _Escalones ("Escalones (0 = degradado suave)", Range(0, 6)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Prueba de profundidad", Float) = 8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
        Cull Off
        ZWrite Off
        ZTest [_ZTest]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Intensidad, _Caida, _Escalones;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float r = length(i.uv * 2.0 - 1.0);
                float g = pow(saturate(1.0 - r), _Caida);
                if (_Escalones > 0.5) g = ceil(g * _Escalones) / _Escalones;
                fixed3 col = _Color.rgb * i.color.rgb * (g * _Intensidad * _Color.a * i.color.a);
                return fixed4(col, 0);
            }
            ENDCG
        }
    }
}
