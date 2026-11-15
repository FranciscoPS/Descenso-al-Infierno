// Golpe dibujado a mano (Belmont's Curse): estrella blanca de puntas irregulares que se encoge, un anillo
// fino y duro que se abre, y astillas en forma de cometa que salen disparadas alternando el color del
// golpe con tinta negra. Sin degradados: todo son formas planas con antialias de un píxel. Lo mueve
// _Progress (0..1), como antes; _SparkCount es el número de astillas y _Seed gira el dibujo.
Shader "Descenso/UI/ImpactBurst"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Glow Color", Color) = (1,0.55,0.15,1)
        _CoreColor ("Core Color", Color) = (1,0.96,0.85,1)
        _Progress ("Progress", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0
        _SparkCount ("Spark Count", Float) = 14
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
                float angle = atan2(p.y, p.x);
                float t = saturate(_Progress);
                float life = 1.0 - t;
                float aa = fwidth(r) * 1.5 + 0.004;
                float ease = 1.0 - pow(life, 2.2);

                // 1. Estrella blanca de ocho puntas desiguales: solo en el primer cuarto, encogiéndose.
                float flashLife = saturate(1.0 - t / 0.25);
                float spikes = pow(abs(cos(angle * 4.0 + _Seed)), 10.0);
                float spikes2 = pow(abs(cos(angle * 4.0 + 0.785 + _Seed)), 14.0) * 0.55;
                float starRadius = (0.14 + 0.46 * max(spikes, spikes2)) * (0.5 + 0.5 * flashLife) * step(0.001, flashLife);
                float star = 1.0 - smoothstep(starRadius - aa, starRadius + aa, r);

                // 2. Anillo fino del color del golpe que se abre, y un segundo anillo blanco más tarde.
                float ringRadius = 0.10 + 0.82 * ease;
                float ringWidth = 0.014 + 0.05 * life;
                float ring = (1.0 - smoothstep(ringWidth, ringWidth + aa, abs(r - ringRadius))) * pow(life, 0.7);
                float t2 = saturate((t - 0.12) / 0.88);
                float ease2 = 1.0 - pow(1.0 - t2, 2.2);
                float ring2 = (1.0 - smoothstep(0.008, 0.008 + aa, abs(r - (0.06 + 0.64 * ease2)))) * step(0.12, t) * pow(1.0 - t2, 0.8);

                // 3. Astillas: cometas planos repartidos en celdas angulares, alternando color y tinta.
                float count = max(4.0, _SparkCount);
                float slot = (angle / 6.2831853 + 0.5) * count;
                float cell = floor(slot);
                float local = frac(slot) - 0.5;
                float h1 = Hash(cell * 7.13);
                float h2 = Hash(cell * 3.71 + 11.0);
                float active = step(0.12, h1);
                float head = 0.12 + (0.5 + 0.6 * h2) * ease * 0.95;
                float len = (0.16 + 0.16 * h1) * (0.35 + 0.65 * life);
                float tail = head - len;
                float along = saturate((r - tail) / max(len, 0.001));
                float halfWidth = (0.05 + 0.035 * h2) * life * (1.0 - abs(along * 2.0 - 1.0));
                float angularHalf = halfWidth / max(r, 0.05) * count / 6.2831853;
                float shard = step(tail, r) * step(r, head) * (1.0 - smoothstep(angularHalf - 0.03, angularHalf + 0.03, abs(local))) * active;
                float ink = step(0.5, frac(cell * 0.5 + 0.25));

                // 4. Composición plana (premultiplicada): tinta, color, anillos, estrella encima.
                float3 inkColor = float3(0.05, 0.02, 0.04);
                float3 color = 0.0;
                float alpha = 0.0;
                float m = shard * ink;            color = lerp(color, inkColor, m);       alpha = max(alpha, m);
                m = shard * (1.0 - ink);          color = lerp(color, i.color.rgb, m);    alpha = max(alpha, m);
                m = saturate(ring);               color = lerp(color, i.color.rgb, m);    alpha = max(alpha, m);
                m = saturate(ring2);              color = lerp(color, _CoreColor.rgb, m); alpha = max(alpha, m);
                m = star;                         color = lerp(color, _CoreColor.rgb, m); alpha = max(alpha, m);

                float mask = 1.0 - smoothstep(0.96, 1.0, r);
                alpha *= mask * i.color.a * saturate(_Strength);
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(color * alpha, alpha);
            }
            ENDCG
        }
    }
}
