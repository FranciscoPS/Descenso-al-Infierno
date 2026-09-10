// Wave train for heals, shields, phase changes and ability casts. Up to three
// concentric rings leave the centre with a small delay between them, each one
// trailed by a decaying ripple. Adapted from the manners.exe EMP pulse.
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
        _RingWidth ("Ring Width", Float) = 0.03
        _GlowWidth ("Glow Width", Float) = 0.14
        _FillStrength ("Fill", Float) = 0.35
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
                float lead = saturate(_Progress);
                float core = 0.0;
                float glow = 0.0;
                float ripple = 0.0;
                for (int w = 0; w < 3; w++)
                {
                    float index = (float)w;
                    float active = step(index + 0.5, _WaveCount);
                    float progress = saturate(_Progress - index * _WaveDelay);
                    float started = step(0.001, progress);
                    float weight = active * started * (1.0 - index * 0.25) * (1.0 - progress * 0.6);
                    float dist = r - progress * 0.92;
                    core += weight * (1.0 - smoothstep(0.0, _RingWidth, abs(dist)));
                    glow += weight * exp(-abs(dist) / _GlowWidth);
                    float trail = step(dist, 0.0) * exp(dist / 0.12);
                    ripple += weight * (0.5 + 0.5 * cos(dist * 26.0)) * trail;
                }
                float inside = smoothstep(0.0, _RingWidth * 2.0, lead * 0.92 - r);
                float fill = inside * _FillStrength * (0.25 + 0.75 * saturate(r / max(lead, 0.001))) * (1.0 - lead * 0.7);
                float flash = exp(-(r * r) / 0.05) * saturate(1.0 - _Progress * 3.0);
                float mask = (1.0 - smoothstep(0.9, 1.0, r)) * _Fade * i.color.a;
                float3 color = i.color.rgb * (glow * 0.9 + fill + ripple * 0.35) + _CoreColor.rgb * (core + flash * 1.2 + ripple * 0.2);
                float alpha = saturate(inside * 0.25 + core * 0.6 + glow * 0.3 + ripple * 0.15 + flash * 0.6);
                alpha *= mask;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(color * alpha, alpha * 0.3);
            }
            ENDCG
        }
    }
}
