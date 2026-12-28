using System;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>Гул земли, рёв падающей бомбы и удар (2026-12-23). Гул и удар строятся кодом, как шипение: чужих файлов в моде нет.</summary>
    internal static class SeasonSound
    {
        private const int Rate = 22050;
        private const string FlightClip = "Squad/Sounds/sound_rocket_mini";
        private static AudioClip _rumble, _flight, _boom;
        private static bool _missed;

        /// <summary>Низкий гул с медленными перекатами, 8 с по кругу.</summary>
        public static AudioClip Rumble()
        {
            if (_rumble != null) return _rumble;
            const int length = Rate * 8;
            var random = new System.Random(1223);
            float slow = 0, slower = 0;
            return _rumble = Loop("KerbIgniRumble", length, Rate, i =>
            {
                float t = i / (float)Rate, noise = (float)random.NextDouble() * 2 - 1;
                // Два сглаживания подряд, около 110 Гц: ниже 60 Гц обычные колонки почти молчат.
                slow += 0.031f * (noise - slow);
                slower += 0.031f * (slow - slower);
                // Частоты перекатов кратны длине петли, чтобы на стыке громкость не прыгала.
                return slower * (0.7f + 0.2f * Mathf.Sin(2 * Mathf.PI * 0.375f * t) + 0.1f * Mathf.Sin(2 * Mathf.PI * 1.25f * t));
            });
        }

        /// <summary>
        /// Рёв падающей глыбы - стандартный звук двигателя самой игры, выбран автором на слух (2026-12-28). Берётся из игры,
        /// файл в мод не копируется. Свист из чистых тонов выл по-кошачьи, свой шум автору не понравился.
        /// </summary>
        public static AudioClip Flight()
        {
            if (_flight != null) return _flight;
            _flight = GameDatabase.Instance.GetAudioClip(FlightClip);
            if (_flight == null && !_missed)
            {
                _missed = true;
                Debug.LogWarning("[KerbIgni] Нет звука игры " + FlightClip + ": бомбы падают молча");
            }
            return _flight;
        }

        /// <summary>Глухой удар с раскатом, 3 с.</summary>
        public static AudioClip Boom()
        {
            if (_boom != null) return _boom;
            var data = new float[Rate * 3];
            var random = new System.Random(1225);
            float low = 0, deep = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, noise = (float)random.NextDouble() * 2 - 1;
                low += 0.2f * (noise - low);
                deep += 0.04f * (noise - deep);
                // Тон удара падает со 110 до 45 Гц: фаза - интеграл частоты.
                float phase = 2 * Mathf.PI * (45 * t + 65 * 0.12f * (1 - Mathf.Exp(-t / 0.12f)));
                data[i] = Mathf.Sin(phase) * Mathf.Exp(-t * 5) + low * 1.5f * Mathf.Exp(-t * 9) + deep * 3 * Mathf.Exp(-t * 1.6f);
            }
            return _boom = Clip("KerbIgniBoom", data, true);
        }

        // Хвост вплавляется в начало: без этого на стыке петли щелчок.
        private static AudioClip Loop(string name, int length, int overlap, Func<int, float> sample)
        {
            var raw = new float[length + overlap];
            for (int i = 0; i < raw.Length; i++) raw[i] = sample(i);
            var data = new float[length];
            Array.Copy(raw, data, length);
            for (int i = 0; i < overlap; i++)
            {
                float k = i / (float)overlap;
                data[i] = raw[i] * k + raw[length + i] * (1 - k);
            }
            return Clip(name, data, false);
        }

        private static AudioClip Clip(string name, float[] data, bool fade)
        {
            float top = 0.001f;
            foreach (float x in data) top = Mathf.Max(top, Mathf.Abs(x));
            for (int i = 0; i < data.Length; i++)
                data[i] *= 0.95f / top * (fade ? Mathf.Clamp01((data.Length - i) / (0.3f * Rate)) : 1);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            UnityEngine.Object.DontDestroyOnLoad(clip);
            return clip;
        }
    }
}
