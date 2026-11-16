// VFX cel-shaded de Belmont's Curse para los sellos de uGUI: cada forma se dibuja en tres tonos planos
// (borde oscuro saturado, cuerpo saturado, núcleo casi blanco) a partir de un campo de distancia guardado
// en el alfa de la textura. El alfa del vértice NO desvanece: erosiona. Al bajar la vida se suben los
// cortes y la forma se come desde fuera (primero el borde, luego el cuerpo, al final el núcleo), que es
// como mueren el fuego, el humo y la sangre en el juego de referencia: nunca con un fundido suave.
Shader "Descenso/UI/VfxCel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Campo (alfa)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _EdgeCut ("Corte del borde", Range(0, 1)) = 0.10
        _BodyCut ("Corte del cuerpo", Range(0, 1)) = 0.36
        _CoreCut ("Corte del núcleo", Range(0, 1)) = 0.64
        _CoreMix ("Núcleo hacia blanco", Range(0, 1)) = 0.82
        _EdgeDarken ("Oscuridad del borde", Range(0, 1)) = 0.72
        _ErodeRange ("Alcance de la erosión", Range(0, 1)) = 0.9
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
            float _EdgeCut, _BodyCut, _CoreCut, _CoreMix, _EdgeDarken, _ErodeRange;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color;
                return o;
            }

            // Escalón con antialias de un píxel: el borde queda duro pero no dentado.
            float band(float field, float cut, float aa)
            {
                return smoothstep(cut - aa, cut + aa, field);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float field = tex2D(_MainTex, i.texcoord).a;
                float aa = max(fwidth(field), 0.002) * 0.9;
                // Vida 1 = forma entera; vida 0 = erosionada por completo.
                float erode = (1.0 - saturate(i.color.a)) * _ErodeRange;
                float edge = band(field, _EdgeCut + erode, aa);
                float body = band(field, _BodyCut + erode, aa);
                float core = band(field, _CoreCut + erode, aa);

                float3 bodyColor = i.color.rgb * _Color.rgb;
                float3 coreColor = lerp(bodyColor, float3(1, 1, 1), _CoreMix);
                // Borde: el mismo matiz más oscuro y más saturado (cuadrado), nunca negro.
                float3 edgeColor = saturate(bodyColor * bodyColor * 1.15) * _EdgeDarken;

                float3 color = edgeColor;
                color = lerp(color, bodyColor, body);
                color = lerp(color, coreColor, core);
                float alpha = edge * _Color.a;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                return fixed4(color * alpha, alpha);
            }
            ENDCG
        }
    }
}
