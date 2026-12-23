// Свечение лавы на дальней сфере Игни (2026-12-16): только прибавляет свет поверх того, что нарисовала игра.
// На солнце свечение слабее: там озёра и так яркие.
Shader "KerbIgni/ScaledGlow"
{
    Properties
    {
        _GlowMask ("Маска свечения", 2D) = "black" {}
        _Fade ("Видимость", Float) = 1
        _Season ("Сила сезона извержений 0-1", Range(0, 1)) = 0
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
            float _Fade, _Season;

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
                float strength = glow * lerp(1, 0.2, day) * (1 + 0.7 * _Season);
                // Кратер вулкана - середина карты, и там всегда полдень: общее ослабление на солнце гасило бы его и в
                // извержение. Радиус озера и кромки около 9 км, это 0,05 радиана.
                float away = length((i.uv - 0.5) * float2(6.2832, 3.1416));
                strength = (strength + _Season * (0.25 + glow) * (1 - smoothstep(0.02, 0.06, away))) * _Fade;
                return float4(float3(1.0, 0.40, 0.06) * strength, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
