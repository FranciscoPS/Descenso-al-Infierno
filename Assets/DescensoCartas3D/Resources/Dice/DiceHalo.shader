Shader "Descenso/DiceHalo"
{
    Properties { _Color ("Glow", Color) = (1,0.5,0.2,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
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
                float glow = pow(saturate(1 - radius), 2);
                float ring = saturate(1 - abs(radius - 0.62) * 18) * 0.25;
                return fixed4(_Color.rgb * (glow + ring), 0);
            }
            ENDCG
        }
    }
}
