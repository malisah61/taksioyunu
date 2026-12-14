// İnsanlar (Built-in RP, surface shader).
// _MainTex: ten/yüz/saç/göz ayrıntı dokusu, doğrusal değer * 0.5 olarak saklanır (0.5 = ortalama ton).
// Köşe rengi R = renk yuvası (0 ten, 1 üst, 2 alt, 3 ayakkabı, 4 saç, 5 göz); yuva rengi _Slots[] (MPB, doğrusal rgb + pürüzsüzlük).
Shader "Taksi/Person"
{
    Properties
    {
        _MainTex ("Ayrıntı atlası", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5

        sampler2D _MainTex;
        float4 _Slots[8];

        struct Input
        {
            float2 uv_MainTex;
            float slot;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.slot = v.color.r * 255.0;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            int s = clamp((int)(IN.slot + 0.5), 0, 7);
            float4 sc = _Slots[s];
            float3 d = tex2D(_MainTex, IN.uv_MainTex).rgb * 2.0;
            o.Albedo = saturate(d * sc.rgb);
            o.Smoothness = sc.a * saturate(d.g * 0.8 + 0.2);
            o.Metallic = 0;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
