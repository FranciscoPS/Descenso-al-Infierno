Shader "Descenso/DiceContact"
{
    Properties { _Color ("Shadow", Color) = (0,0,0,0.5) }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            fixed4 _Color;
            v2f vert(appdata_base v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float radius = length(i.uv * 2 - 1);
                float opacity = pow(saturate(1 - radius), 1.5);
                return fixed4(_Color.rgb, _Color.a * opacity);
            }
            ENDCG
        }
    }
}
