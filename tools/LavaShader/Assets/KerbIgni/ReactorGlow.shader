// Сияние солнца в реакторе (2026-12-23): белый жар поверх шара, корона у края и мягкий ореол с медленными языками.
// Прямоугольник лицом к камере, начало координат - центр шара, метры. Стоит он перед шаром, а не в его центре: иначе свет
// не ложился бы на сам шар и обручи. Катушки, стойки и барабаны ближе к камере и закрывают его как настоящие.
Shader "KerbIgni/ReactorGlow"
{
    Properties
    {
        _Level ("Мощность 0-1", Float) = 1
        _Sun ("Радиус шара, м", Float) = 0.62
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            // Мягкое сложение: на светлом небе обычное выбелило бы ореол в пятно с резким краем.
            Blend One OneMinusSrcColor
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define REACH 2.6
            #define AHEAD 0.95

            float _Level, _Sun;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 eye : TEXCOORD1;
                float2 plane : TEXCOORD2;
            };

            v2f vert(float4 v : POSITION)
            {
                v2f o;
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                float far = max(length(eye), 0.01);
                float3 view = eye / far;
                // Верх - ось реактора; с торца направление любое.
                float3 side = cross(float3(0, 1, 0), view);
                side = dot(side, side) < 1e-6 ? float3(1, 0, 0) : normalize(side);
                float3 at = view * min(AHEAD, far * 0.5) + (side * v.x + cross(view, side) * v.y) * REACH;
                o.local = at;
                o.eye = eye;
                o.plane = v.xy;
                o.pos = UnityObjectToClipPos(float4(at, 1));
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // Расстояние луча зрения до центра: край шара точно на _Sun с любой точки.
                float3 ray = normalize(i.local - i.eye);
                float d = length(i.eye + ray * max(dot(-i.eye, ray), 0));
                float outside = max(d - _Sun, 0);
                float angle = atan2(i.plane.y, i.plane.x), t = _Time.y;
                float tongues = 0.5 + 0.22 * sin(angle * 5 + t * 0.6) + 0.17 * sin(angle * 9 - t * 0.9) + 0.11 * sin(angle * 16 + t * 1.4);
                float breath = 1 + 0.04 * sin(t * 2.3) + 0.03 * sin(t * 5.1);

                float inside = saturate(1 - d / _Sun);
                float3 light = float3(1, 0.93, 0.70) * smoothstep(0, 0.75, inside) * 0.75;
                light += float3(1, 0.80, 0.38) * exp(-outside / 0.09) * 0.75;
                light += float3(1, 0.62, 0.20) * exp(-outside / (0.22 + 0.22 * tongues)) * 0.55;
                light += float3(1, 0.48, 0.12) * exp(-outside / 0.75) * 0.22;
                // К краю прямоугольника свет обязан дойти до нуля.
                light *= breath * _Level * (1 - smoothstep(1.2, 1.9, d));
                float noise = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                return float4(saturate(light + noise / 255), 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
