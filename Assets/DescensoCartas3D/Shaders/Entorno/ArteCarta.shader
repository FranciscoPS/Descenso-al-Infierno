// Arte de la carta del Juez (DAI-9), para el SpriteRenderer del hijo Arte de Carta_Jefe. Sprite sin luz con la convención de
// tinte de Pintado.shader: _Color es un tinte x2 (gris medio, 0.5, = neutro) y el color final es
// textura x color de vértice (SpriteRenderer.color) x _Color x 2. Así los destellos de golpe que el juego escribe en _Color
// (CombatantVisualFx, con un MaterialPropertyBlock) aclaran el arte además de teñirlo; con Sprites/Default, que solo
// multiplica la textura por _Color, un destello hacia el blanco no aclara nada. Ese nombre y esa convención no cambian.
// El x2 afecta solo al color: el alfa sale de la textura y el color de vértice, y no se duplica.
//
// Destino: Built-in Render Pipeline, espacio de color Gamma (el x2 con 0.5 como neutro supone Gamma; en Linear habría que
// declarar _Color con [Gamma]). Una pasada transparente premultiplicada como Sprites/Default (Blend One OneMinusSrcAlpha,
// Cull Off, ZWrite Off). Presupuesto: una muestra de textura y tres multiplicaciones por píxel; sin ramas, sin palabras
// clave (una sola variante) y sin instancing. El color va en half: el tinte x2 puede pasar de 1.
Shader "Descenso/Entorno/ArteCarta"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (lo asigna el SpriteRenderer)", 2D) = "white" {}
        _Color ("Tinte x2 (gris medio = neutro)", Color) = (0.5, 0.5, 0.5, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            // _Color vale 0.5 en neutro; multiplicado por este factor devuelve 1 (la misma convención que Pintado.shader).
            static const half EscalaTinte = 2.0;

            sampler2D _MainTex;
            half4 _Color;

            struct appdata { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 c = tex2D(_MainTex, i.uv) * i.color;
                c.rgb *= _Color.rgb * EscalaTinte;
                c.rgb *= c.a; // premultiplicado, como Sprites/Default
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
