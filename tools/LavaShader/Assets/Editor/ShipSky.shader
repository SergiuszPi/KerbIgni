// Небо только для картинок: сернистая дымка Игни, в игре его рисует Scatterer.
Shader "Hidden/ShipSky"
{
    SubShader
    {
        Tags { "Queue" = "Background" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = saturate(d.y);
                float3 c = lerp(float3(0.66, 0.50, 0.23), float3(0.34, 0.25, 0.17), saturate(up * 3.5));
                c = lerp(c, float3(0.10, 0.08, 0.09), saturate((up - 0.25) * 1.6));
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
