// Línea pintada: una textura en mosaico a lo largo de un LineRenderer (cadenas, la línea de apuntado), con
// desplazamiento opcional y un recorte de avance para dibujarla o recogerla.
Shader "Descenso/VFX/LineaPintada"
{
    Properties
    {
        _MainTex ("Textura (mosaico en U)", 2D) = "white" {}
        _Color ("Tinte", Color) = (1, 1, 1, 1)
        _Velocidad ("Desplazamiento (repeticiones por segundo)", Float) = 0
        _Brillo ("Brillo", Range(0.5, 3)) = 1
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

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Velocidad, _Brillo;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.uv.x -= _Time.y * _Velocidad;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                c.rgb *= i.color.rgb * _Brillo;
                c.a *= i.color.a;
                return c;
            }
            ENDCG
        }
    }
}
