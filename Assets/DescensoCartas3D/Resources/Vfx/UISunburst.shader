// Rayos planos, como un grabado: haces de borde duro en dos tonos alternados, los impares más cortos,
// que giran con _Angle. Sin caída suave: la estampa gótica de Belmont's Curse detrás de un anuncio o
// bajo la carta que actúa. Conserva las propiedades del sunburst anterior para no tocar los scripts.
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
                float count = max(2.0, _RaySegments);
                float slot = angle * count / 6.2831853;
                float k = floor(slot);
                float u = frac(slot);
                float odd = step(0.5, frac(k * 0.5));

                // Rayo: franja dura centrada en la celda; la nitidez antigua manda el ancho del haz.
                float duty = saturate(0.10 + 0.035 * _RaySharpness);
                float aaU = fwidth(u) * 1.5;
                float ray = smoothstep(0.5 - duty * 0.5 - aaU, 0.5 - duty * 0.5 + aaU, u)
                          * (1.0 - smoothstep(0.5 + duty * 0.5 - aaU, 0.5 + duty * 0.5 + aaU, u));
                // Los rayos impares son más cortos y más tenues: dos tonos, como un grabado.
                float reach = lerp(0.97, 0.70, odd);
                float tone = lerp(1.0, 0.55, odd);
                float aaR = fwidth(radius) * 1.5;
                float radialMask = 1.0 - smoothstep(reach - aaR, reach + aaR, radius);
                float hole = smoothstep(_HoleRadius, _HoleRadius + max(_HoleSoftness, 0.002), radius);

                // Disco central duro cuando no hay hueco; anillo fino en el borde del hueco cuando lo hay.
                float core = (1.0 - smoothstep(0.17 - aaR, 0.17 + aaR, radius)) * saturate(_CoreIntensity) * step(_HoleRadius, 0.001);
                float baseRing = (1.0 - smoothstep(0.012, 0.012 + aaR, abs(radius - _HoleRadius))) * step(0.001, _HoleRadius);

                float intensity = saturate(ray * tone * radialMask * hole + core + baseRing);
                float alpha = intensity * _RayColor.a * i.color.a * _Fade;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(_RayColor.rgb * i.color.rgb * alpha, alpha * 0.8);
            }
            ENDCG
        }
    }
}
