using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KerbIgni
{
    /// <summary>
    /// Земля под одним конусом с глыбами (2026-12-29). Было: сетка общая, плоская и стоит по радиусу планеты, и на склоне
    /// глыбы, дальний край которых в двух с лишним радиусах конуса, висели в воздухе на метры (снимки автора). Теперь у
    /// каждого жерла своя копия сетки, и каждая её вершина поднята или опущена на высоту земли под ней.
    /// </summary>
    internal sealed class VentShape : MonoBehaviour
    {
        // Замеры по кольцам через Step радиусов конуса: крайнее - 2,8, дальше в сетке ничего нет.
        private const int Rings = 4, Turns = 12;
        private const float Step = 0.7f;
        // Подъём земли над серединой в радиусах конуса; кольцо 0 - сама середина.
        private readonly float[,] _rise = new float[Rings + 1, Turns];
        private readonly List<Mesh> _own = new List<Mesh>();

        public void Measure(Func<Vector3, double> ground, float size)
        {
            double middle = ground(transform.position);
            for (int i = 1; i <= Rings; i++)
            for (int j = 0; j < Turns; j++)
            {
                float a = j / (float)Turns * Mathf.PI * 2;
                Vector3 point = transform.TransformPoint(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (i * Step));
                _rise[i, j] = (float)((ground(point) - middle) / size);
            }
        }

        /// <summary>Насколько земля в точке (x, z) выше середины, в осях конуса.</summary>
        public float Rise(float x, float z)
        {
            float ring = Mathf.Min(Mathf.Sqrt(x * x + z * z) / Step, Rings);
            float turn = Mathf.Repeat(Mathf.Atan2(z, x) / (Mathf.PI * 2) * Turns, Turns);
            int i = Mathf.Min((int)ring, Rings - 1), j = (int)turn % Turns, k = (j + 1) % Turns;
            float across = turn - (int)turn;
            return Mathf.Lerp(Mathf.Lerp(_rise[i, j], _rise[i, k], across),
                Mathf.Lerp(_rise[i + 1, j], _rise[i + 1, k], across), ring - i);
        }

        public Mesh Drape(Mesh source, bool normals)
        {
            Mesh mesh = Instantiate(source);
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i].y += Rise(vertices[i].x, vertices[i].z);
            mesh.vertices = vertices;
            if (normals) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _own.Add(mesh);
            return mesh;
        }

        // Сетки Unity сама вместе с объектом не удаляет.
        private void OnDestroy()
        {
            foreach (Mesh mesh in _own) Destroy(mesh);
        }
    }

    /// <summary>
    /// Шлаковый конус с глыбами вокруг жерла фумаролы (решено автором 2026-12-17). Было: пар шёл из голой точки
    /// на земле. Теперь вокруг неё конус с кратером и кольцо тёмных глыб, в трещинах которых светится лава.
    /// Сетки строятся кодом, по несколько вариантов на всех: на сотню фумарол хватает четырёх пар сеток, различаются
    /// они поворотом и размером. Твёрдыми они становятся только рядом с аппаратами (ScatterScan): физика не считает сотни тел.
    /// </summary>
    internal static class VentRocks
    {
        public const string RockPart = "Rock";
        /// <summary>Конусы на сцене: по ним ставятся коллайдеры. Уничтоженные убирает тот, кто читает.</summary>
        public static readonly System.Collections.Generic.List<GameObject> Live = new System.Collections.Generic.List<GameObject>();
        private const int Variants = 4;
        private static Mesh[] _rock, _glow;
        // Ступени остывания бомбы: яркость лежит в цветах вершин, общий материал на глыбу не меняется.
        private const int BombGlows = 8;
        private static Mesh[] _bomb;
        private static Mesh[][] _bombGlow;
        private static Material _rockMaterial, _glowMaterial;

        /// <summary>
        /// Конус и глыбы на месте жерла; size - радиус конуса, м, ground - высота земли под точкой мира, м. null, если
        /// рисовать нечего.
        /// </summary>
        public static GameObject Add(GameObject vent, Vector3 up, float size, double seed, Func<Vector3, double> ground)
        {
            if (size <= 0 || !Prepare()) return null;
            int variant = (int)(seed * 1000) % Variants;
            float yaw = (float)(seed * 7919 % 1 * 360);
            var root = new GameObject("KerbIgniRocks");
            Live.Add(root);
            root.transform.SetParent(vent.transform, false);
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, yaw, 0);
            root.transform.localScale = Vector3.one * size;
            var shape = root.AddComponent<VentShape>();
            shape.Measure(ground, size);
            Part(root, RockPart, shape.Drape(_rock[variant], true), _rockMaterial);
            Part(root, "Glow", shape.Drape(_glow[variant], false), _glowMaterial);
            return root;
        }

        /// <summary>
        /// Глыба вулканической бомбы (2026-12-23) поперечником size м, низ - в начале координат parent. Возвращает её саму;
        /// без шейдеров игры - null.
        /// </summary>
        public static GameObject Bomb(Transform parent, Vector3 up, float size, double seed)
        {
            if (!Prepare()) return null;
            var root = new GameObject("KerbIgniBomb");
            root.transform.SetParent(parent, false);
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, (float)(seed * 7919 % 1 * 360), 0);
            root.transform.localScale = Vector3.one * size;
            Part(root, RockPart, BombMesh(seed), _rockMaterial);
            Part(root, GlowPart, _bombGlow[BombVariant(seed)][BombGlows - 1], _glowMaterial);
            return root;
        }

        private const string GlowPart = "Glow";
        private static int BombVariant(double seed) => (int)(seed * 1000) % Variants;

        /// <summary>Сетка глыбы, она же для коллайдера.</summary>
        public static Mesh BombMesh(double seed) => _bomb[BombVariant(seed)];

        /// <summary>Свечение глыбы по свежести, 0..1.</summary>
        public static void Cool(GameObject bomb, double seed, double freshness)
        {
            Transform glow = bomb.transform.Find(GlowPart);
            int level = Mathf.CeilToInt((float)freshness * BombGlows) - 1;
            glow.gameObject.SetActive(level >= 0);
            if (level >= 0) glow.GetComponent<MeshFilter>().sharedMesh = _bombGlow[BombVariant(seed)][level];
        }

        private static void Part(GameObject root, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static bool Prepare()
        {
            if (_rock != null) return _rockMaterial != null && _glowMaterial != null;

            Shader diffuse = Shader.Find("KSP/Diffuse") ?? Shader.Find("Diffuse");
            Shader add = Shader.Find("KSP/Particles/Additive");
            if (diffuse == null || add == null)
            {
                Debug.LogError("[KerbIgni] Нет шейдеров для глыб жерл");
                _rock = new Mesh[0];
                return false;
            }

            // Полоска оттенков базальта: у каждой глыбы своя точка на ней, так что глыбы чуть разные.
            var tone = new Texture2D(8, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 8; i++)
            {
                float t = i / 7f;
                tone.SetPixel(i, 0, new Color(0.09f + 0.15f * t, 0.08f + 0.12f * t, 0.075f + 0.10f * t, 1));
            }
            tone.Apply();
            var white = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            white.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            white.Apply();
            Object.DontDestroyOnLoad(tone);
            Object.DontDestroyOnLoad(white);

            _rockMaterial = new Material(diffuse) { mainTexture = tone };
            _glowMaterial = new Material(add) { mainTexture = white };
            Object.DontDestroyOnLoad(_rockMaterial);
            Object.DontDestroyOnLoad(_glowMaterial);

            _rock = new Mesh[Variants];
            _glow = new Mesh[Variants];
            for (int v = 0; v < Variants; v++)
            {
                var rock = new Builder();
                var glow = new Builder();
                Build(new System.Random(4217 + v * 101), rock, glow);
                _rock[v] = rock.ToMesh("KerbIgniRock" + v, true);
                _glow[v] = glow.ToMesh("KerbIgniRockGlow" + v, false);
                Object.DontDestroyOnLoad(_rock[v]);
                Object.DontDestroyOnLoad(_glow[v]);
            }
            _bomb = new Mesh[Variants];
            _bombGlow = new Mesh[Variants][];
            for (int v = 0; v < Variants; v++)
            {
                var rock = new Builder();
                var glow = new Builder();
                Boulder(new System.Random(5231 + v * 101), rock, glow, new Vector3(0, 0.3f, 0), 0.5f, 0.9, 0.8);
                _bomb[v] = rock.ToMesh("KerbIgniBomb" + v, true);
                Object.DontDestroyOnLoad(_bomb[v]);
                _bombGlow[v] = new Mesh[BombGlows];
                for (int k = 0; k < BombGlows; k++)
                {
                    _bombGlow[v][k] = glow.ToMesh("KerbIgniBombGlow" + v, false, (k + 1f) / BombGlows);
                    Object.DontDestroyOnLoad(_bombGlow[v][k]);
                }
            }
            return true;
        }

        private static readonly Color Core = new Color(1, 0.85f, 0.35f, 1);
        private static readonly Color Halo = new Color(1, 0.38f, 0.06f, 0.55f);

        // Единица длины - радиус основания конуса.
        private static void Build(System.Random random, Builder rock, Builder glow)
        {
            Mound(random, rock, glow);
            int count = 6 + random.Next(3);
            for (int i = 0; i < count; i++)
            {
                float angle = (i + (float)random.NextDouble() * 0.7f) / count * Mathf.PI * 2;
                float distance = 1.2f + 0.9f * (float)random.NextDouble();
                float radius = 0.2f + 0.3f * (float)random.NextDouble();
                var center = new Vector3(Mathf.Cos(angle) * distance, radius * 0.3f, Mathf.Sin(angle) * distance);
                Boulder(random, rock, glow, center, radius);
            }
        }

        private static float Noise(System.Random random, float amount) => 1 + amount * ((float)random.NextDouble() * 2 - 1);

        private static void Mound(System.Random random, Builder rock, Builder glow)
        {
            const int n = 14;
            // Кольца снизу вверх: подошва под землёй, склон, венец и стенка кратера.
            float[] radius = { 1.4f, 1.0f, 0.62f, 0.32f, 0.2f };
            float[] height = { -1.2f, 0, 0.5f, 0.85f, 0.6f };
            var ring = new Vector3[radius.Length][];
            for (int r = 0; r < radius.Length; r++)
            {
                ring[r] = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2;
                    float rr = radius[r] * Noise(random, r == 0 ? 0.05f : 0.14f);
                    float h = height[r] + (r == 0 ? 0 : 0.08f * ((float)random.NextDouble() - 0.5f));
                    ring[r][i] = new Vector3(Mathf.Cos(a) * rr, h, Mathf.Sin(a) * rr);
                }
            }
            float floor = 0.55f;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                for (int r = 0; r < 3; r++)
                {
                    Vector3 hint = Flat(ring[r][i] + ring[r][j]) + Vector3.up * 0.6f;
                    float u = (float)random.NextDouble();
                    rock.Tri(ring[r][i], ring[r + 1][i], ring[r][j], hint, u);
                    rock.Tri(ring[r][j], ring[r + 1][i], ring[r + 1][j], hint, u);
                }
                // Стенка кратера смотрит внутрь, дно - вверх.
                Vector3 inward = -Flat(ring[3][i] + ring[3][j]) + Vector3.up * 0.5f;
                float w = (float)random.NextDouble();
                rock.Tri(ring[3][i], ring[4][i], ring[3][j], inward, w);
                rock.Tri(ring[3][j], ring[4][i], ring[4][j], inward, w);
                rock.Tri(ring[4][i], new Vector3(0, floor - 0.1f, 0), ring[4][j], Vector3.up, w);
            }

            // Озерцо лавы в кратере: яркое в середине, оранжевое у стенок.
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 a = new Vector3(ring[4][i].x * 1.1f, floor + 0.04f, ring[4][i].z * 1.1f);
                Vector3 b = new Vector3(ring[4][j].x * 1.1f, floor + 0.04f, ring[4][j].z * 1.1f);
                glow.Tri(a, new Vector3(0, floor + 0.04f, 0), b, Vector3.up, 0,
                    new Color(1, 0.45f, 0.08f, 1), Core, new Color(1, 0.45f, 0.08f, 1));
            }

            // Свечение на земле вокруг: ореол с прозрачным краем.
            // Два кольца, а не веер от середины: длинные треугольники не повторяли бы землю (VentShape.Drape).
            const int halo = 18;
            Color edge = new Color(1, 0.35f, 0.05f, 0);
            Color half = new Color(1, 0.375f, 0.065f, 0.25f);
            Color centerColor = new Color(1, 0.4f, 0.08f, 0.5f);
            for (int i = 0; i < halo; i++)
            {
                float a0 = i / (float)halo * Mathf.PI * 2, a1 = (i + 1) / (float)halo * Mathf.PI * 2;
                var from = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var to = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var lift = new Vector3(0, 0.12f, 0);
                glow.Tri(lift, from * 1.4f + lift, to * 1.4f + lift, Vector3.up, 0, centerColor, half, half);
                glow.Tri(from * 1.4f + lift, from * 2.8f + lift, to * 1.4f + lift, Vector3.up, 0, half, edge, half);
                glow.Tri(to * 1.4f + lift, from * 2.8f + lift, to * 2.8f + lift, Vector3.up, 0, half, edge, edge);
            }

            // Трещины от венца вниз по склону.
            int cracks = 5 + random.Next(3);
            for (int k = 0; k < cracks; k++)
            {
                int i = random.Next(n);
                int i2 = (i + random.Next(3) - 1 + n) % n, i3 = (i2 + random.Next(3) - 1 + n) % n;
                Vector3 p0 = ring[3][i], p1 = ring[2][i2], p2 = ring[1][i3];
                Crack(glow, p0, p1, 0.04f);
                Crack(glow, p1, p2, 0.04f);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        // Ломаная трещина: яркая жила с широким оранжевым ореолом, чуть над породой.
        private static void Crack(Builder glow, Vector3 a, Vector3 b, float lift)
        {
            Vector3 hint = Flat(a + b) + Vector3.up * 0.6f;
            Vector3 push = hint.normalized * lift;
            glow.Ribbon(a + push, b + push, hint, 0.11f, Halo);
            glow.Ribbon(a + push, b + push, hint, 0.035f, Core);
        }

        // side и rim - доля рёбер с трещинами: между кольцами и по верхнему кольцу.
        private static void Boulder(System.Random random, Builder rock, Builder glow, Vector3 c, float r, double side = 0.45, double rim = 0.3)
        {
            const int n = 6;
            Vector3 stretch = new Vector3(Noise(random, 0.25f), Noise(random, 0.2f), Noise(random, 0.25f));
            float turn = (float)random.NextDouble() * Mathf.PI;
            // Макушка, два кольца, плоское дно: верхушки торчат, низ уходит в землю.
            Vector3 top = c + new Vector3(0, r * 1.0f * stretch.y, 0);
            Vector3 bottom = c + new Vector3(0, -r * 0.6f, 0);
            float[] polar = { 55 * Mathf.Deg2Rad, 105 * Mathf.Deg2Rad };
            var ring = new Vector3[2][];
            for (int k = 0; k < 2; k++)
            {
                ring[k] = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float a = turn + i / (float)n * Mathf.PI * 2 + 0.3f * ((float)random.NextDouble() - 0.5f);
                    float rr = r * Noise(random, 0.2f);
                    ring[k][i] = c + new Vector3(Mathf.Cos(a) * Mathf.Sin(polar[k]) * rr * stretch.x,
                        Mathf.Cos(polar[k]) * rr * stretch.y, Mathf.Sin(a) * Mathf.Sin(polar[k]) * rr * stretch.z);
                }
            }
            float u = (float)random.NextDouble();
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                rock.Tri(top, ring[0][j], ring[0][i], ring[0][i] + ring[0][j] - 2 * c, u);
                Vector3 hint = ring[0][i] + ring[1][i] + ring[0][j] + ring[1][j] - 4 * c;
                rock.Tri(ring[0][i], ring[0][j], ring[1][i], hint, u);
                rock.Tri(ring[0][j], ring[1][j], ring[1][i], hint, u);
                rock.Tri(ring[1][i], ring[1][j], bottom, ring[1][i] + ring[1][j] - 2 * c, u);
            }

            // Трещины по рёбрам между кольцами и по верхнему кольцу: на ходу по две-три на глыбу, не сетка.
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                if (random.NextDouble() < side) Seam(glow, ring[0][i], ring[1][i], c, r);
                if (random.NextDouble() < rim) Seam(glow, ring[0][i], ring[0][j], c, r);
            }
        }

        private static void Seam(Builder glow, Vector3 a, Vector3 b, Vector3 c, float r)
        {
            Vector3 hint = a + b - 2 * c;
            Vector3 push = hint.normalized * 0.05f * r;
            glow.Ribbon(a + push, b + push, hint, 0.18f * r, Halo);
            glow.Ribbon(a + push, b + push, hint, 0.055f * r, Core);
        }

        /// <summary>Сетка из отдельных треугольников: у каждого свои вершины, поэтому грани видны (скальная порода).</summary>
        private sealed class Builder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Color> _colors = new List<Color>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _triangles = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, float u)
                => Tri(a, b, c, outward, u, Color.white, Color.white, Color.white);

            // Передняя грань в Unity - по часовой стрелке: нормаль Cross(b - a, c - a) смотрит на зрителя.
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, float u, Color ca, Color cb, Color cc)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0)
                {
                    Vector3 v = b; b = c; c = v;
                    Color k = cb; cb = cc; cc = k;
                }
                int start = _vertices.Count;
                _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
                _colors.Add(ca); _colors.Add(cb); _colors.Add(cc);
                var uv = new Vector2(Mathf.Clamp01(u), 0.5f);
                _uv.Add(uv); _uv.Add(uv); _uv.Add(uv);
                _triangles.Add(start); _triangles.Add(start + 1); _triangles.Add(start + 2);
            }

            /// <summary>Узкая лента вдоль отрезка, лежащая на поверхности с нормалью outward; с обеих сторон.</summary>
            public void Ribbon(Vector3 a, Vector3 b, Vector3 outward, float width, Color color)
            {
                Vector3 side = Vector3.Cross(b - a, outward);
                if (side.sqrMagnitude < 1e-8f) return;
                // 2026-12-17: лента была ровной полосой одного цвета с резкими краями и выглядела как светоотражающая
                // лента, наклеенная на камень (замечено автором). Теперь поперёк - градиент: середина яркая, края
                // прозрачные (аддитивный шейдер даёт на прозрачном чёрное, то есть ничего), полоса вдвое шире, чтобы
                // видимая жила осталась прежней толщины.
                side = side.normalized * width;
                Color edge = new Color(color.r, color.g, color.b, 0);
                for (int s = 0; s < 2; s++)
                {
                    Vector3 o = s == 0 ? outward : -outward;
                    Tri(a - side, a, b - side, o, 0, edge, color, edge);
                    Tri(a, b, b - side, o, 0, color, color, edge);
                    Tri(a, a + side, b, o, 0, color, edge, color);
                    Tri(a + side, b + side, b, o, 0, edge, edge, color);
                }
            }

            /// <summary>light - жар трещин, 0..1: остывая, они тускнеют и краснеют.</summary>
            public Mesh ToMesh(string name, bool normals, float light = 1)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetColors(light >= 1 ? _colors
                    : _colors.ConvertAll(c => new Color(c.r, c.g * (0.3f + 0.7f * light), c.b * light, c.a * (0.15f + 0.85f * light))));
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_triangles, 0);
                if (normals) mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
