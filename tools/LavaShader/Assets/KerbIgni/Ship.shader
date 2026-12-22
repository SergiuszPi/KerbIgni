// Корпус разбившегося звездолёта: весь вид считается в шейдере по метрам развёртки (uv) и по месту в осях корабля,
// без картинок-текстур. Вид материала - color.r * 16, доля оголённого металла у рваного края - color.g.
Shader "KerbIgni/Ship"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "DisableBatching" = "True" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma target 4.0

        struct Input
        {
            float2 meters;
            float4 color : COLOR;
            float3 local;
            float3 localNormal;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.local = v.vertex.xyz;
            o.localNormal = v.normal;
            o.meters = v.texcoord.xy;
        }

        float hash(float3 p)
        {
            p = frac(p * 0.3183099 + float3(0.11, 0.17, 0.23));
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float noise(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x),
                             lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x),
                             lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
        }

        float fbm(float3 p)
        {
            return noise(p) * 0.55 + noise(p * 2.13) * 0.3 + noise(p * 4.71) * 0.15;
        }

        // Высота поверхности листа по метрам развёртки: швы, заклёпки, вмятины, оспины.
        float height(float2 m, float seams)
        {
            float2 cell = float2(2.4, 1.35);
            float2 q = m / cell;
            q.x += step(1, fmod(abs(floor(q.y)), 2)) * 0.5;
            float2 d = (0.5 - abs(frac(q) - 0.5)) * cell;
            float edge = min(d.x, d.y);
            float h = -0.05 * (1 - smoothstep(0.018, 0.07, edge)) * seams;
            float along = d.x < d.y ? m.y : m.x;
            float rivet = length(float2(edge - 0.11, (frac(along / 0.22) - 0.5) * 0.22));
            h += 0.018 * (1 - smoothstep(0.02, 0.042, rivet)) * seams;
            h += (noise(float3(m * 0.9, 3)) - 0.5) * 0.05;
            float pit = noise(float3(m * 7, 9));
            h -= 0.007 * smoothstep(0.76, 0.93, pit);
            return h;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int kind = (int)(IN.color.r * 16 + 0.5);
            float2 m = IN.meters;
            float3 p = IN.local;
            float3 n = normalize(IN.localNormal);

            float big = fbm(p * 0.16);
            float mid = fbm(p * 0.75 + 11);
            float fine = fbm(p * 5.5);
            // Рваные края дыр.
            clip(1 + (fbm(p * 1.7 + 5) - 0.5) * 0.22 + (fine - 0.5) * 0.08 - IN.color.b * 2);
            // Потёки и царапины вытянуты вдоль корабля.
            float scratch = smoothstep(0.78, 0.92, noise(float3(p.x * 9, p.y * 9, p.z * 0.7)));
            float drip = smoothstep(0.5, 0.8, noise(float3(p.x * 2.2, p.y * 0.25, p.z * 2.2))) * saturate(1 - abs(n.y));

            float3 color = float3(0.30, 0.31, 0.33);
            float metal = 0.55, smooth = 0.42, seams = 1, crust = 1, glow = 0;
            float3 emission = 0;

            if (kind == 1) { color = float3(0.11, 0.105, 0.105); metal = 0.5; smooth = 0.3; seams = 0.35; }
            else if (kind == 2) { color = float3(0.42, 0.23, 0.12); metal = 0.75; smooth = 0.5; seams = 0.5; crust = 0.45; }
            else if (kind == 4) { color = float3(0.20, 0.165, 0.125); metal = 0; smooth = 0.05; seams = 0; crust = 0.0; }
            else if (kind == 5) { color = float3(0.20, 0.20, 0.21); metal = 0.5; smooth = 0.3; }
            else if (kind == 8) { color = float3(0.52, 0.50, 0.46); metal = 0.15; smooth = 0.3; seams = 0.8; }

            // Разнотон листов: соседние куски прокалены и вытерты по-разному.
            float2 sheet = floor(m / float2(2.4, 1.35));
            float tone = hash(float3(sheet, kind));
            if (kind == 0) color = lerp(color, float3(0.19, 0.16, 0.17), smoothstep(0.55, 0.9, tone));
            if (kind == 0) color = lerp(color, float3(0.43, 0.42, 0.40), smoothstep(0.82, 0.95, hash(float3(sheet.yx, 5))));
            color *= 0.72 + 0.56 * mid;
            // Тёмная сульфидная плёнка пятнами вместо ржавчины.
            float film = smoothstep(0.50, 0.66, fbm(p * 0.42 + 31) + (fine - 0.5) * 0.25);
            color = lerp(color, float3(0.075, 0.062, 0.062), film * 0.85 * crust);
            smooth = lerp(smooth, 0.55, film * 0.5);
            color = lerp(color, color * 0.45, drip * 0.8);
            color += scratch * 0.14 * step(0.3, metal);

            // Налёт серы: с наветренной стороны (+x), сверху в швах и пятнами; край рыхлый.
            float amount = big * 0.75 + mid * 0.35 + (fine - 0.5) * 0.35 + saturate(n.x) * 0.10 + saturate(n.y) * 0.05;
            float sulfur = smoothstep(0.70, 0.77, amount) * crust;
            float halo = smoothstep(0.64, 0.72, amount) * crust * (1 - sulfur);
            color = lerp(color, float3(0.33, 0.20, 0.07), halo * 0.7);
            float3 yellow = lerp(float3(0.46, 0.34, 0.07), float3(0.66, 0.56, 0.23), smoothstep(0.35, 0.75, fine));
            color = lerp(color, yellow, sulfur);
            metal *= 1 - sulfur;
            smooth = lerp(smooth, 0.12, sulfur);

            // Пепел: на всём, что смотрит вверх, и по низу корпуса. Высота - над землёй, она ниже нуля модели на
            // ShipModel.Lift = 3 м: без поправки всё лежащее на земле стало бы сплошь серым.
            float ash = saturate(smoothstep(0.55, 0.95, n.y) * smoothstep(0.35, 0.65, mid) * 0.8
                                 + saturate((2.6 - (p.y + 3) + (mid - 0.5) * 3) / 2.2));
            if (kind == 4) ash = 0;
            color = lerp(color, float3(0.21, 0.175, 0.13) * (0.8 + 0.4 * fine), ash);
            metal *= 1 - ash;
            smooth = lerp(smooth, 0.05, ash);

            // Свежий излом: светлый металл по рваному краю.
            float torn = smoothstep(0.45, 0.95, IN.color.g + (fine - 0.5) * 0.8);
            color = lerp(color, float3(0.55, 0.54, 0.52), torn * 0.75);
            metal = lerp(metal, 0.8, torn);

            if (kind == 4)
            {
                color *= 0.75 + 0.5 * noise(p * 14);
                color = lerp(color, float3(0.36, 0.27, 0.11), smoothstep(0.6, 0.75, fbm(p * 0.12 + 3) + (fine - 0.5) * 0.3) * 0.7);
            }

            if (kind == 3 || kind == 7)
            {
                float3 hue = kind == 3 ? float3(0.25, 0.85, 1.0) : float3(1.0, 0.72, 0.30);
                float flicker = 0.75 + 0.25 * sin(_Time.y * 1.7 + p.z * 1.3 + p.x * 2);
                emission = hue * flicker * (0.65 + 0.7 * fine);
                color = hue * 0.15;
                seams = 0;
            }

            const float e = 0.012;
            float h = height(m, seams);
            float du = (height(m + float2(e, 0), seams) - h) / e;
            float dv = (height(m + float2(0, e), seams) - h) / e;
            float bump = kind == 4 ? 0 : 1;
            o.Normal = normalize(float3(-du * bump, -dv * bump, 1));
            // Грязь в швах.
            color *= max(0.3, 1 + min(h, 0) * 11 * bump);

            o.Albedo = saturate(color);
            o.Metallic = metal;
            o.Smoothness = smooth;
            o.Emission = emission;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
