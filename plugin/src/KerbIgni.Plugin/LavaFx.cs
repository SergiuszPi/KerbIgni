using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Брызги, огонь, дым и шипение лавы (2026-12-16). Всё строится кодом: чужих картинок и звуков в моде нет.
    /// Частицы живут в осях тела (bodyTransform): в осях мира их уносил бы перенос начала координат.
    /// </summary>
    internal static class LavaFx
    {
        private static Material _add, _blend;
        private static AudioClip _hiss;

        private static bool Prepare()
        {
            if (_add != null) return _blend != null;
            Shader add = Shader.Find("KSP/Particles/Additive");
            Shader blend = Shader.Find("KSP/Particles/Alpha Blended");
            if (add == null || blend == null)
            {
                Debug.LogError("[KerbIgni] Нет шейдеров частиц игры");
                return false;
            }
            var dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float a = Mathf.Clamp01(1 - new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f);
                dot.SetPixel(x, y, new Color(1, 1, 1, a * a * (3 - 2 * a)));
            }
            dot.Apply();
            _add = new Material(add) { mainTexture = dot };
            _blend = new Material(blend) { mainTexture = dot };
            Object.DontDestroyOnLoad(dot);
            Object.DontDestroyOnLoad(_add);
            Object.DontDestroyOnLoad(_blend);
            return true;
        }

        /// <summary>Источник частиц: конус вверх, цвет гаснет к концу жизни.</summary>
        public static ParticleSystem Emitter(Transform parent, CelestialBody body, Vector3 up, bool additive,
            Color color, float minLife, float maxLife, float minSpeed, float maxSpeed, float minSize, float maxSize,
            float angle, float radius, float grow, float fall)
        {
            if (!Prepare()) return null;
            var go = new GameObject("KerbIgniFx");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Custom;
            main.customSimulationSpace = body.bodyTransform;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.maxParticles = 300;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1, 0.5f, 0.3f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.1f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1 / grow, 1, 1));

            if (fall > 0)
            {
                // Конус смотрит вдоль своей оси z, поэтому «вниз» - это минус z.
                var force = ps.forceOverLifetime;
                force.enabled = true;
                force.space = ParticleSystemSimulationSpace.Local;
                force.x = 0f;
                force.y = 0f;
                force.z = -fall;
            }

            var emission = ps.emission;
            emission.rateOverTime = 0;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = additive ? _add : _blend;
            return ps;
        }

        public static void Splash(CelestialBody body, Vector3 position, float power)
        {
            power = Mathf.Clamp(power, 0.15f, 1);
            Vector3 up = (position - (Vector3)body.position).normalized;
            var root = new GameObject("KerbIgniSplash");
            root.transform.position = position;
            float scale = 0.5f + power;
            float gravity = (float)(body.GeeASL * PhysicsGlobals.GravitationalAcceleration);

            Burst(Emitter(root.transform, body, up, true, new Color(1, 0.55f, 0.1f), 1.0f, 2.5f, 3 * scale, 10 * scale,
                0.15f, 0.6f * scale, 40, 1.0f * scale, 1, gravity), (int)(30 + 120 * power));
            Burst(Emitter(root.transform, body, up, true, new Color(1, 0.35f, 0.05f, 0.7f), 0.3f, 0.8f, 0.5f, 2,
                1.5f * scale, 3 * scale, 60, 1.0f, 1.5f, 0), (int)(4 + 8 * power));
            Burst(Emitter(root.transform, body, up, false, new Color(0.16f, 0.12f, 0.10f, 0.6f), 2, 5, 0.8f, 3 * scale,
                1.5f * scale, 3 * scale, 25, 1.0f * scale, 3, 0), (int)(8 + 20 * power));

            Sound(root, 0.4f + 0.6f * power);
            Object.Destroy(root, 8);
        }

        /// <summary>
        /// Удар вулканической бомбы о землю (2026-12-23): раскалённые осколки, вспышка и столб пыли. Size - поперечник глыбы, м.
        /// </summary>
        public static void Impact(CelestialBody body, Vector3 position, float size)
        {
            Vector3 up = (position - (Vector3)body.position).normalized;
            var root = new GameObject("KerbIgniImpact");
            root.transform.SetParent(body.bodyTransform, true);
            root.transform.position = position;
            float gravity = (float)(body.GeeASL * PhysicsGlobals.GravitationalAcceleration);

            Burst(Emitter(root.transform, body, up, true, new Color(1, 0.5f, 0.1f), 2, 6, 6, 26, 0.12f * size, 0.4f * size, 55,
                0.4f * size, 1, gravity), 140);
            Burst(Emitter(root.transform, body, up, true, new Color(1, 0.6f, 0.2f, 0.9f), 0.25f, 0.7f, 1, 6, 2 * size, 4 * size, 70,
                0.4f * size, 1.6f, 0), 14);
            Burst(Emitter(root.transform, body, up, false, new Color(0.17f, 0.14f, 0.12f, 0.6f), 4, 10, 2, 14, 2.5f * size, 6 * size,
                50, 0.6f * size, 3, 0), 60);
            Object.Destroy(root, 11);
        }

        private static void Burst(ParticleSystem ps, int count)
        {
            if (ps == null) return;
            ps.Play();
            ps.Emit(count);
        }

        public static void Sound(GameObject at, float volume)
        {
            var source = at.AddComponent<AudioSource>();
            source.spatialBlend = 1;
            source.minDistance = 20;
            source.maxDistance = 600;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.pitch = Random.Range(0.85f, 1.15f);
            source.PlayOneShot(Hiss(), volume * GameSettings.SHIP_VOLUME);
        }

        // Глухой удар и затухающее шипение с потрескиванием, 1,8 с.
        public static AudioClip HissClip() => Hiss();

        private static AudioClip Hiss()
        {
            if (_hiss != null) return _hiss;
            const int rate = 44100;
            var data = new float[(int)(rate * 1.8f)];
            var random = new System.Random(1218);
            float low = 0, previous = 0, crackle = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)random.NextDouble() * 2 - 1;
                low += 0.02f * (noise - low);
                float high = noise - previous;
                previous = noise;
                if (random.NextDouble() < 0.0004) crackle = 1;
                crackle *= 0.99f;
                float thud = low * 4 * Mathf.Exp(-t * 9);
                float hiss = high * 0.22f * Mathf.Min(1, t * 20) * Mathf.Exp(-t * 2.2f);
                data[i] = Mathf.Clamp(thud + hiss + noise * crackle * 0.35f * Mathf.Exp(-t * 1.5f), -1, 1)
                    * Mathf.Clamp01((1.8f - t) * 5);
            }
            _hiss = AudioClip.Create("KerbIgniHiss", data.Length, 1, rate, false);
            _hiss.SetData(data, 0);
            Object.DontDestroyOnLoad(_hiss);
            return _hiss;
        }
    }

    /// <summary>Огонь и дым над горящей деталью. Гаснет сам, если его перестали кормить, или вместе с деталью.</summary>
    public class LavaFire : MonoBehaviour
    {
        private Part _part;
        private ParticleSystem _flame, _smoke;
        private float _fed, _heat;
        private bool _dying;

        public static LavaFire Create(Part part)
        {
            var go = new GameObject("KerbIgniFire");
            var fire = go.AddComponent<LavaFire>();
            fire._part = part;
            go.transform.position = part.transform.position;
            Vector3 up = (Vector3)part.vessel.upAxis;
            CelestialBody body = part.vessel.mainBody;
            fire._flame = LavaFx.Emitter(go.transform, body, up, true, new Color(1, 0.45f, 0.08f, 0.8f), 0.3f, 0.8f,
                1, 3, 0.4f, 1.0f, 15, 0.5f, 0.7f, 0);
            fire._smoke = LavaFx.Emitter(go.transform, body, up, false, new Color(0.10f, 0.09f, 0.08f, 0.55f), 2, 4.5f,
                1.5f, 3.5f, 1.0f, 2.2f, 12, 0.4f, 3, 0);
            if (fire._flame != null) fire._flame.Play();
            if (fire._smoke != null) fire._smoke.Play();
            LavaFx.Sound(go, 0.35f);
            return fire;
        }

        public bool Alive => !_dying;

        public void Feed(double heat)
        {
            _heat = (float)heat;
            _fed = Time.time;
        }

        private void LateUpdate()
        {
            if (_dying) return;
            if (_part == null || Time.time - _fed > 0.3f)
            {
                _dying = true;
                Rate(_flame, 0);
                Rate(_smoke, 0);
                Destroy(gameObject, 5);
                return;
            }
            transform.position = _part.transform.position;
            Rate(_flame, 8 + 35 * _heat);
            Rate(_smoke, 3 + 12 * _heat);
        }

        private static void Rate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
        }
    }
}
