// Столб извержения над главным вулканом Игни (2026-12-23, этап 13): объём, а не картинка на плоскости, поэтому форма
// одна и та же с орбиты, из центра слежения и вблизи. Луч идёт сквозь оболочку, плотность считается формулой.
// Оси объекта: начало в центре планеты, единица - её радиус, y смотрит в кратер. Поэтому один шейдер годится и
// для масштабируемого вида, и для обычного: разница только в положении и размере объекта. Вид «сернистый зонт» выбран
// автором из трёх; отвергнуты пепельный гриб и огненная ива.
Shader "KerbIgni/Plume"
{
    Properties
    {
        _Noise ("Шум", 3D) = "gray" {}
        _Strength ("Сила сезона 0-1", Range(0, 1)) = 1
        _Clock ("Время, с", Float) = 0
        _Fade ("Доля версии при переходе", Range(0, 1)) = 1
        _UseDepth ("Есть ли у камеры карта глубины", Float) = 0
        _Height ("Высота, доля радиуса", Float) = 0.2222
        _Base ("Кратер над уровнем моря, доля радиуса", Float) = 0.0361
        _SunDir ("На солнце, в мире", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            // Рисуются задние грани без проверки глубины: иначе столб пропадал бы, когда камера влетает в оболочку.
            ZTest Always
            Cull Front

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"

            #define STEPS 72

            sampler3D _Noise;
            sampler2D _CameraDepthTexture;
            float _Strength, _Clock, _Fade, _UseDepth, _Height, _Base;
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

            // Вход и выход луча из шара; x > y - мимо.
            float2 Ball(float3 o, float3 d, float3 c, float radius)
            {
                float3 q = o - c;
                float b = dot(q, d);
                // Через перпендикуляр, а не b*b - c: издалека разность больших чисел теряла знаки.
                float3 side = q - b * d;
                float k = radius * radius - dot(side, side);
                if (k < 0) return float2(1, -1);
                k = sqrt(k);
                return float2(-b - k, -b + k);
            }

            float3 Hot(float t)
            {
                float3 c = lerp(float3(0.30, 0.02, 0.0), float3(1.0, 0.20, 0.01), saturate(t * 2));
                c = lerp(c, float3(1.0, 0.50, 0.06), saturate(t * 2 - 0.8));
                return lerp(c, float3(1.0, 0.85, 0.45), saturate(t * 3 - 2.1));
            }

            // Точка в мерах столба: r - расстояние от оси по земле, h - высота над кратером, обе в долях высоты
            // столба; a - направление от оси.
            void Place(float3 p, float tall, out float r, out float h, out float2 a)
            {
                float flat = length(p.xz);
                a = flat > 1e-6 ? p.xz / flat : float2(1, 0);
                r = atan2(flat, p.y) / tall;
                h = (length(p) - 1 - _Base) / tall;
            }

            // Форма без мелочей: x - плотность, y - жар, z - координата вдоль течения (для движения узора),
            // w - доля газа: 1 - сернистый газ, 0 - пепел.
            float4 Shape(float r, float h, float2 a)
            {
                float4 s = 0;
                if (h < -0.16 || h > 1.15) return s;
                float up = max(h, 0);

                // Зонт, как у вулканов Ио: частицы летят по дугам и сгущаются у верхней границы.
                float q = sqrt(pow(r / 1.45, 2) + pow(up, 1.7));
                float below = saturate(1 - q);
                float shell = exp(-pow(below / 0.075, 2)) * step(q, 1) + exp(-pow((q - 1) / 0.02, 2)) * step(1, q);
                float inner = step(q, 1) * 0.10 * (1 - 0.6 * up);
                // Занавес тает к земле, но не пропадает.
                float veil = lerp(0.06, 1, smoothstep(0.0, 0.5, up));
                float w = 0.055 + 0.13 * up * up;
                float core = exp(-pow(r / w, 2)) * (1 - smoothstep(0.75, 1.0, up)) * lerp(5, 1.3, saturate(up * 1.8));
                s.x = (shell * 1.25 + inner) * veil + core;
                s.y = core * exp(-up * 5.0) * 0.9;
                s.z = -0.9 * atan2(up, r / 1.45 + 0.02);
                s.w = saturate(1 - core * 0.35);
                // Ниже кратера только в самом жерле: склоны вулкана закрывают остальное.
                s.x *= smoothstep(-0.15, -0.02, h);
                return s;
            }

            // Пряди вдоль дуг: по кругу узор мелкий, вдоль течения вытянут. Скорости кратны 0,0001: плагин возвращает часы
            // к нулю каждые 10 000 с, и узор при этом не прыгает.
            float Detail(float r, float h, float2 a, float along)
            {
                float t = _Clock;
                float n = tex3Dlod(_Noise, float4(a * 1.1, along * 0.45 - t * 0.0011, 0)).r;
                float m = tex3Dlod(_Noise, float4(a * 2.7 + 0.31, along * 0.9 - t * 0.0016, 0)).r;
                float c = tex3Dlod(_Noise, float4(a.x * r * 0.9, h * 0.9 - t * 0.0009, a.y * r * 0.9, 0)).g;
                // У самой оси направления сходятся в точку, и пряди рисовали тёмный шов: там узор берётся по месту.
                float web = lerp(c, n * 0.5 + m * 0.35 + c * 0.15, smoothstep(0.05, 0.35, r));
                // Ствол у оси сплошной: узор рвал его на отдельные капли.
                return lerp(0.75 + 0.5 * c, 0.12 + 2.1 * smoothstep(0.34, 0.68, web), smoothstep(0.04, 0.22, r));
            }

            float4 Density(float3 p, float tall, out float r, out float h)
            {
                float2 a;
                Place(p, tall, r, h, a);
                float4 s = Shape(r, h, a);
                if (s.x < 0.01) return 0;
                s.x *= Detail(r, h, a, s.z);
                return s;
            }

            // Рельеф вулкана над уровнем моря, доля радиуса планеты; числа - tools/MapGen/Params.cs и Program.cs.
            float Volcano(float3 p)
            {
                float away = atan2(length(p.xz), p.y) * 180000;
                float cone = pow(saturate(1 - (away - 9000) / 61000), 1.6);
                float rim = 7500 - 1300 * (1 - smoothstep(0.55, 1.0, away / 9000));
                return (away < 9000 ? rim : 7500 * cone) / 180000;
            }

            // Сколько света доходит: тень планеты и сам столб между точкой и солнцем.
            float Lit(float3 p, float3 sun, float tall, float power)
            {
                float b = dot(p, sun);
                float side = length(p - b * sun);
                float day = b > 0 ? 1 : smoothstep(0.995, 1.01, side);
                if (day <= 0) return 0;
                float depth = 0;
                float reach = 0.05;
                for (int i = 0; i < 4; i++)
                {
                    float r, h;
                    float2 a;
                    Place(p + sun * tall * reach, tall, r, h, a);
                    depth += Shape(r, h, a).x * reach * 0.8;
                    reach *= 1.9;
                }
                // Второе слагаемое - свет, рассеянный внутри: без него низ зонта был чёрным провалом.
                return day * max(exp(-depth * power), 0.30 * exp(-depth * power * 0.12));
            }

            float4 frag(v2f i) : SV_Target
            {
                if (_Strength * _Fade <= 0.001) return 0;
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                float3 dir = normalize(i.local - eye);
                float3 sun = normalize(mul((float3x3)unity_WorldToObject, _SunDir.xyz));
                // Слабый сезон - столб ниже и прозрачнее.
                float tall = _Height * lerp(0.35, 1, _Strength);
                float power = lerp(0.35, 1, _Strength) * smoothstep(0, 0.2, _Strength);

                float2 span = Ball(eye, dir, float3(0, 1, 0), tall * 1.62 + _Base);
                float2 top = Ball(eye, dir, 0, 1 + _Base + tall * 1.15);
                span = float2(max(max(span.x, top.x), 0), min(span.y, top.y));
                if (span.x >= span.y) return 0;
                float2 ground = Ball(eye, dir, 0, 1);
                if (ground.x < ground.y && ground.x > 0) span.y = min(span.y, ground.x);

                float2 uv = i.screen.xy / i.screen.w;
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0)));
                float3 ray = mul((float3x3)unity_ObjectToWorld, dir);
                float ahead = dot(ray, -UNITY_MATRIX_V[2].xyz);
                if (_UseDepth > 0.5 && depth < _ProjectionParams.z * 0.99) span.y = min(span.y, depth / ahead);
                if (span.x >= span.y) return 0;

                // Сдвиг начала у каждой точки экрана: без него видны слои шагов.
                float jitter = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                float stride = (span.y - span.x) / STEPS;
                float at = span.x + stride * jitter;
                float through = 1;
                float3 sum = 0;
                // Рассеяние вперёд: против солнца газ и пепел светятся по краю.
                float mu = dot(dir, sun);
                float forward = 0.75 + 0.25 * mu * mu + 0.9 * pow(saturate(mu), 6);
                const float thick = 1.5;

                [loop] for (int k = 0; k < STEPS; k++)
                {
                    float r, h;
                    float3 p = eye + dir * at;
                    at += stride;
                    // Без карты глубины (вид с орбиты) склон вулкана закрывает основание сам.
                    if (_UseDepth < 0.5 && length(p) - 1 < Volcano(p)) break;
                    float4 s = Density(p, tall, r, h);
                    if (s.x < 0.004) continue;
                    // Доля версии умножает плотность, а не прозрачность: тогда две версии друг за другом закрывают фон ровно так
                    // же, как одна целая, и на переходе нет ни скачка, ни провала яркости.
                    float amount = s.x * thick * power * _Fade * stride / tall;
                    float a = 1 - exp(-amount);
                    float light = Lit(p, sun, tall, thick * power * 0.35);

                    float3 gas = lerp(float3(0.86, 0.80, 0.55), float3(0.66, 0.78, 0.95), smoothstep(0.45, 1.0, h));
                    float3 ash = float3(0.62, 0.50, 0.32);
                    // Жёлтая земля под столбом подсвечивает его снизу.
                    float3 bounce = float3(0.15, 0.12, 0.05) * saturate(dot(p, sun)) * exp(-max(h, 0) * 0.8);
                    float3 color = lerp(ash, gas, s.w) * (light * forward * 1.5 + bounce + 0.02);
                    // Отсвет лавы снизу на пепле и газе.
                    float lava = exp(-(r * r + h * h) / 0.055);
                    color += float3(1.0, 0.28, 0.04) * lava * 0.55 * power;
                    float heat = saturate(s.y);
                    color += Hot(heat) * heat * 2.6 * power;

                    sum += through * a * color;
                    through *= 1 - a;
                    if (through < 0.01) break;
                }
                float alpha = 1 - through;
                // Мягкий предел яркости: в обычном режиме камеры всё выше единицы срезалось бы в плоское пятно.
                sum = sum / (1 + max(0, max(sum.r, max(sum.g, sum.b)) - 0.75));
                return float4(sum, alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
