using System.Collections.Generic;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Сетки для россыпей по земле (2026-12-17): камень, валун, галька, слоистая базальтовая плита, куст серных
    /// кристаллов и высокий шпиль. Всё строится кодом из одних UnityEngine, поэтому тот же файл копируется в проект
    /// шейдера (tools/LavaShader) и рисуется там на предпросмотре. Цвет вершины: rgb - цвет породы, a - доля
    /// собственного света (кончики кристаллов). Камни гладкие, с бугристой поверхностью (шум по вершинам), кристаллы и
    /// плиты гранёные. Было (2026-12-17): камни из нескольких граней и жилы лавы лентами по плитам - автор: жилы
    /// выглядели мазнёй кисточкой, камни - низкополигональными.
    /// </summary>
    internal static class ScatterMeshes
    {
        private static readonly Color Basalt = new Color(0.075f, 0.068f, 0.064f, 0);
        private static readonly Color BasaltLight = new Color(0.17f, 0.150f, 0.130f, 0);
        private static readonly Color CrystalBase = new Color(0.50f, 0.36f, 0.06f, 0.05f);
        private static readonly Color CrystalTip = new Color(0.95f, 0.82f, 0.22f, 0.22f);
        private static readonly Color PaleBase = new Color(0.46f, 0.40f, 0.14f, 0.04f);
        private static readonly Color PaleTip = new Color(0.92f, 0.88f, 0.55f, 0.18f);

        // Два оттенка породы: серо-чёрный базальт и тёплая бурая порода с примесью железа.
        private static void Palette(int variant, out Color dark, out Color light)
        {
            if (variant == 0)
            {
                dark = Basalt;
                light = BasaltLight;
            }
            else
            {
                dark = new Color(0.115f, 0.075f, 0.055f, 0);
                light = new Color(0.27f, 0.18f, 0.12f, 0);
            }
        }

        /// <summary>Небольшой камень: гладкая бугристая глыба радиусом около 1, низ плоский и уходит под землю.</summary>
        public static Mesh Rock(int variant)
        {
            var random = new System.Random(900 + variant * 37);
            var b = new Builder();
            Palette(variant, out Color dark, out Color light);
            Lump(b, random, Vector3.zero, 1, 1, 0.34f, dark, light, 11 + variant);
            return b.ToMesh("KerbIgniScatterRock" + variant);
        }

        /// <summary>Валун: то же, но частая сетка (320 граней) и более резкая лепка.</summary>
        public static Mesh Boulder(int variant)
        {
            var random = new System.Random(1700 + variant * 61);
            var b = new Builder();
            Palette(variant, out Color dark, out Color light);
            Lump(b, random, Vector3.zero, 1, 2, 0.42f, dark, light, 31 + variant);
            return b.ToMesh("KerbIgniScatterBoulder" + variant);
        }

        /// <summary>
        /// Галька из 20 граней. fine - пятно в круге радиусом около 1 (14 камешков по 3-7 см), иначе один камешек
        /// радиусом 1.
        /// </summary>
        public static Mesh Gravel(int variant, bool fine)
        {
            var random = new System.Random((fine ? 4400 : 3300) + variant * 43);
            var b = new Builder();
            Palette(variant, out Color dark, out Color light);
            // Крупная галька - один камешек радиусом 1: по местам пятна его расставляет ScatterField (2026-12-17).
            if (!fine)
            {
                Lump(b, random, Vector3.zero, 1, 0, 0.35f, dark, light, variant * 7);
                return b.ToMesh("KerbIgniScatterGravel" + variant);
            }
            int count = 14;
            for (int i = 0; i < count; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2;
                float d = 0.95f * Mathf.Sqrt((float)random.NextDouble());
                float r = 0.03f + 0.04f * (float)random.NextDouble();
                Lump(b, random, new Vector3(Mathf.Cos(a) * d, r * 0.15f, Mathf.Sin(a) * d), r, 0, 0.35f, dark, light,
                    i + variant * 7);
            }
            return b.ToMesh("KerbIgniScatterGravelFine" + variant);
        }

        /// <summary>
        /// Слоистая плита: нижняя широкая плита радиусом 1 и толщиной около 0,4, на ней одна-две поменьше, сдвинутые
        /// и повёрнутые, как слои базальта на Мохо.
        /// </summary>
        public static Mesh Slab(int variant)
        {
            var random = new System.Random(5100 + variant * 53);
            var b = new Builder();
            Palette(variant, out Color dark, out Color light);
            Plate(b, random, new Vector3(0, 0, 0), 1, 0.4f, 11, 0.08f, dark, light);
            float y = 0.2f;
            int layers = 1 + random.Next(2);
            for (int i = 0; i < layers; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2;
                float radius = (i == 0 ? 0.62f : 0.4f) * (0.85f + 0.3f * (float)random.NextDouble());
                float shift = 0.28f * (float)random.NextDouble();
                float thickness = 0.16f + 0.08f * (float)random.NextDouble();
                Plate(b, random, new Vector3(Mathf.Cos(angle) * shift, y + thickness * 0.5f - 0.01f, Mathf.Sin(angle) * shift),
                    radius, thickness, 9, 0.06f, dark, light);
                y += thickness - 0.02f;
            }
            return b.ToMesh("KerbIgniScatterSlab" + variant);
        }

        /// <summary>Куст серных кристаллов: шестигранные столбики с острыми концами, веером, высотой до 1.</summary>
        public static Mesh Cluster(int variant, int crystals = 10)
        {
            var random = new System.Random(7300 + variant * 71);
            var b = new Builder();
            Color baseColor = variant == 0 ? CrystalBase : PaleBase, tipColor = variant == 0 ? CrystalTip : PaleTip;
            random.Next(4); // раньше число кристаллов брали отсюда; вызов остаётся, чтобы формы остальных не сдвинулись
            int count = Mathf.Max(1, crystals);
            for (int i = 0; i < count; i++)
            {
                float tall = i == 0 ? 1 : 0.35f + 0.45f * (float)random.NextDouble();
                float lean = i == 0 ? 0.08f * (float)random.NextDouble() : 0.25f + 0.45f * (float)random.NextDouble();
                float around = i / (float)count * Mathf.PI * 2 + 0.5f * (float)random.NextDouble();
                Vector3 axis = new Vector3(Mathf.Sin(lean) * Mathf.Cos(around), Mathf.Cos(lean), Mathf.Sin(lean) * Mathf.Sin(around));
                float spread = i == 0 ? 0 : 0.10f + 0.08f * (float)random.NextDouble();
                Vector3 root = new Vector3(Mathf.Cos(around) * spread, -0.25f, Mathf.Sin(around) * spread);
                Crystal(random, b, root, axis, tall + 0.25f, 0.075f + 0.045f * tall, baseColor, tipColor, 0.35f);
            }
            return b.ToMesh("KerbIgniScatterCluster" + variant);
        }

        /// <summary>Высокий шпиль: один толстый кристалл высотой около 4 и два спутника, как столбы на Мохо.</summary>
        public static Mesh Spire(int variant, int crystals = 5)
        {
            var random = new System.Random(8800 + variant * 29);
            var b = new Builder();
            Color baseColor = variant == 0 ? PaleBase : CrystalBase, tipColor = variant == 0 ? PaleTip : CrystalTip;
            Crystal(random, b, new Vector3(0, -0.6f, 0), Vector3.up, 4.2f, 0.38f, baseColor, tipColor, 1.1f);
            int companions = Mathf.Max(0, crystals - 1);
            for (int i = 0; i < companions; i++)
            {
                float around = (i + (float)random.NextDouble()) * Mathf.PI * 2 / companions;
                float lean = 0.18f + 0.2f * (float)random.NextDouble();
                Vector3 axis = new Vector3(Mathf.Sin(lean) * Mathf.Cos(around), Mathf.Cos(lean), Mathf.Sin(lean) * Mathf.Sin(around));
                Crystal(random, b, new Vector3(Mathf.Cos(around) * 0.45f, -0.6f, Mathf.Sin(around) * 0.45f), axis,
                    1.6f + 1.4f * (float)random.NextDouble(), 0.24f, baseColor, tipColor, 0.7f);
            }
            return b.ToMesh("KerbIgniScatterSpire" + variant);
        }

        // Шестигранный столбик: от корня по оси на length, к верху чуть сужается, потом острый конец.
        private static void Crystal(System.Random random, Builder b, Vector3 root, Vector3 axis, float length, float radius,
            Color baseColor, Color tipColor, float tipLength)
        {
            axis.Normalize();
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 forward = Vector3.Cross(axis, side);
            const int n = 6;
            var low = new Vector3[n];
            var high = new Vector3[n];
            float turn = (float)random.NextDouble() * Mathf.PI;
            Vector3 topCenter = root + axis * length;
            for (int i = 0; i < n; i++)
            {
                float a = turn + i / (float)n * Mathf.PI * 2;
                Vector3 round = side * Mathf.Cos(a) + forward * Mathf.Sin(a);
                low[i] = root + round * radius;
                high[i] = topCenter + round * radius * 0.86f;
            }
            Vector3 apex = topCenter + axis * tipLength * radius * 3 + (side * 0.1f - forward * 0.05f) * radius;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 outward = (low[i] + low[j]) * 0.5f - root;
                Color shade = Color.Lerp(baseColor, tipColor, 0.15f * (float)random.NextDouble());
                b.Tri(low[i], high[i], low[j], outward, baseColor, shade, baseColor);
                b.Tri(low[j], high[i], high[j], outward, baseColor, shade, shade);
                Vector3 tipOutward = (high[i] + high[j]) * 0.5f - topCenter + axis * 0.5f * radius;
                b.Tri(high[i], apex, high[j], tipOutward, shade, tipColor, shade);
            }
        }

        // Гладкая бугристая глыба: икосаэдр, поделённый subdiv раз, вершины сдвинуты шумом; низ срезан, чтобы камень
        // стоял плоским основанием в земле. Цвет: пятнами по шуму, светлее кверху и темнее у земли.
        private static void Lump(Builder b, System.Random random, Vector3 center, float r, int subdiv, float amp, Color dark,
            Color light, int seed)
        {
            Vector3[] dirs = Icosphere(subdiv, out int[] triangles);
            Vector3 stretch = new Vector3(0.85f + 0.3f * (float)random.NextDouble(), 0.7f + 0.25f * (float)random.NextDouble(),
                0.85f + 0.3f * (float)random.NextDouble());
            float turn = (float)random.NextDouble() * 10;
            var vertices = new Vector3[dirs.Length];
            var colors = new Color[dirs.Length];
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 d = dirs[i];
                float bump = Fbm(d * 1.9f + new Vector3(turn, turn * 0.7f, turn * 1.3f), seed);
                float rr = r * (1 + amp * (bump - 0.5f) * 2);
                var p = new Vector3(d.x * stretch.x, d.y * stretch.y, d.z * stretch.z) * rr;
                p.y = Mathf.Max(p.y, -0.32f * r);
                vertices[i] = center + p;
                float patch = Fbm(d * 3.3f + new Vector3(7, turn, 3), seed + 5);
                float tone = Mathf.Clamp01(0.75f * patch + 0.25f * Mathf.Clamp01(d.y));
                Color c = Color.Lerp(dark, light, tone);
                if (p.y < 0.05f * r) c = Color.Lerp(c, dark * 0.6f, Mathf.Clamp01(0.5f - p.y / r * 2));
                c.a = 0;
                colors[i] = c;
            }
            b.AddSmooth(vertices, colors, triangles, center);
        }

        // Икосаэдр с поделёнными гранями: направления вершин на единичной сфере и треугольники.
        private static Vector3[] Icosphere(int subdiv, out int[] triangles)
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int level = 0; level < subdiv; level++)
            {
                var next = new List<int>();
                var middle = new Dictionary<long, int>();
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Middle(v, middle, a, b), bc = Middle(v, middle, b, c), ca = Middle(v, middle, c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = next;
            }
            triangles = f.ToArray();
            return v.ToArray();
        }

        private static int Middle(List<Vector3> v, Dictionary<long, int> cache, int a, int b)
        {
            long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
            if (cache.TryGetValue(key, out int index)) return index;
            v.Add(((v[a] + v[b]) * 0.5f).normalized);
            cache[key] = v.Count - 1;
            return v.Count - 1;
        }

        // Плита: неровный многоугольник радиусом radius и толщиной thickness с фаской по краю и юбкой вниз.
        // Грани плоские; цвет бока полосами, как слои породы.
        private static void Plate(Builder b, System.Random random, Vector3 center, float radius, float thickness, int n,
            float tilt, Color dark, Color light)
        {
            var top = new Vector3[n];
            var edge = new Vector3[n];
            var low = new Vector3[n];
            float slope = (float)random.NextDouble() * tilt;
            float slopeTurn = (float)random.NextDouble() * Mathf.PI * 2;
            float topY = center.y + thickness * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.5f * ((float)random.NextDouble() - 0.5f)) / n * Mathf.PI * 2;
                float r = radius * (0.62f + 0.38f * (float)random.NextDouble());
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                float lean = slope * Mathf.Cos(a - slopeTurn) * radius;
                top[i] = new Vector3(center.x + c * r * 0.9f, topY + lean + 0.05f * ((float)random.NextDouble() - 0.5f) * radius,
                    center.z + s * r * 0.9f);
                edge[i] = new Vector3(center.x + c * r, topY - 0.22f * thickness + lean, center.z + s * r);
                low[i] = new Vector3(center.x + c * r * 1.05f, center.y - thickness * 0.5f - 0.15f, center.z + s * r * 1.05f);
            }
            var middle = new Vector3(center.x, topY + 0.03f * radius, center.z);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Color t = Color.Lerp(dark, light, 0.12f + 0.3f * (float)random.NextDouble());
                b.Tri(middle, top[j], top[i], Vector3.up, t, t, t);
                Color side = Color.Lerp(dark, light, 0.25f + 0.4f * (float)random.NextDouble());
                Vector3 outward = new Vector3(top[i].x + top[j].x - 2 * center.x, 0.5f, top[i].z + top[j].z - 2 * center.z);
                b.Tri(top[i], top[j], edge[i], outward, t, t, side);
                b.Tri(top[j], edge[j], edge[i], outward, t, side, side);
                Vector3 flank = new Vector3(edge[i].x + edge[j].x - 2 * center.x, 0, edge[i].z + edge[j].z - 2 * center.z);
                // Слой пониже темнее: между кромкой и юбкой цвет меняется ступенью.
                Color under = Color.Lerp(dark, side, 0.45f);
                b.Tri(edge[i], edge[j], low[i], flank, side, side, under);
                b.Tri(edge[j], low[j], low[i], flank, side, under, under);
            }
        }

        // Шум значений в трёх измерениях, 0..1, с гладким переходом; seed сдвигает узор.
        private static float Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static float ValueNoise(Vector3 p, int seed)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            fz = fz * fz * (3 - 2 * fz);
            float a = Mathf.Lerp(Mathf.Lerp(Hash(x, y, z, seed), Hash(x + 1, y, z, seed), fx),
                Mathf.Lerp(Hash(x, y + 1, z, seed), Hash(x + 1, y + 1, z, seed), fx), fy);
            float c = Mathf.Lerp(Mathf.Lerp(Hash(x, y, z + 1, seed), Hash(x + 1, y, z + 1, seed), fx),
                Mathf.Lerp(Hash(x, y + 1, z + 1, seed), Hash(x + 1, y + 1, z + 1, seed), fx), fy);
            return Mathf.Lerp(a, c, fz);
        }

        private static float Fbm(Vector3 p, int seed)
        {
            return 0.55f * ValueNoise(p, seed) + 0.3f * ValueNoise(p * 2.1f, seed + 1) + 0.15f * ValueNoise(p * 4.3f, seed + 2);
        }

        /// <summary>Сетка: плоские грани (у каждого треугольника свои вершины) и гладкие куски с общими вершинами.</summary>
        private sealed class Builder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Color> _colors = new List<Color>();
            private readonly List<int> _triangles = new List<int>();

            // Передняя грань в Unity - по часовой стрелке: нормаль Cross(b - a, c - a) смотрит на зрителя.
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color ca, Color cb, Color cc)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0)
                {
                    Vector3 v = b; b = c; c = v;
                    Color k = cb; cb = cc; cc = k;
                }
                int start = _vertices.Count;
                _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
                _colors.Add(ca); _colors.Add(cb); _colors.Add(cc);
                _triangles.Add(start); _triangles.Add(start + 1); _triangles.Add(start + 2);
            }

            /// <summary>Гладкий кусок: вершины общие, нормали сгладятся; грани разворачиваются наружу от center.</summary>
            public void AddSmooth(Vector3[] vertices, Color[] colors, int[] triangles, Vector3 center)
            {
                int start = _vertices.Count;
                _vertices.AddRange(vertices);
                _colors.AddRange(colors);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    Vector3 mid = (vertices[a] + vertices[b] + vertices[c]) / 3 - center;
                    if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), mid) < 0)
                    {
                        int t = b; b = c; c = t;
                    }
                    _triangles.Add(start + a); _triangles.Add(start + b); _triangles.Add(start + c);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                // Касательные нужны шейдеру только как любая пара перпендикуляров к нормали: рельеф считается без uv.
                Vector3[] normals = mesh.normals;
                var tangents = new Vector4[normals.Length];
                for (int i = 0; i < normals.Length; i++)
                {
                    Vector3 reference = Mathf.Abs(normals[i].y) < 0.9f ? Vector3.up : Vector3.right;
                    Vector3 t = Vector3.Cross(reference, normals[i]).normalized;
                    tangents[i] = new Vector4(t.x, t.y, t.z, 1);
                }
                mesh.tangents = tangents;
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
