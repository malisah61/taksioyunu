// Taksi oyununun ana malzemesi (Built-in RP, surface shader).
// Köşe rengi rgb = albedo (sRGB), a = pürüzsüzlük.
// TEXCOORD2 = (boya maskesi, metal, sürekli ışık, gece ışığı [1 = hep, 0.5 = rastgele pencere])
// TEXCOORD3 = (ışık rengi rgb sRGB, ışık grubu / 10)  grup: 1 far, 2 fren, 3 sol sinyal, 4 sağ sinyal, 5 geri, 6 tabela
Shader "Taksi/Lit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _PaintColor ("Paint", Color) = (1,0.78,0.05,1)
        _LightState ("Lights (head, brake, blinkL, blinkR)", Vector) = (0,0,0,0)
        _LightState2 ("Lights2 (reverse, sign, -, -)", Vector) = (0,0,0,0)
        _Dirt ("Dirt", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5

        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _PaintColor;
        float4 _LightState;
        float4 _LightState2;
        float _TaksiNight;
        half _Dirt;

        struct Input
        {
            float2 uv_MainTex;
            float4 vcol;
            float4 ext;
            float4 ext2;
            float3 worldPos;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vcol = v.color;
            o.ext = v.texcoord2;
            o.ext2 = v.texcoord3;
        }

        float hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            float3 vc = IN.vcol.rgb;
            float3 ecol = IN.ext2.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
            vc = GammaToLinearSpace(vc);
            ecol = GammaToLinearSpace(ecol);
            #endif
            float3 albedo = tex.rgb * vc * _Color.rgb;
            albedo = lerp(albedo, _PaintColor.rgb * vc, saturate(IN.ext.x));
            albedo *= (1.0 - _Dirt * 0.35);

            float g = round(IN.ext2.a * 10.0);
            float lf = 1.0;
            lf = (g == 1.0) ? _LightState.x : lf;
            lf = (g == 2.0) ? _LightState.y : lf;
            lf = (g == 3.0) ? _LightState.z : lf;
            lf = (g == 4.0) ? _LightState.w : lf;
            lf = (g == 5.0) ? _LightState2.x : lf;
            lf = (g == 6.0) ? _LightState2.y : lf;

            float night = saturate(_TaksiNight);
            float randomLit = step(0.42, hash31(floor(IN.worldPos * 0.37) + 0.5));
            float nightLit = (IN.ext.w > 0.75) ? 1.0 : randomLit * step(0.25, IN.ext.w);
            float3 emission;
            if (g > 0.5)
                emission = ecol * lf * 2.2 + ecol * IN.ext.z * 0.15;
            else
                emission = ecol * (IN.ext.z + IN.ext.w * night * nightLit * 1.6);

            o.Albedo = albedo;
            o.Metallic = saturate(IN.ext.y);
            o.Smoothness = saturate(IN.vcol.a * (1.0 - _Dirt * 0.6));
            o.Emission = emission;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
