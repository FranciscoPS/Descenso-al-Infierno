// Sombreado plano "a mano" para el tablero (estilo Castlevania: Belmont's Curse): dos bandas de luz con
// un corte duro, sombra teñida (no gris), canto de luz recortado y contorno de tinta por casco invertido.
// Mantiene las propiedades _Color y _EmissionColor que el tablero ya escribe por MaterialPropertyBlock
// (casillas, indicador de turno, destellos de las cartas), así ningún script cambia.
Shader "Descenso/Cel"
{
    Properties
    {
        _MainTex ("Textura", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _ShadowColor ("Sombra (multiplica)", Color) = (0.40, 0.16, 0.30, 1)
        _ShadowThreshold ("Corte de sombra", Range(0, 1)) = 0.46
        _ShadowSoftness ("Suavidad del corte", Range(0.001, 0.3)) = 0.025
        _HighlightLift ("Banda clara: realce", Range(0, 0.6)) = 0.14
        _RimColor ("Canto de luz", Color) = (1.0, 0.56, 0.42, 1)
        _RimPower ("Canto: concentración", Range(0.5, 8)) = 2.6
        _RimCut ("Canto: corte", Range(0.05, 0.95)) = 0.5
        _RimStrength ("Canto: fuerza", Range(0, 2)) = 0.55
        _EmissionColor ("Emisión", Color) = (0, 0, 0, 1)
        _Saturation ("Saturación", Range(0, 2)) = 1.15
        _OutlineColor ("Contorno de tinta", Color) = (0.035, 0.012, 0.03, 1)
        _OutlineWidth ("Contorno: grosor (unidades de mundo)", Range(0, 0.1)) = 0.014
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        // ---------------------------------------------------------------- contorno (casco invertido)
        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth;

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                // Se extruye en espacio de mundo para que las escalas no uniformes (las casillas son losas
                // aplastadas) no adelgacen el trazo por un lado.
                float3 worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
                float3 worldNormal = normalize(UnityObjectToWorldNormal(input.normal));
                worldPosition += worldNormal * _OutlineWidth;
                output.position = mul(UNITY_MATRIX_VP, float4(worldPosition, 1.0));
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                return _OutlineColor;
            }
            ENDCG
        }

        // ---------------------------------------------------------------- color plano con dos bandas
        Pass
        {
            Name "FORWARD"
            Tags { "LightMode" = "ForwardBase" }
            Cull Back
            ZWrite On

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _ShadowColor;
            float _ShadowThreshold;
            float _ShadowSoftness;
            float _HighlightLift;
            fixed4 _RimColor;
            float _RimPower;
            float _RimCut;
            float _RimStrength;
            float _Saturation;

            UNITY_INSTANCING_BUFFER_START(PerInstance)
                UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
                UNITY_DEFINE_INSTANCED_PROP(fixed4, _EmissionColor)
            UNITY_INSTANCING_BUFFER_END(PerInstance)

            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPosition : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = TRANSFORM_TEX(input.texcoord, _MainTex);
                output.worldNormal = UnityObjectToWorldNormal(input.normal);
                output.worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                fixed4 tint = UNITY_ACCESS_INSTANCED_PROP(PerInstance, _Color);
                fixed4 emission = UNITY_ACCESS_INSTANCED_PROP(PerInstance, _EmissionColor);
                fixed3 albedo = tex2D(_MainTex, input.uv).rgb * tint.rgb;

                float3 normal = normalize(input.worldNormal);
                float3 lightDirection = normalize(_WorldSpaceLightPos0.xyz);
                float3 viewDirection = normalize(_WorldSpaceCameraPos - input.worldPosition);
                float halfLambert = dot(normal, lightDirection) * 0.5 + 0.5;

                // Dos bandas: sombra teñida / luz, y un realce fino en la zona más expuesta.
                float lit = smoothstep(_ShadowThreshold - _ShadowSoftness, _ShadowThreshold + _ShadowSoftness, halfLambert);
                float bright = smoothstep(_ShadowThreshold + 0.28 - _ShadowSoftness, _ShadowThreshold + 0.28 + _ShadowSoftness, halfLambert);
                float3 shaded = lerp(albedo * _ShadowColor.rgb, albedo, lit);
                shaded *= 1.0 + _HighlightLift * bright;

                float3 ambient = ShadeSH9(float4(normal, 1.0));
                float3 color = shaded * (_LightColor0.rgb * (0.55 + 0.45 * lit) + ambient);

                // Canto recortado (dos tonos, sin degradado) hacia la cámara.
                float fresnel = pow(1.0 - saturate(dot(normal, viewDirection)), _RimPower);
                float rim = smoothstep(_RimCut - 0.04, _RimCut + 0.04, fresnel) * _RimStrength;
                color += _RimColor.rgb * rim * (0.35 + 0.65 * lit);

                float grey = dot(color, float3(0.299, 0.587, 0.114));
                color = lerp(grey.xxx, color, _Saturation);
                color += emission.rgb;
                return fixed4(color, 1.0);
            }
            ENDCG
        }
    }

    Fallback "VertexLit"
}
