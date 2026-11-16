// Ondas planas: hasta tres anillos de borde duro que se abren uno tras otro. El primero lleva un hilo
// claro por dentro y un relleno tenue; los siguientes van a trazos, como un círculo dibujado deprisa.
// Mismas propiedades que la onda anterior.
Shader "Descenso/UI/Shockwave"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Glow Color", Color) = (0.3,1,0.6,1)
        _CoreColor ("Core Color", Color) = (0.9,1,0.95,1)
        _Progress ("Progress", Range(0, 1)) = 0
        _Fade ("Fade", Range(0, 1)) = 1
        _WaveCount ("Wave Count", Float) = 3
        _WaveDelay ("Wave Delay", Float) = 0.18
        _RingWidth ("Ring Width", Float) = 0.012
        _GlowWidth ("Glow Width", Float) = 0.14
        _FillStrength ("Fill", Float) = 0.1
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
            fixed4 _CoreColor;
            float _Progress;
            float _Fade;
            float _WaveCount;
            float _WaveDelay;
            float _RingWidth;
            float _GlowWidth;
            float _FillStrength;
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
                float2 p = (i.texcoord - 0.5) * 2.0;
                float r = length(p);
                float angle = atan2(p.y, p.x);
                float aa = fwidth(r) * 1.5 + 0.003;
                float ring = 0.0;
                float thread = 0.0;
                for (int w = 0; w < 3; w++)
                {
                    float index = (float)w;
                    float active = step(index + 0.5, _WaveCount);
                    float progress = saturate(_Progress - index * _WaveDelay);
                    float started = step(0.001, progress);
                    float ease = 1.0 - pow(1.0 - progress, 2.0);
                    float radius = ease * 0.92;
                    float width = _RingWidth * (1.4 - 0.9 * progress) + 0.006;
                    float band = 1.0 - smoothstep(width, width + aa, abs(r - radius));
                    float dash = lerp(1.0, step(0.5, frac(angle / 6.2831853 * 14.0 + progress * 2.0 + index * 0.37)), step(0.5, index));
                    float weight = active * started * (1.0 - progress * 0.75) * (1.0 - index * 0.2);
                    ring += band * dash * weight;
                    float inner = 1.0 - smoothstep(0.006, 0.006 + aa, abs(r - (radius - width - 0.035)));
                    thread += inner * weight * step(index, 0.5);
                }
                float lead = saturate(_Progress);
                float leadEase = 1.0 - pow(1.0 - lead, 2.0);
                float inside = 1.0 - smoothstep(leadEase * 0.92 - aa, leadEase * 0.92 + aa, r);
                float fill = inside * _FillStrength * (1.0 - lead) * 0.6;
                float flash = (1.0 - smoothstep(0.18, 0.18 + aa, r)) * saturate(1.0 - _Progress * 3.5);
                float mask = (1.0 - smoothstep(0.96, 1.0, r)) * _Fade * i.color.a;

                float3 color = 0.0;
                float alpha = 0.0;
                float m = saturate(fill);   color = lerp(color, i.color.rgb, m);    alpha = max(alpha, m);
                m = saturate(ring);         color = lerp(color, i.color.rgb, m);    alpha = max(alpha, m);
                m = saturate(thread);       color = lerp(color, _CoreColor.rgb, m); alpha = max(alpha, m);
                m = flash;                  color = lerp(color, _CoreColor.rgb, m); alpha = max(alpha, m);
                alpha *= mask;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(color * alpha, alpha * 0.85);
            }
            ENDCG
        }
    }
}
