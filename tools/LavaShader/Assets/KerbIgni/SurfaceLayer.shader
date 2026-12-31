// Цвет дневной земли Игни по каждой точке экрана (2026-12-16). Стоковый материал берёт цвет из вершин рельефа, а с
// высоты игра ставит их через сотни метров: пятна серы и жилы расплывались. Слой идёт в том же отложенном проходе
// после земли и заменяет только её альбедо, поэтому свет, тени, нормали и дымка остаются стоковыми. Без отложенного
// рендера (мод Deferred) прохода нет, и земля выглядит как без слоя.
Shader "KerbIgni/SurfaceLayer"
{
    SubShader
    {
        Tags { "Queue" = "Geometry+1" "RenderType" = "Opaque" }

        Pass
        {
            Tags { "LightMode" = "Deferred" }
            // Цвет: новый + старый * (1 - вес). Прозрачность каждой цели (окклюзия, гладкость) не трогается. В целях
            // 1-3 пишется чёрный с весом ноль, то есть они остаются как были.
            Blend One SrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"

            sampler2D _ColorMap;
            float4 _ColorMap_TexelSize;

            // Оси и центр тела задаёт плагин (LavaOcean), остальное - панель цвета поверхности (SurfaceTuner).
            float4 _IgniCenter;
            float4x4 _IgniFrame;
            float _IgniRadius;
            float _IgniBasalt, _IgniSulfur, _IgniSaturation, _IgniGain;
            // Пепел после чёрной стены: заметность и до какого расстояния от вулкана он уже лёг, м (WallRules).
            float _IgniAsh, _IgniAshFront;
            #include "WallShape.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 body : TEXCOORD0;
            };

            struct targets
            {
                float4 albedo : SV_Target0;
                float4 specular : SV_Target1;
                float4 normal : SV_Target2;
                float4 emission : SV_Target3;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.body = mul((float3x3)_IgniFrame, world - _IgniCenter.xyz);
                return o;
            }

            float Hash(int3 c)
            {
                uint3 v = uint3(c + 32768);
                v = v * 1664525u + 1013904223u;
                v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
                v ^= v >> 16u;
                v.x += v.y * v.z;
                return (v.x >> 8u) / 16777215.0;
            }

            float Noise(float3 p)
            {
                int3 i = (int3)floor(p);
                float3 f = p - floor(p);
                f = f * f * (3 - 2 * f);
                float a = Hash(i), b = Hash(i + int3(1, 0, 0));
                float c = Hash(i + int3(0, 1, 0)), d = Hash(i + int3(1, 1, 0));
                float e = Hash(i + int3(0, 0, 1)), g = Hash(i + int3(1, 0, 1));
                float h = Hash(i + int3(0, 1, 1)), k = Hash(i + int3(1, 1, 1));
                return lerp(lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y), lerp(lerp(e, g, f.x), lerp(h, k, f.x), f.y), f.z);
            }

            float2 MapUv(float3 dir)
            {
                float lon = atan2(dir.z, dir.x) / (2 * UNITY_PI);
                return float2(frac(0.25 - lon), asin(clamp(dir.y, -1, 1)) / UNITY_PI + 0.5);
            }

            // Мельче пары пикселей узор превращается в рябь, поэтому гаснет.
            float Detail(float size, float footprint)
            {
                return saturate(2 - footprint * 4 / size);
            }

            // Шум от -1 до 1, затухающий там, где его не различить.
            float Wave(float3 p, float size, float footprint)
            {
                return (Noise(p / size) * 2 - 1) * Detail(size, footprint);
            }

            targets frag(v2f i)
            {
                float3 dir = normalize(i.body);
                // Подсолнечная точка - (0, 0, -1). Слой нужен там, где базальт и сера: до 62 градусов от неё
                // целиком, к 75 сходит на нет, дальше пояс и ночь остаются стоковыми.
                float weight = smoothstep(0.259, 0.469, -dir.z);
                clip(weight - 0.001);

                float3 p = dir * _IgniRadius;
                float footprint = max(length(fwidth(i.body)), 0.01);

                // Точка выборки искривлена на размер точки карты, иначе вдоль пятен видны её квадраты. Вторая, мелкая
                // ступень (2026-12-28) - для рыжих выбросов и кольцевых налётов: их порог ниже не отрезает.
                float3 bend = float3(Noise(p / 330), Noise(p / 330 + 19.7), Noise(p / 330 + 47.3)) - 0.5;
                float3 fray = float3(Noise(p / 75), Noise(p / 75 + 19.7), Noise(p / 75 + 47.3)) - 0.5;
                float3 bent = p + (bend * 300 + fray * 80 * Detail(75, footprint)) * saturate(2 - footprint / 150);
                float texel = 2 * UNITY_PI * _IgniRadius * _ColorMap_TexelSize.x;
                float3 map = tex2Dlod(_ColorMap, float4(MapUv(normalize(bent)), 0, max(log2(footprint / texel), 0))).rgb;

                // Сколько в точке серы. Карта даёт точку на 276 м, и мягкие переходы с 2 км выглядели мутью, а с 50 км -
                // размытой картинкой (2026-12-16). Поэтому ядро пятна отрезается резким рваным краем, а налёт вокруг остаётся
                // тусклым и мягким.
                const float3 basalt = float3(34, 28, 24) / 255, sulfur = float3(198, 172, 66) / 255;
                float red = max(map.r, 0.001);
                float hue = saturate((map.g / red - 0.64) / 0.08) * saturate((0.68 - map.b / red) / 0.1);
                float amount = saturate((map.r - basalt.r) / (sulfur.r - basalt.r)) * hue;
                float ragged = 0.40 * Wave(p, 300, footprint) + 0.28 * Wave(p, 130, footprint)
                    + 0.18 * Wave(p, 55, footprint) + 0.12 * Wave(p, 22, footprint) + 0.08 * Wave(p, 9, footprint);
                float band = 0.025 + saturate(footprint / 600) * 0.15;
                float core = smoothstep(0.58 - band, 0.58 + band, amount + ragged * 0.55 * saturate(amount / 0.2));
                float crust = min(amount * (1 + ragged * 0.6), 0.34);
                float level = lerp(crust, max(amount, 0.9), core);

                float3 color = map + (sulfur - basalt) * (level - amount) * hue;

                // Рыжее на суше - выбросы вулканов, а не лава, и цвет у них как на карте. Жил лавы на земле с 2026-12-28
                // нет: прежняя их дорисовка делала из выбросов яркие пятна с резким краем.

                float yellow = saturate(level * hue);
                float grey = dot(color, float3(0.299, 0.587, 0.114));
                color = lerp(color, (grey + (color - grey) * _IgniSaturation) * _IgniSulfur, yellow);
                // 0,7 - яркость базальта, подобранная автором на панели (2026-12-16); единица на панели - вид мода.
                color *= lerp(_IgniBasalt * 0.7, 1, max(yellow, saturate((map.r - 0.4) / 0.1)));

                // Зерно вместо фактуры стокового материала, которую слой закрывает.
                float grain = Wave(p, 40, footprint) * 0.5 + Wave(p, 9, footprint) * 0.3 + Wave(p, 2.2, footprint) * 0.2;
                color *= 1 + grain * 0.22;
                // Та же серая прибавка, что у шума цвета в Config/Igni.cfg: без неё слой темнее земли за его краем.
                color = lerp(color, float3(0.27, 0.24, 0.22), 0.12) * _IgniGain;

                // Тонкий серый налёт после чёрной стены: неровный, земля под ним угадывается. 100000 - WallRules.Range.
                float away = acos(clamp(-dir.z, -1, 1)) * _IgniRadius;
                // Восток здесь +x, север +y. Пепел лежит языками, как шла туча.
                float along = WallAlong(away, atan2(dir.x, dir.y));
                float ash = _IgniAsh * saturate((_IgniAshFront - along) / 3000) * smoothstep(0, 0.3, 1 - max(away, along) / 100000);
                float blotch = saturate(0.75 + 0.45 * Wave(p, 140, footprint) + 0.3 * Wave(p, 23, footprint));
                // 2026-12-31 (просьба автора): ровная серая краска на пепел не походила. Теперь это комья и крошка: холодный
                // матовый серый с крапом, местами лежит гуще, в прогалинах видна земля. Мелкое гаснет вместе с Wave, и
                // вдали остаётся прежний налёт.
                // Искривление прячет квадраты шума; повороты ступеней - тоже.
                float3 q = p + (float3(Noise(p / 1.7), Noise(p / 1.7 + 5.3), Noise(p / 1.7 + 11.9)) - 0.5) * 0.35;
                float3 r = float3(dot(q, float3(0.36, 0.48, -0.8)), dot(q, float3(-0.8, 0.6, 0)), dot(q, float3(0.48, 0.64, 0.6)));
                float clumps = Wave(q, 3.1, footprint) * 0.45 + Wave(r, 0.9, footprint) * 0.35 + Wave(q, 0.3, footprint) * 0.3;
                float specks = Wave(r, 0.11, footprint) * 0.6 + Wave(q, 0.045, footprint) * 0.4;
                float cover = saturate(blotch * 0.8 + clumps * 0.9 + specks * 0.5);
                float3 cinder = float3(0.33, 0.325, 0.32) * (1 + grain * 0.1 + clumps * 0.3 + specks * 0.55);
                color = lerp(color, cinder, ash * cover * 0.9);

                targets o;
                o.albedo = float4(saturate(color) * weight, 1 - weight);
                o.specular = o.normal = o.emission = float4(0, 0, 0, 1);
                return o;
            }
            ENDCG
        }
    }
}
