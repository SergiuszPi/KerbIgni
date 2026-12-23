// Планета для картинок столба: карта цвета и тонкая дымка у края. Свечение лавы кладёт сверху
// настоящий ScaledGlow, как в игре. В игру не идёт.
Shader "Hidden/KerbIgni/PlumePlanet"
{
    Properties
    {
        _MainTex ("Карта", 2D) = "black" {}
        _SunDir ("Солнце", Vector) = (0, 1, 0, 0)
        _Haze ("Дымка", Float) = 0
        _Noise ("Шум", 3D) = "gray" {}
        _Grain ("Зерно земли вблизи", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            Name "SHADE"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _SunDir;
            sampler3D _Noise;
            float _Grain, _Haze;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 body : TEXCOORD2; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = v.normal;
                o.body = v.vertex.xyz;
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal), up = normalize(i.body), sun = normalize(_SunDir.xyz);
                float3 eye = normalize(_WorldSpaceCameraPos - i.body);
                float light = saturate(dot(n, sun)) * smoothstep(-0.02, 0.05, dot(up, sun));
                float3 c = tex2D(_MainTex, i.uv).rgb * (light * 1.15 + 0.02);
                if (_Grain > 0)
                {
                    // Камни и неровности: вблизи карта цвета - одно пятно, и туче не с чем сравниться.
                    float2 g = tex3Dlod(_Noise, float4(i.body * 5, 0)).rg + tex3Dlod(_Noise, float4(i.body * 41, 0)).rg + tex3Dlod(_Noise, float4(i.body * 330, 0)).rg;
                    c *= 0.35 + 0.45 * g.x;
                    c = lerp(c, float3(0.17, 0.125, 0.06), _Haze * (1 - exp(-length(_WorldSpaceCameraPos - i.body) / 60)));
                }
                float rim = pow(1 - saturate(dot(up, eye)), 4);
                c = lerp(c, float3(0.62, 0.50, 0.20) * saturate(dot(up, sun) * 2 + 0.1), rim * 0.7);
                return float4(c, 1);
            }
            ENDCG
        }
        // Глубина для _CameraDepthTexture: по ней столб прячется за вулканом.
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert(appdata_base v) : SV_POSITION { return UnityObjectToClipPos(v.vertex); }
            float4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
