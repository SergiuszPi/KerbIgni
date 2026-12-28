using System;
using System.Collections.Generic;
using KSP.Localization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Жар чёрной стены (2026-12-23, этап 16): кербонавт снаружи гибнет за секунды, обшивка аппарата за минуту подходит к
    /// 1300 К, и слабые детали разрушает сама игра по своему пределу. Туча не толкает и не опрокидывает: газ редкий. Только
    /// загруженные аппараты, без ускорения времени и при включённом «Извержения опасны».
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class WallHeat : MonoBehaviour
    {
        // Температура обшивки, ниже которой туча остыть не даёт. Одним потоком тепла не обойтись: игра излучает его в холодное
        // небо, хотя небо закрыто той же тучей, и по расчёту обшивка остановилась бы около 800 К.
        private readonly Dictionary<Part, double> _floor = new Dictionary<Part, double>();
        // Доля от 0 до 1: при 1 кербонавт гибнет.
        private readonly Dictionary<Part, double> _kerbals = new Dictionary<Part, double>();
        private readonly HashSet<Vessel> _covered = new HashSet<Vessel>();
        private float _warned = -10;
        private bool _hidden;
        private GUIStyle _style;

        private void Start()
        {
            GameEvents.onHideUI.Add(HideUI);
            GameEvents.onShowUI.Add(ShowUI);
        }

        private void OnDestroy()
        {
            GameEvents.onHideUI.Remove(HideUI);
            GameEvents.onShowUI.Remove(ShowUI);
        }

        private void HideUI() => _hidden = true;
        private void ShowUI() => _hidden = false;

        private void FixedUpdate()
        {
            if (WallNow.Front < 0 || !SeasonNow.Danger || SeasonNow.Warping || CheatOptions.IgnoreMaxTemperature)
            {
                Forget();
                return;
            }
            // Копия: взрыв меняет списки игры.
            foreach (Vessel vessel in FlightGlobals.VesselsLoaded.ToArray())
            {
                if (vessel == null || vessel.packed) continue;
                double cover = WallNow.Cover(vessel);
                if (cover <= 0)
                {
                    if (!_covered.Remove(vessel)) continue;
                    foreach (Part part in vessel.parts)
                    {
                        _floor.Remove(part);
                        _kerbals.Remove(part);
                    }
                    continue;
                }
                if (_covered.Add(vessel)) Debug.Log("[KerbIgni] Чёрная стена накрыла: " + vessel.vesselName);
                if (vessel == FlightGlobals.ActiveVessel) _warned = Time.time;
                foreach (Part part in vessel.parts.ToArray())
                {
                    if (part == null) continue;
                    // Кербонавт в открытом кресле - деталь чужого аппарата.
                    if (part.FindModuleImplementing<KerbalEVA>() != null) Burn(part, cover);
                    else Warm(part, cover);
                }
            }
        }

        private void Forget()
        {
            if (_covered.Count == 0) return;
            _covered.Clear();
            _floor.Clear();
            _kerbals.Clear();
        }

        private void Warm(Part part, double cover)
        {
            if (!_floor.TryGetValue(part, out double floor)) floor = part.skinTemperature;
            _floor[part] = floor = WallRules.Warm(floor, cover, TimeWarp.fixedDeltaTime);
            part.skinTemperature = Math.Max(part.skinTemperature, floor);
        }

        private void Burn(Part part, double cover)
        {
            _kerbals.TryGetValue(part, out double heat);
            _kerbals[part] = heat += cover * TimeWarp.fixedDeltaTime / WallRules.KerbalLife;
            // Шкала перегрева на скафандре; чуть ниже предела, чтобы гибель оставалась за этим счётом.
            part.skinTemperature = Math.Max(part.skinTemperature, Math.Min(1, heat) * part.skinMaxTemp * 0.98);
            if (heat < 1) return;
            _kerbals.Remove(part);
            Debug.Log("[KerbIgni] Кербонавт погиб в чёрной стене: " + part.vessel.vesselName);
            part.explode();
        }

        // Той же надписью, что лава и жара, но ниже их: внутри тучи бывает всё сразу.
        private void OnGUI()
        {
            if (_hidden || FlightDriver.Pause || Time.time - _warned > 0.5f) return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            _style.fontSize = Mathf.RoundToInt(40 * GameSettings.UI_SCALE);

            string text = Localizer.Format("#LOC_KerbIgni_WallWarning");
            var area = new Rect(0, Screen.height * 0.3f, Screen.width, Screen.height * 0.12f);
            float outline = 3 * GameSettings.UI_SCALE;
            _style.normal.textColor = Color.black;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (x != 0 || y != 0) GUI.Label(new Rect(area.x + x * outline, area.y + y * outline, area.width, area.height), text, _style);
            _style.normal.textColor = Color.white;
            GUI.Label(area, text, _style);
        }
    }
}
