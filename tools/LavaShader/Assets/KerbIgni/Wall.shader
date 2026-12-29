// Чёрная стена: туча раскалённого газа кольцом вокруг главного вулкана Игни (2026-12-23, этап 16). Объём, как у столба, но
// луч идёт не равными шагами, а по расстоянию до тучи: она высотой 800 м при радиусе 100 км, и равные шаги её пропускали бы.
// Оси объекта как у Plume.shader: начало в центре планеты, единица - её радиус, y - в кратер, z - на север, x - на восток.
// Внутри шейдера всё в метрах. Форма кольца та же, что WallRules.Height и Along (WallShape.cginc): меняется там - менять и здесь.
// Вид «занавес с жаром» выбран автором; отвергнуты пепельный вал, чёрный занавес без огня и горящая лавина.
Shader "KerbIgni/Wall"
{
    Properties
    {
        _Noise ("Шум", 3D) = "gray" {}
        _HeightMap ("Карта высот планеты", 2D) = "black" {}
        _Front ("Край, м от вулкана", Float) = 40000
        _Clock ("Время от начала, с", Float) = 0
        _Fade ("Доля версии при переходе", Range(0, 1)) = 1
        _UseDepth ("Есть ли у камеры карта глубины", Float) = 0
        _SunDir ("На солнце, в мире", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"
            #include "WallShape.cginc"

            #define STEPS 110
            #define R 180000.0
            #define TOP 800.0
            #define BODY 20000.0
            #define RANGE 100000.0
            #define TILE 3200.0
            #define TAU 6.2831853

            sampler3D _Noise;
            sampler2D _HeightMap;
            sampler2D _CameraDepthTexture;
            float _Front, _Clock, _Fade, _UseDepth;
            float4 _SunDir;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float4 screen : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            float2 Ball(float3 o, float3 d, float radius)
            {
                float b = dot(o, d);
                float3 side = o - b * d;
                float k = radius * radius - dot(side, side);
                if (k < 0) return float2(1, -1);
                k = sqrt(k);
                return float2(-b - k, -b + k);
            }

            float Rand(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hot(float t)
            {
                float3 c = lerp(float3(0.30, 0.02, 0.0), float3(1.0, 0.20, 0.01), saturate(t * 2));
                c = lerp(c, float3(1.0, 0.50, 0.06), saturate(t * 2 - 0.8));
                return lerp(c, float3(1.0, 0.85, 0.45), saturate(t * 3 - 2.1));
            }

            // Рельеф под точкой, м; карта вдвое мельче исходной, мелочи тучу не гнут.
            float Ground(float3 p)
            {
                float3 n = normalize(p);
                float2 uv = float2(0.5 - atan2(n.x, n.y) / TAU, asin(clamp(n.z, -1, 1)) / 3.14159265 + 0.5);
                return max(0, lerp(-1000, 7948, tex2Dlod(_HeightMap, float4(uv, 0, 0)).r));
            }

            // Узор едет вместе с краем: по кругу - доля оборота, поэтому шва нет, если витков целое число. Кольцо растёт в
            // десять раз, клубы вытянулись бы вместе с ним, поэтому число витков удваивается, а два соседних смешиваются.
            float Puff(float u, float h, float behind, float fine, float tall)
            {
                // Не меньше восьми витков: самый крупный узор берёт восьмую часть от них, и она должна быть целой.
                float level = max(log2(TAU * max(_Front, 1) / TILE), 3);
                float turns = exp2(floor(level));
                float2 rest = float2((h / tall - _Clock * 9) , behind + _Clock * 14) * fine / TILE;
                float a = tex3Dlod(_Noise, float4(u * turns * fine, rest, 0)).g;
                float b = tex3Dlod(_Noise, float4(u * turns * 2 * fine + 0.37, rest, 0)).g;
                return saturate((lerp(a, b, frac(level)) - 0.36) / 0.42);
            }

            // 1 у самого жерла, 0 с середины пути до края: там узор по кругу уже не тянется в полосы.
            float Axis(float away)
            {
                return 1 - smoothstep(0.25, 0.65, away / max(_Front, 1));
            }

            // Рваный хвост: тот же счёт витков, что у Puff, но мягкий шум (он вокруг 0,5, и долю просветов задаёт порог)
            // и узор, вытянутый вдоль пути.
            float Shred(float u, float behind, float fine)
            {
                float level = max(log2(TAU * max(_Front, 1) / TILE), 3);
                float turns = exp2(floor(level));
                float2 rest = float2(-_Clock * 9, behind * 0.4 + _Clock * 14) * fine / TILE;
                float a = tex3Dlod(_Noise, float4(u * turns * fine, rest, 0)).r;
                float b = tex3Dlod(_Noise, float4(u * turns * 2 * fine + 0.37, rest, 0)).r;
                return lerp(a, b, frac(level));
            }

            // Клуб по месту, того же размаха, что Puff.
            float Lump(float3 q, float fine)
            {
                return saturate((tex3Dlod(_Noise, float4(q * fine / TILE, 0)).g - 0.36) / 0.42);
            }

            struct Spot
            {
                float d;        // глубина внутри тучи, м; меньше нуля - расстояние до неё
                float h;        // над землёй, м
                float u;        // доля оборота вокруг вулкана
                float behind;   // метров позади края
                float along;    // метров от вулкана по счёту стены
                float tail;     // 0 - плотный лоб, 1 - рваный хвост
                float thin;     // доля плотности
                float huge, big, mid, fine;
            };

            Spot At(float3 p, float along, int detail)
            {
                Spot s;
                float flat = length(p.xz);
                float away = atan2(flat, p.y) * R;
                s.h = length(p) - R - Ground(p);
                float azimuth = atan2(p.x, p.z);
                s.u = azimuth / TAU;
                s.along = WallAlong(away, azimuth);
                s.behind = _Front - s.along;
                s.huge = s.big = s.mid = s.fine = 0.5;
                s.tail = 0;
                s.thin = 1;
                // По краю языка расстояние по счёту стены меняется вдвое быстрее, чем по земле: шаг по нему берётся с запасом.
                float far = max(max(-s.behind, s.behind - BODY) * 0.5, s.h - TOP * 1.3);
                if (far > 700) { s.d = -far; return s; }

                // С орбиты клуб меньше точки экрана и рябит: издали остаются только гряды в несколько километров.
                float near = 1 - smoothstep(60000, 170000, along);
                // Клубы вытянуты вверх: туча стоит занавесом.
                s.huge = Puff(s.u, s.h, s.behind, 0.125, 1);
                s.big = lerp(0.5, Puff(s.u, s.h, s.behind, 1, 5), near);
                if (detail > 0) s.mid = Puff(s.u, s.h, s.behind, 5, 3.5);
                if (detail > 1) s.fine = Puff(s.u, s.h, s.behind, 29, 1.6);
                // 2026-12-28: у самого жерла витки узора сходятся в точку, и изнутри тучи были видны полосы (снимки
                // автора). Там клубы берутся по месту, а не по кругу.
                float axis = Axis(away);
                if (axis > 0)
                {
                    float3 q = float3(p.x, s.h - _Clock * 9, p.z);
                    s.huge = lerp(s.huge, Lump(q, 0.125), axis);
                    s.big = lerp(s.big, lerp(0.5, Lump(q, 1), near), axis);
                    if (detail > 0) s.mid = lerp(s.mid, Lump(q, 5), axis);
                    if (detail > 1) s.fine = lerp(s.fine, Lump(q, 29), axis);
                }

                float b = s.behind - 2400 * (0.35 - s.huge) - 260 * (1 - s.big) - 60 * (1 - s.mid) - 20 * (1 - s.fine);
                float nose = pow(saturate(b / 160), 0.4);
                float reach = smoothstep(0, 0.3, 1 - max(away, s.along) / RANGE);
                float height = TOP * nose * smoothstep(0, 0.35, (BODY - s.behind) / BODY) * reach;
                float top = height * (0.60 + 0.30 * s.huge + 0.40 * s.big) + (110 * (s.mid - 0.5) + 22 * (s.fine - 0.5)) * saturate(height / 300);
                s.d = min(b < 0 ? b * 0.5 : b, top - s.h);
                // 2026-12-29: сплошная полоса в 20 км сверху читалась резиной. За плотным лбом туча рвётся на клочья и
                // редеет. Это только вид: жжёт по-прежнему вся полоса.
                s.tail = smoothstep(3000, 10000, s.behind + 5000 * (s.huge - 0.5));
                [branch] if (s.tail > 0)
                {
                    // Просветы по всей высоте сразу, поэтому узор берётся без высоты.
                    float hole = Shred(s.u, s.behind, 0.5);
                    if (axis > 0) hole = lerp(hole, tex3Dlod(_Noise, float4(float3(p.x, -_Clock * 9, p.z) * 0.5 / TILE, 0)).r, axis);
                    float keep = hole - 0.40 - 0.15 * smoothstep(11000, 20000, s.behind);
                    s.d = min(s.d, keep * 1500 + (1 - s.tail) * 1000);
                    s.thin = lerp(1, 0.14, s.tail);
                }
                return s;
            }

            // Молнии: кольцо поделено на участки около 2-3 км, у каждого свой жребий раз в 0,9 с. x - вспышка изнутри, y - сама нить.
            float2 Flash(Spot s, float along)
            {
                float slot = floor(_Clock / 0.9), part = frac(_Clock / 0.9);
                float cells = exp2(floor(max(log2(TAU * max(_Front, 1) / TILE), 3)) + 1);
                float cell = floor(s.u * cells);
                float lot = Rand(float3(cell, slot, 3));
                if (lot > 0.55) return 0;
                float blink = exp(-part * 5) * (0.6 + 0.4 * sin(part * 70));
                float place = (cell + 0.2 + 0.6 * Rand(float3(cell, slot, 7))) / cells;
                float side = (s.u - place) * TAU * _Front;
                float wide = 90000 + pow(along * 0.012, 2);
                float base = 80 + 220 * Rand(float3(cell, slot, 9));
                float glow = exp(-(side * side + pow(s.h - base - 150, 2)) / wide) * exp(-max(s.behind, 0) / 1800);
                float jag = 0, size = 90;
                for (int i = 0; i < 4; i++)
                {
                    float y = s.h / size + 13.7 * i + slot;
                    jag += size * 0.55 * (lerp(Rand(float3(floor(y), cell, i)), Rand(float3(floor(y) + 1, cell, i)), frac(y)) - 0.5);
                    size *= 0.42;
                }
                float thin = abs(side - jag);
                float width = max(3.7, along * 0.0009);
                float line0 = (exp(-thin * thin / (width * width)) + 0.25 * exp(-thin / (width * 4.8))) * step(s.h, base + 330);
                return float2(glow, line0) * blink;
            }

            float4 frag(v2f i) : SV_Target
            {
                if (_Fade <= 0.001 || _Front <= 0) return 0;
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz * R;
                float3 dir = normalize(i.local * R - eye);
                float3 sun = normalize(mul((float3x3)unity_WorldToObject, _SunDir.xyz));

                float2 span = Ball(eye, dir, R + 9000);
                span.x = max(span.x, 0);
                if (span.x >= span.y) return 0;
                float2 sea = Ball(eye, dir, R);
                if (sea.x < sea.y && sea.x > 0) span.y = min(span.y, sea.x);
                bool grounded = sea.x < sea.y && sea.x > 0;

                float2 uv = i.screen.xy / i.screen.w;
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0)));
                float3 ray = mul((float3x3)unity_ObjectToWorld, dir) / R;
                float ahead = dot(ray, -UNITY_MATRIX_V[2].xyz);
                bool solid = _UseDepth > 0.5 && depth < _ProjectionParams.z * 0.99;
                if (solid) grounded = true;
                if (solid) span.y = min(span.y, depth / ahead);

                float jitter = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                float t = span.x, through = 1;
                float3 sum = 0;
                float day = smoothstep(-0.05, 0.1, dot(normalize(eye + dir * t), sun));
                bool first = true, landed = false;
                bool deepBefore = false;
                float last = 0, lastBehind = 1e9;
                // Внутри тучи солнца нет, но игра светит им на землю и аппарат по-прежнему: гасится всё, что видно сквозь газ.
                Spot here = At(eye, 0, 1);
                // В рваном хвосте темно не так, как во лбу.
                float dark = smoothstep(0, 70, here.d) * (1 - 0.55 * here.tail);
                float veil = 1 - 0.85 * dark * _Fade;

                [loop] for (int k = 0; k < STEPS; k++)
                {
                    if (t >= span.y) { landed = grounded; break; }
                    float3 p = eye + dir * t;
                    // Глубоко в туче форму мелкий узор уже не меняет.
                    Spot s = At(p, t, deepBefore ? 0 : t < 7000 ? 2 : t < 90000 ? 1 : 0);
                    deepBefore = s.d > 150;
                    if (_UseDepth < 0.5 && s.h < 0) { landed = true; break; }
                    // Нить молнии - на цилиндре чуть позади края: выступы тучи её закрывают, в выемках она видна целиком.
                    float place = s.behind - 2400 * (0.35 - s.huge) - 170;
                    if (k > 0 && place * lastBehind < 0 && t < 60000)
                    {
                        float cross = lerp(last, t, lastBehind / (lastBehind - place));
                        float3 c = eye + dir * cross;
                        Spot q = At(c, 1e6, 0);
                        // Только на фоне тучи: над её верхом нить висела бы в пустом небе.
                        float back = At(eye + dir * (cross + 700), t, 0).d;
                        sum += through * _Fade * float3(0.75, 0.78, 1.0) * Flash(q, cross).y * 1.6 * smoothstep(-20, 60, back);
                    }
                    float before = last;
                    last = t;
                    lastBehind = place;
                    // Снаружи шаг не длиннее 120 м: с орбиты более длинный перескакивал через тучу целиком.
                    float least = max(3, min(t * 0.005, s.d <= 0 ? 120 : 260));
                    // Камера внутри: видно на сотню-другую метров, и равный шаг в 3 м тратил на них весь запас.
                    if (dark > 0 && s.d > 0) least = max(least, 2 + t * 0.09);
                    if (s.d <= 0)
                    {
                        t += max(-s.d * 0.55, least);
                        continue;
                    }
                    // Издали шаг в сотню метров проскакивал верх на разную глубину, и на туче были видны террасы: вход уточняется.
                    [branch] if (first && k > 0 && t > 8000)
                    {
                        float outside = before, inside = t;
                        for (int j = 0; j < 5; j++)
                        {
                            float middle = (outside + inside) * 0.5;
                            if (At(eye + dir * middle, middle, middle < 90000 ? 1 : 0).d > 0) inside = middle; else outside = middle;
                        }
                        // Чуть глубже самого края: там плотность уже полная, а солнце ещё достаёт.
                        t = inside + 20;
                        p = eye + dir * t;
                        s = At(p, t, t < 90000 ? 1 : 0);
                    }
                    float go = least * (first ? jitter + 0.3 : 1);
                    first = false;
                    // В редком хвосте шаг длиннее во столько же раз: иначе шаги кончаются раньше, чем туча становится
                    // непрозрачной.
                    go = min(go / s.thin, max(go, 260));
                    float soft = 14;
                    float a = 1 - exp(-saturate(s.d / soft) * go * s.thin / (t < 260 ? lerp(34, 75, saturate(s.d / 90)) : 34) * _Fade);

                    // Свет: насколько глубоко в туче точки на пути к солнцу. Мелочи там не нужны.
                    float light = 0;
                    // Глубже 120 м света почти нет, а две пробы - самое дорогое в цикле.
                    [branch] if (s.d < 120 && dark < 0.9)
                    {
                        float up1 = At(p + sun * 45, t, t < 20000 ? 1 : 0).d, up2 = At(p + sun * 260, t, 0).d;
                        light = day * exp(-max(up1, 0) / 38) * (0.35 + 0.65 * exp(-max(up2, 0) / 120));
                    }
                    // Щели между клубами темнее самих клубов.
                    float fold = (0.55 + 0.45 * s.huge) * (0.35 + 0.65 * s.mid) * (0.55 + 0.45 * s.fine);
                    float sky = day * exp(-max(s.d, 0) / 45) * (0.35 + 0.65 * saturate(s.h / 700));

                    // Пепельные клубы (2026-12-29): чёрная гладкая туча сверху читалась резиной. Светлеют только верхушки:
                    // снизу это по-прежнему чёрный занавес с жаром.
                    float lump = saturate(0.5 + 1.6 * (s.huge - 0.5) + 0.8 * (s.big - 0.5));
                    float3 dust = lerp(float3(0.165, 0.145, 0.135), float3(0.50, 0.42, 0.35), max(smoothstep(250, 750, s.h) * lump, 0.55 * s.tail));
                    float3 color = dust * fold * (light * 1.9 + sky * float3(0.55, 0.47, 0.34));

                    // Тлеющий низ: ярче всего в щелях, у самой земли сплошной.
                    float lowness = exp(-max(s.h, 0) / 95);
                    float crack = pow(1 - s.mid, 2.4) * (1.1 - 0.7 * s.fine);
                    float ember = lowness * (crack * 2.0 + 0.45 * exp(-max(s.h, 0) / 22));
                    // Живой огонь только у края: дальше туча остывает.
                    ember *= lerp(0.25, 1, exp(-max(s.behind, 0) / 5000));
                    color += Hot(saturate(ember)) * ember * 1.5;
                    // Глубоко внутри солнца нет, остаётся багровый свет от земли и раскалённого газа.
                    float deep = saturate(s.d / 90);
                    color += float3(0.20, 0.018, 0.004) * deep * (0.25 + 0.75 * s.big * s.mid) * (0.4 + 0.6 * exp(-max(s.h, 0) / 300));

                    // Изнутри: летящие мимо раскалённые хлопья и струи, иначе вокруг ровная темнота.
                    if (t < 260 && deep > 0.1)
                    {
                        float stream = tex3Dlod(_Noise, float4(s.u * TAU * _Front / 70, s.h / 38 + _Clock * 0.11, s.behind / 210 - _Clock * 0.53, 0)).g;
                        float flake = tex3Dlod(_Noise, float4(s.u * TAU * _Front / 11, s.h / 9 + _Clock * 0.4, s.behind / 26 - _Clock * 3.1, 0)).g;
                        // У жерла струи и хлопья тоже по месту: по кругу они вытянулись бы в лучи.
                        float axis = Axis(atan2(length(p.xz), p.y) * R);
                        if (axis > 0)
                        {
                            stream = lerp(stream, tex3Dlod(_Noise, float4(float3(p.x / 70, s.h / 38 + _Clock * 0.11, p.z / 70), 0)).g, axis);
                            flake = lerp(flake, tex3Dlod(_Noise, float4(float3(p.x / 11, s.h / 9 + _Clock * 0.4, p.z / 11), 0)).g, axis);
                        }
                        color += deep * (float3(0.60, 0.065, 0.008) * pow(saturate((stream - 0.42) / 0.36), 2)
                            + float3(1.0, 0.32, 0.05) * smoothstep(0.70, 0.82, flake) * 1.6);
                    }

                    float2 bolt = Flash(s, t);
                    color += float3(0.55, 0.60, 1.0) * bolt.x * (0.2 + 0.8 * s.mid) * (0.4 + 0.6 * s.fine) * 1.7 * exp(-max(s.d - 40, 0) / 200);

                    sum += through * a * color;
                    through *= 1 - a;
                    if (through < 0.01) break;
                    t += go;
                }
                // Отсвет на земле перед краем: туча освещает её раньше, чем накроет.
                if (landed && through > 0.05)
                {
                    float3 p = eye + dir * min(t, span.y);
                    float gap = WallAlong(atan2(length(p.xz), p.y) * R, atan2(p.x, p.z)) - _Front;
                    float n = Puff(atan2(p.x, p.z) / TAU, 0, -gap, 5, 1);
                    // 2026-12-28: в игре небо проходило за твёрдое, и отсвет ложился на выход луча из оболочки: над горизонтом
                    // висела красная дуга, росшая вместе с краем. Поэтому он только там, где точка и правда у земли.
                    float ground = 1 - smoothstep(500, 1200, length(p) - R - Ground(p));
                    if (gap > -900) sum += through * _Fade * float3(0.75, 0.13, 0.015) * (0.3 + 0.7 * n) * exp(-max(gap + 300, 0) / max(330, t * 0.004))
                        * 0.42 * smoothstep(0, 0.3, 1 - _Front / RANGE) * ground;
                }
                sum = sum / (1 + max(0, max(sum.r, max(sum.g, sum.b)) - 0.75));
                // Дрожь в пол-уровня: в темноте внутри тучи были видны ступени цвета.
                sum += (jitter - 0.5) / 255 * (1 - through);
                return float4(sum, 1 - through * veil);
            }
            ENDCG
        }
    }
    Fallback Off
}
