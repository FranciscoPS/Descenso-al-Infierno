// Soft additive uGUI shader for procedural glow quads (dots, rings, sparks).
// Colour is premultiplied so bright cores add over the board while a small
// occlusion term keeps the sprites legible over light surfaces.
Shader "Descenso/UI/Additive"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Occlusion ("Occlusion", Range(0, 1)) = 0.28
        _Boost ("Boost", Range(0.5, 4)) = 1.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; float4 worldPosition : TEXCOORD1; };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Occlusion;
            float _Boost;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.texcoord);
                float coverage = tex.a * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                coverage *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                float3 rgb = i.color.rgb * tex.rgb * coverage * _Boost;
                return fixed4(rgb, coverage * _Occlusion);
            }
            ENDCG
        }
    }
}
