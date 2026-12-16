using HarmonyLib;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Вместо водяного всплеска на Игни - лавовый (2026-12-16): океан для игры вода, и аппарат плюхался в лаву с
    /// водяными брызгами и звуком. Подменяется постановка всплеска в очередь: сам эффект игра создаёт позже.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class LavaSplashPatch : MonoBehaviour
    {
        private const string BodyName = "Igni";

        private static float _last;
        private static Vector3 _lastPosition;

        private void Awake()
        {
            var original = AccessTools.Method(typeof(FXMonger), nameof(FXMonger.Splash));
            new Harmony("KerbIgni").Patch(original, prefix: new HarmonyMethod(typeof(LavaSplashPatch), nameof(Prefix)));
            Debug.Log("[KerbIgni] Патч Harmony: FXMonger.Splash");
        }

        // false - игра своего всплеска не делает. Возвращать null она умеет и сама.
        private static bool Prefix(Vector3 pos, float howHard, ref FXObject __result)
        {
            CelestialBody body = FlightGlobals.currentMainBody;
            if (body == null || body.bodyName != BodyName) return true;
            __result = null;

            // Много деталей касаются лавы разом: один всплеск на место за долю секунды, как у игры.
            float time = Time.time;
            if (time - _last < 0.15f && (pos - _lastPosition).sqrMagnitude < 25 && time >= _last) return false;
            _last = time;
            _lastPosition = pos;

            double altitude = FlightGlobals.getAltitudeAtPos(pos, body);
            Vector3 up = (pos - (Vector3)body.position).normalized;
            LavaFx.Splash(body, pos - up * (float)altitude, howHard);
            return false;
        }
    }
}
