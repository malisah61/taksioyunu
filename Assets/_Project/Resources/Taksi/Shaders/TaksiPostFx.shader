// Kamera son işlemi (Built-in RP, OnRenderImage): sinematik ton eşleme (ACES), renk ayarı, vinyet, parlama (bloom).
Shader "Taksi/PostFx"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
        _BloomTex ("", 2D) = "black" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    half _Exposure, _Saturation, _Contrast, _Vignette, _BloomStrength, _Threshold;
    half3 _Tint;

    half3 ACES(half3 x)
    {
        const half a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
        return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
    }

    half4 fragComposite(v2f_img i) : SV_Target
    {
        half3 c = tex2D(_MainTex, i.uv).rgb;
        c += tex2D(_BloomTex, i.uv).rgb * _BloomStrength;
        c *= _Exposure * _Tint;
        c = ACES(c);
        half l = dot(c, half3(0.2126, 0.7152, 0.0722));
        c = lerp(l.xxx, c, _Saturation);
        c = max(0, (c - 0.18) * _Contrast + 0.18);
        half2 d = i.uv - 0.5;
        c *= saturate(1.0 - dot(d, d) * _Vignette);
        return half4(c, 1);
    }

    // parlak bölgeleri al + 4 örnekle küçült
    half4 fragPrefilter(v2f_img i) : SV_Target
    {
        float2 o = _MainTex_TexelSize.xy;
        half3 c = tex2D(_MainTex, i.uv + o * float2(-1, -1)).rgb + tex2D(_MainTex, i.uv + o * float2(1, -1)).rgb
                + tex2D(_MainTex, i.uv + o * float2(-1, 1)).rgb + tex2D(_MainTex, i.uv + o * float2(1, 1)).rgb;
        c *= 0.25;
        half br = max(c.r, max(c.g, c.b));
        half k = saturate((br - _Threshold) / max(br, 1e-4));
        return half4(c * k, 1);
    }

    // 4 köşe örnekli bulanıklaştırma (küçültme/büyütme zincirinde)
    half4 fragBlur(v2f_img i) : SV_Target
    {
        float2 o = _MainTex_TexelSize.xy * 1.5;
        half3 c = tex2D(_MainTex, i.uv + o * float2(-1, -1)).rgb + tex2D(_MainTex, i.uv + o * float2(1, -1)).rgb
                + tex2D(_MainTex, i.uv + o * float2(-1, 1)).rgb + tex2D(_MainTex, i.uv + o * float2(1, 1)).rgb;
        return half4(c * 0.25, 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragComposite
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragPrefilter
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlur
            ENDCG }
    }
    FallBack Off
}
