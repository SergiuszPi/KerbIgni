// Свечение вокруг корабля при включённой искусственной тяжести (2026-12-23): оболочка-эллипсоид по габаритам корабля,
// только прибавляет свет. Яркий край и почти пустая середина: корабль сквозь неё виден как есть. Волны бегут к «низу»
// корабля (ось -y оболочки), _Bands = 0 их убирает.
Shader "KerbIgni/GravityGlow"
{
    Properties
    {
        _Color ("Цвет", Color) = (0.30, 0.55, 1.0, 1)
        _Strength ("Яркость", Float) = 0.28
        _Bands ("Волны", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color;
            float _Strength, _Bands;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float height : TEXCOORD2;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                o.height = v.vertex.y;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float facing = abs(dot(normalize(i.normal), normalize(i.view)));
                // Край эллипсоида гаснет в ноль: иначе виден резкий контур «пузыря».
                float soft = smoothstep(0, 0.9, facing);
                float rim = (1 - facing) * soft;
                float wave = pow(0.5 + 0.5 * cos((i.height * 7 + _Time.y * 0.35) * 6.2831853), 6);
                float glow = rim * 2.6 + 0.04 + wave * _Bands * (0.08 + 0.55 * (1 - facing)) * smoothstep(0, 0.65, facing);
                return float4(_Color.rgb * glow * _Strength, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
