// Posproceso de la mesa: resplandor de lo más claro (los efectos y las incrustaciones), ajuste de color y viñeta.
// Lo usa el componente PostBelmont de la cámara. Pasadas: 0 = filtro de claros, 1 = desenfoque, 2 = composición.
Shader "Hidden/Descenso/PostBelmont"
{
    Properties { _MainTex ("", 2D) = "white" {} }

    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _BloomTex;
    float4 _MainTex_TexelSize;
    float4 _Dir;
    float _Umbral, _Rodilla, _Intensidad, _Saturacion, _Contraste, _FuerzaTinte, _VinetaIntensidad, _VinetaRadio, _VinetaSuavidad;
    fixed4 _TinteBloom, _TinteSombras, _TinteLuces, _ColorVineta;

    fixed4 fragClaros(v2f_img i) : SV_Target
    {
        fixed4 c = tex2D(_MainTex, i.uv);
        float br = max(c.r, max(c.g, c.b));
        float soft = saturate((br - _Umbral + _Rodilla) / max(1e-4, 2.0 * _Rodilla));
        float gain = max(soft * soft * _Rodilla, br - _Umbral) / max(br, 1e-4);
        return fixed4(c.rgb * saturate(gain) , 1);
    }

    fixed4 fragDesenfoque(v2f_img i) : SV_Target
    {
        float2 o = _MainTex_TexelSize.xy * _Dir.xy;
        fixed4 c = tex2D(_MainTex, i.uv) * 0.227027;
        c += (tex2D(_MainTex, i.uv + o * 1.384615) + tex2D(_MainTex, i.uv - o * 1.384615)) * 0.316216;
        c += (tex2D(_MainTex, i.uv + o * 3.230769) + tex2D(_MainTex, i.uv - o * 3.230769)) * 0.070270;
        return c;
    }

    fixed4 fragComposicion(v2f_img i) : SV_Target
    {
        fixed4 src = tex2D(_MainTex, i.uv);
        float2 buv = i.uv;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) buv.y = 1.0 - buv.y;
        #endif
        fixed3 col = src.rgb + tex2D(_BloomTex, buv).rgb * _TinteBloom.rgb * _Intensidad;
        float lum = dot(col, float3(0.299, 0.587, 0.114));
        col = lerp(lum.xxx, col, _Saturacion);
        col = (col - 0.5) * _Contraste + 0.5;
        col += ((_TinteSombras.rgb - 0.5) * (1.0 - lum) + (_TinteLuces.rgb - 0.5) * lum) * _FuerzaTinte;
        float r = length((i.uv - 0.5) * float2(1.0, 0.8)) * 1.6;
        float v = smoothstep(_VinetaRadio, _VinetaRadio + _VinetaSuavidad, r) * _VinetaIntensidad;
        col = lerp(col, col * _ColorVineta.rgb, v);
        return fixed4(saturate(col), src.a);
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragClaros
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragDesenfoque
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragComposicion
            ENDCG }
    }
    Fallback Off
}
