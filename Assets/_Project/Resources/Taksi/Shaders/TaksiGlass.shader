// Taksi camı: yarı saydam, gökyüzünü yansıtır (Fresnel ile kenarlarda daha yansıtıcı).
// İçerideki sürücü ve yolcu dışarıdan görünür. Köşe rengi = cam tonu (sRGB).
Shader "Taksi/Glass"
{
    Properties
    {
        _Opacity ("Saydamlık (dik bakış)", Range(0,1)) = 0.42
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        ZWrite Off

        CGPROGRAM
        #pragma surface surf Standard alpha:premul vertex:vert
        #pragma target 3.0

        half _Opacity;

        struct Input
        {
            float4 vcol;
            float3 worldNormal;
            float3 worldPos;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vcol = v.color;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 vc = IN.vcol.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
            vc = GammaToLinearSpace(vc);
            #endif
            float3 v = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float fres = pow(1.0 - saturate(abs(dot(v, normalize(IN.worldNormal)))), 3.0);
            o.Albedo = vc;
            o.Metallic = 0;
            o.Smoothness = 0.95;
            o.Alpha = saturate(_Opacity + fres * 0.5);
        }
        ENDCG
    }
    FallBack Off
}
