// Поверхность лавового океана Игни (2026-12-16). Стоковый материал океана - водный шейдер с кадрами 512x512:
// на Игни он давал плитку по всей планете и плоские многоугольники издалека. Здесь узор считается по точке на
// сфере, повторов нет, а издалека детали гаснут и переходят в ту же карту, что у вида с орбиты.
Shader "KerbIgni/LavaSurface"
{
    Properties
    {
        _ColorMap ("Карта цвета планеты", 2D) = "black" {}
        // Только для картинок: в игре сушу закрывает рельеф, а на картинках её вырезает эта маска.
        _LandMask ("Маска суши", 2D) = "black" {}
        // Озеро в кратере рисуется на кусках рельефа: только ниже уровня и со сдвигом по глубине.
        _Lake ("Озеро", Float) = 0
        _LakeLevel ("Уровень озера, м", Float) = 0
        _DepthOffset ("Сдвиг по глубине", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            ZWrite On
            Offset [_DepthOffset], [_DepthOffset]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _ColorMap;
            sampler2D _LandMask;
            float4 _ColorMap_TexelSize;

            // Задаёт плагин каждый кадр: центр тела в мире и поворот из мира в оси тела
            // (x - долгота игры 0, y - север, z - долгота 90).
            float4 _IgniCenter;
            float4x4 _IgniFrame;
            float _IgniRadius;
            float _Lake;
            float _LakeLevel;
            // Пузыри: яркость, размер и скорость. Задаёт плагин (VolcanoTuning): незаданное равно нулю, и пузырей нет.
            float _IgniBubbles, _IgniBubbleSize, _IgniBubbleRate;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 body : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.body = mul((float3x3)_IgniFrame, world - _IgniCenter.xyz);
                o.normal = normalize(world - _IgniCenter.xyz);
                return o;
            }

            // Хеш по целым номерам ячейки: синусные хеши на координатах в тысячи метров дают полосы.
            float3 Hash3(int3 c)
            {
                uint3 v = uint3(c + 32768);
                v = v * 1664525u + 1013904223u;
                v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
                v ^= v >> 16u;
                v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
                return float3(v >> 8u) / 16777215.0;
            }

            float Noise(float3 p)
            {
                int3 i = (int3)floor(p);
                float3 f = p - floor(p);
                f = f * f * (3 - 2 * f);
                float a = Hash3(i).x, b = Hash3(i + int3(1, 0, 0)).x;
                float c = Hash3(i + int3(0, 1, 0)).x, d = Hash3(i + int3(1, 1, 0)).x;
                float e = Hash3(i + int3(0, 0, 1)).x, g = Hash3(i + int3(1, 0, 1)).x;
                float h = Hash3(i + int3(0, 1, 1)).x, k = Hash3(i + int3(1, 1, 1)).x;
                return lerp(lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y), lerp(lerp(e, g, f.x), lerp(h, k, f.x), f.y), f.z);
            }

            float3 Noise3(float3 p)
            {
                return float3(Noise(p), Noise(p + 19.7), Noise(p + 47.3));
            }

            // Ячейки корки: x - расстояние до границы ячейки (в долях ячейки), y - случайное число пласта.
            float2 Plates(float3 p)
            {
                int3 cell = (int3)floor(p);
                float3 f = p - floor(p);
                float first = 8, second = 8, id = 0;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    int3 o = int3(x, y, z);
                    float3 h = Hash3(cell + o);
                    float3 r = o + h - f;
                    float d = dot(r, r);
                    if (d < first) { second = first; first = d; id = frac(h.x * 7.13 + h.y * 3.71); }
                    else if (d < second) second = d;
                }
                return float2(sqrt(second) - sqrt(first), id);
            }

            float2 MapUv(float3 dir)
            {
                float lon = atan2(dir.z, dir.x) / (2 * UNITY_PI);
                return float2(frac(0.25 - lon), asin(clamp(dir.y, -1, 1)) / UNITY_PI + 0.5);
            }

            // Вес слоя: мельче пары пикселей слой превращается в рябь, поэтому уступает своему среднему.
            float Detail(float size, float footprint)
            {
                return saturate(2 - footprint * 8 / size);
            }

            // Цвет по жару: 0 - тёмная корка, 1 - жёлтая жидкая лава.
            float3 Molten(float t)
            {
                float3 c = lerp(float3(0.20, 0.015, 0.0), float3(0.85, 0.12, 0.0), saturate(t * 2));
                c = lerp(c, float3(1.0, 0.45, 0.02), saturate(t * 2 - 0.8));
                return lerp(c, float3(1.0, 0.82, 0.30), saturate(t * 3 - 2.1));
            }

            // Пузыри кипения (2026-12-16): в ячейке со стороной size вздувается купол, лопается и расходится светлым
            // кольцом. Возвращает прибавку жара (под краем купола - убавку). Центр не ближе наибольшего радиуса к
            // стенке ячейки, поэтому соседние ячейки перебирать не нужно.
            float Bubbles(float3 p, float size, float t)
            {
                int3 cell = (int3)floor(p / size);
                float3 h = Hash3(cell);
                // Своя длина цикла, 2,5-6 с; номер цикла меняет место и размер следующего пузыря.
                float phase = t / lerp(2.5, 6, h.x) + h.y;
                float3 r = Hash3(cell + int3((int)floor(phase) * 71, 0, 0));
                float life = frac(phase);
                float3 center = (cell + 0.3 + 0.4 * r) * size;
                float radius = size * (0.14 + 0.14 * r.x * r.x);
                float d = length(p - center) / radius;
                if (life < 0.75)
                {
                    float grow = sqrt(life / 0.75);
                    float x = d / max(grow, 0.05);
                    // Купол: тонкая верхушка светлее, вокруг тёмный обод - иначе на ярком озере пузыря не видно.
                    float dome = sqrt(saturate(1 - x * x)) * 0.45;
                    float rim = smoothstep(0.75, 1.0, x) * (1 - smoothstep(1.0, 1.35, x)) * 0.35;
                    return (dome - rim) * saturate(life * 8);
                }
                // Лопнул: яркое пятно гаснет, кольцо уходит наружу.
                float burst = (life - 0.75) / 0.25;
                float ring = 1 - smoothstep(0, 0.25, abs(d - 1 - 0.7 * burst));
                float flash = saturate(1 - d) * saturate(1 - burst * 3);
                return (ring * 0.45 + flash * 0.6) * (1 - burst);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.body);
                // 2026-12-16: куски рельефа берутся из общего запаса и уносят материал озера с собой, а высотой равнину
                // от кратера не отличить - на ней лежали квадраты лавы. Поэтому озеро обрезается и по месту: центр
                // кратера в осях тела - (0, 0, -1), широта 0, долгота -90; 0.998885 = cos(8500 м / 180 км).
                if (_Lake > 0.5) clip(min(_LakeLevel - (length(i.body) - _IgniRadius), (-dir.z - 0.998885) * _IgniRadius));
                float3 p = dir * _IgniRadius;
                float footprint = max(length(fwidth(i.body)), 0.01);
                float t = _Time.y;

                // Карта вида с орбиты: долгота карты = -90 - долгота игры, строка 0 - север.
                clip(0.5 - tex2Dlod(_LandMask, float4(MapUv(dir), 0, 0)).r);
                // Точка выборки искривлена на размер точки карты: без этого на 35-50 км проступали квадраты
                // (2026-12-16). Издалека точка карты мельче пикселя, и искривление сходит на нет - берег не
                // набирает цвет суши.
                float warp = saturate(2 - footprint / 150);
                float3 bent = p + warp * ((Noise3(p / 330) - 0.5) * 520 + (Noise3(p / 130) - 0.5) * 200);
                float2 uv = MapUv(normalize(bent));
                // Уровень уменьшения задан явно: по производным uv на линии смены долготы вышел бы шов.
                float texel = 2 * UNITY_PI * _IgniRadius * _ColorMap_TexelSize.x;
                float3 map = tex2Dlod(_ColorMap, float4(uv, 0, max(log2(footprint / texel), 0))).rgb;

                // Где озеро открыто, а где под коркой, берётся из яркости карты: тогда озёра вблизи лежат там же,
                // где светлые пятна издалека. Шум добавляет то, чего в точке карты (276 м) нет.
                float bright = saturate((dot(map, float3(0.35, 0.55, 0.10)) - 0.22) * 2.6);
                float open = bright * 0.65 + Noise(p / 700 + float3(0, t * 0.006, 0)) * 0.25 + Noise(p / 190 - t * 0.012) * 0.10;

                // Медленное течение: координаты узора сносит шумом, который сам ползёт.
                float3 flow = (Noise3(p / 420 + t * 0.008) - 0.5) * 140;
                flow += (Noise3(p / 90 - t * 0.02) - 0.5) * 30 * Detail(90, footprint);
                // Изгиб краёв: без него пласты выглядят ровными многоугольниками.
                flow += (Noise3(p / 38) - 0.5) * 16 * Detail(38, footprint);
                float3 q = p + flow;

                // Пласты около 140 м и трещины внутри них около 28 м.
                float wBig = Detail(140, footprint);
                float2 big = Plates(q / 140);
                float wSmall = Detail(28, footprint);
                float2 small = wSmall > 0 ? Plates((q + flow * 0.3) / 28) : float2(0.3, 0.5);

                // Разломы около 800 м: по ним видно движение с 10-30 км, где пласты уже мельче пикселя.
                float wHuge = Detail(800, footprint);
                float2 huge = Plates((q + (Noise3(p / 260) - 0.5) * 190) / 800);
                float rift = (1 - smoothstep(0, 0.035 + 0.06 * open, huge.x)) * wHuge;

                float widthBig = 0.04 + 0.22 * smoothstep(0.35, 0.75, open);
                float seam = 1 - smoothstep(0, widthBig, big.x);
                float vein = (1 - smoothstep(0, 0.09, small.x)) * wSmall;
                // Свечение вокруг шва: корка у края тоньше и горячее.
                float halo = 1 - smoothstep(0, widthBig * 3, big.x);

                float pool = smoothstep(0.55, 0.72, open);
                float churn = Noise(q / 35 + t * 0.05) * 0.6 + Noise(q / 9 - t * 0.09) * 0.4 * Detail(9, footprint);
                churn = lerp(0.5, churn, Detail(35, footprint));

                // Обрывки корки, плывущие по открытой лаве: без них озеро вблизи - ровная оранжевая заливка.
                float wRaft = Detail(22, footprint);
                float raft = smoothstep(0.54, 0.60, Noise(q / 22 - t * 0.03) * 0.7 + Noise(q / 6.5) * 0.3) * wRaft;

                float heat = seam * (0.55 + 0.45 * churn);
                heat = max(heat, halo * halo * 0.30);
                heat = max(heat, vein * (0.25 + 0.5 * halo) * (1 - pool));
                heat = max(heat, pool * (0.35 + 0.6 * churn));
                heat = lerp(heat, 0.08 + 0.55 * smoothstep(0.35, 0.65, Noise(q / 2.5)), raft * pool);
                // Дальше, чем пласт различим: тот же средний жар, без узора.
                heat = lerp(0.16 + 0.10 * open + 0.45 * pool, heat, wBig);
                heat = max(heat, rift * (0.55 + 0.3 * churn));

                // Кипят открытые озёра; дальше пары сотен метров пузыри мельче пикселя и гаснут.
                float boil = pool * (1 - raft);
                if (boil > 0.01)
                {
                    float size = max(_IgniBubbleSize, 0.1), pace = t * _IgniBubbleRate;
                    float wLarge = Detail(5 * size, footprint), wFine = Detail(1.6 * size, footprint);
                    // Большие купола видно за километры (2026-12-16): мелкие пропадают уже в сотнях метров.
                    float wDome = Detail(24 * size, footprint);
                    float bubble = 0;
                    if (wLarge > 0) bubble = Bubbles(p, 11 * size, pace) * wLarge;
                    if (wFine > 0) bubble += Bubbles(p + 5.3, 3.5 * size, pace * 1.4) * wFine;
                    if (wDome > 0) bubble += Bubbles(p + 11.7, 48 * size, pace * 0.5) * wDome;
                    heat = saturate(heat + bubble * boil * _IgniBubbles);
                }

                float grain = Noise(q / 6) * 0.5 + Noise(q / 1.7) * 0.5;
                grain = lerp(0.5, grain, Detail(6, footprint));
                float3 crust = float3(0.20, 0.095, 0.065) * (0.55 + 0.9 * big.y * wBig + 0.45 * (1 - wBig));
                crust *= 0.55 + 0.9 * grain;
                // Складки застывающей корки поперёк течения.
                float fold = Noise(float3(q.x / 3.5, q.y / 11, q.z / 11));
                crust *= lerp(1, 0.6 + 0.8 * fold, Detail(7, footprint));

                float3 sun = normalize(_WorldSpaceLightPos0.xyz);
                float3 n = normalize(i.normal);
                float day = saturate(dot(n, sun));
                float3 light = day * _LightColor0.rgb + 0.12;

                float molten = smoothstep(0.02, 0.30, heat);
                float3 near = lerp(crust * light, Molten(heat), molten);

                // Открытая лава светится и издалека (2026-12-16): при одном солнечном свете свечение пропадало с
                // высотой, и в тени море было тёмным.
                float3 far = map * lerp(light, max(light, 1.1), bright);

                float farness = smoothstep(18, 110, footprint);
                return float4(lerp(near, far, farness), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
