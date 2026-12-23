// Магнитное поле двигателя антиматерии: линии от внешнего кольца к струе с бегущими по ним сгустками и свет обмоток
// (_Ring = 1). Сетки строит DrivePlume: uv.x - место вдоль линии 0-1, uv.y - сдвиг сгустков.
Shader "KerbIgni/DriveField"
{
    Properties
    {
        _Level ("Тяга 0-1", Float) = 1
        _Ring ("Кольца", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Level, _Ring;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normal), normalize(i.view)));
                float ends = sqrt(saturate(sin(i.uv.x * 3.14159265)));
                float run = pow(0.5 + 0.5 * cos((i.uv.x * 3 - _Time.y * 1.4 + i.uv.y) * 6.2831853), 24);
                float3 field = (float3(0.34, 0.22, 0.85) * 0.42 + float3(1.0, 0.35, 0.80) * run) * ends;
                float3 ring = float3(0.22, 0.75, 1.0) * (0.95 + 0.15 * sin(_Time.y * 5 + i.uv.y * 2));
                return float4(lerp(field, ring, _Ring) * facing * facing * _Level, 0);
            }
            ENDCG
        }
    }
}
