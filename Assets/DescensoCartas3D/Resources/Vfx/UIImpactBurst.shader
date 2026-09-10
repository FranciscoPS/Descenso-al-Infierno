// Damage impact driven by _Progress (0..1): a hot core flash that shrinks, a
// shock ring that expands and thins, radial sparks that fly outwards and an
// ember glow that fades. Adapted from the manners.exe laser impact shader to a
// progress-driven uGUI effect that needs no texture.
Shader "Descenso/UI/ImpactBurst"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Glow Color", Color) = (1,0.35,0.15,1)
        _CoreColor ("Core Color", Color) = (1,0.92,0.75,1)
        _Progress ("Progress", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0
        _SparkCount ("Spark Count", Float) = 26
        _Strength ("Strength", Range(0, 3)) = 1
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
            float _Seed;
            float _SparkCount;
            float _Strength;
            float4 _ClipRect;

            float Hash(float n) { return frac(sin(n + _Seed) * 43758.5453); }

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
                float angle = atan2(p.y, p.x) / 6.2831853 + 0.5;
                float t = saturate(_Progress);
                float life = 1.0 - t;

                // Hot flash: large at t=0, collapses fast.
                float flashSize = lerp(0.42, 0.06, saturate(t * 2.2));
                float flash = exp(-(r * r) / (flashSize * flashSize)) * saturate(1.0 - t * 1.6);

                // Shock ring: leaves the centre and thins while fading.
                float ringRadius = 0.12 + t * 0.85;
                float ringWidth = lerp(0.12, 0.025, t);
                float ring = (1.0 - smoothstep(0.0, ringWidth, abs(r - ringRadius))) * pow(life, 1.4);
                float ringGlow = exp(-abs(r - ringRadius) / 0.16) * life * 0.55;

                // Sparks: angular cells with random lengths shooting outwards.
                float cell = floor(angle * _SparkCount);
                float sparkSeed = Hash(cell * 7.13);
                float sparkAngle = frac(angle * _SparkCount);
                float sparkThin = 1.0 - smoothstep(0.0, 0.22 + 0.2 * life, abs(sparkAngle - 0.5) * 2.0);
                float reach = 0.25 + sparkSeed * 0.75;
                float head = t * (0.55 + reach * 0.9);
                float tail = head - (0.22 + 0.25 * sparkSeed) * (0.35 + life);
                float sparkBody = smoothstep(tail, tail + 0.12, r) * (1.0 - smoothstep(head - 0.02, head + 0.02, r));
                float spark = sparkBody * sparkThin * step(0.18, sparkSeed) * pow(life, 0.8);

                // Ember glow that lingers around the centre.
                float ember = exp(-r / 0.32) * life * 0.7;

                float mask = 1.0 - smoothstep(0.86, 1.0, r);
                float3 color = _CoreColor.rgb * (flash * 1.4 + ring * 0.8 + spark * 0.9)
                    + i.color.rgb * (ringGlow + ember + spark * 0.7 + flash * 0.6);
                float alpha = saturate(flash * 0.9 + ring * 0.7 + ringGlow * 0.35 + spark * 0.8 + ember * 0.5);
                alpha *= mask * i.color.a * _Strength;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(color * alpha * _Strength, alpha * 0.35);
            }
            ENDCG
        }
    }
}
