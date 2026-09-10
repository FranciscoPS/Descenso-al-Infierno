Shader "Descenso/DiceSurface"
{
    Properties
    {
        _Color ("Color", Color) = (0.5,0.2,0.7,1)
        _Glow ("Result glow", Range(0,1)) = 0
        _Gloss ("Gloss", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 vertex : SV_POSITION; float3 normal : TEXCOORD0; float3 world : TEXCOORD1; };
            fixed4 _Color;
            float _Glow;
            float _Gloss;
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float light = 0.32 + 0.58 * saturate(dot(n, normalize(float3(-0.6, 1, -0.4))))
                    + 0.22 * saturate(dot(n, normalize(float3(0.8, 0.4, 0.6))));
                float3 color = _Color.rgb * light;
                float3 view = normalize(_WorldSpaceCameraPos.xyz - i.world);
                float3 halfway = normalize(view + normalize(float3(-0.6, 1, -0.4)));
                color += pow(saturate(dot(n, halfway)), 40) * _Gloss;
                color += pow(1 - saturate(dot(n, view)), 3) * _Gloss * 0.22;
                color += _Glow * (_Color.rgb * 0.65 + 0.23);
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
