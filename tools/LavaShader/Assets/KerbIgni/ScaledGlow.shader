// Свечение лавы на дальней сфере Игни (2026-12-16): только прибавляет свет поверх того, что нарисовала игра.
// На солнце свечение слабее: там озёра и так яркие.
Shader "KerbIgni/ScaledGlow"
{
    Properties
    {
        _GlowMask ("Маска свечения", 2D) = "black" {}
        _Fade ("Видимость", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend One One
            ZWrite Off
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _GlowMask;
            float _Fade;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float glow = tex2D(_GlowMask, i.uv).a;
                float day = saturate(dot(normalize(i.normal), normalize(_WorldSpaceLightPos0.xyz)) * 3);
                float strength = glow * lerp(1, 0.2, day) * _Fade;
                return float4(float3(1.0, 0.40, 0.06) * strength, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
