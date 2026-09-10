// Rotating sunburst aura for the active hero, ability casts and announcements.
// Ported from the manners.exe "UI/SunburstAura" idiom: angular ray mask times a
// radial falloff plus a soft core, all driven by material properties.
Shader "Descenso/UI/Sunburst"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RayColor ("Ray Color", Color) = (1,0.8,0.4,1)
        _RaySegments ("Ray Segments", Float) = 14
        _RaySharpness ("Ray Sharpness", Float) = 3
        _CoreIntensity ("Core Intensity", Float) = 0.9
        _HoleRadius ("Hole Radius", Float) = 0
        _HoleSoftness ("Hole Softness", Float) = 0.05
        _Angle ("Angle (radians)", Float) = 0
        _Fade ("Fade", Range(0, 1)) = 1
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

            fixed4 _Color;
            fixed4 _RayColor;
            float _RaySegments;
            float _RaySharpness;
            float _CoreIntensity;
            float _HoleRadius;
            float _HoleSoftness;
            float _Angle;
            float _Fade;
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
                float2 uv = (i.texcoord - 0.5) * 2.0;
                float radius = length(uv);
                float angle = atan2(uv.y, uv.x) + _Angle;
                float rays = pow(abs(sin(angle * _RaySegments * 0.5)), _RaySharpness);
                float secondary = pow(abs(sin(angle * _RaySegments * 0.5 + 1.7 - _Angle * 1.6)), _RaySharpness * 2.0) * 0.5;
                float outerFalloff = saturate(1.0 - radius);
                outerFalloff *= outerFalloff;
                float core = saturate(1.0 - radius * 2.4);
                core *= core;
                float intensity = saturate((rays + secondary) * outerFalloff + core * _CoreIntensity);
                intensity *= smoothstep(_HoleRadius, _HoleRadius + max(_HoleSoftness, 0.001), radius);
                float alpha = intensity * _RayColor.a * i.color.a * _Fade;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(_RayColor.rgb * i.color.rgb * alpha, alpha * 0.2);
            }
            ENDCG
        }
    }
}
