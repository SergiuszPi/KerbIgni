using System;
using System.Collections.Generic;
using KSP.Localization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// На освещённой стороне Игни кербонавт снаружи перегревается и гибнет (решено автором 2026-12-22): 4 минуты под
    /// солнцем в зените, 10 при 45°, 15 при 20° и ниже, а при солнце ниже 15° - никогда (там сумерки и корабль).
    /// Свой счёт времени, а не нагрев воздуха: горячий воздух грел бы и аппараты с вертолётами, а срок не задать.
    /// В кабине кербонавт не считается и остывает; открытое кресло - это снаружи.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class KerbalHeat : MonoBehaviour
    {
        private const string BodyName = "Igni";
        private const double MinSun = 15;
        // За сколько секунд вне солнца кербонавт остывает полностью.
        private const double CoolSeconds = 60;
        // Температура скафандра в начале и в конце счёта (доля предела): шкала игры появляется с 0,55.
        private const double StartTemp = 500, EndShare = 0.98;

        private sealed class State
        {
            public double Heat;   // от 0 до 1, при 1 кербонавт гибнет
            public double Seen;   // игровое время последнего счёта: пока он в кабине, по нему идёт остывание
        }

        // Счёт по имени: деталь кербонавта при посадке в кабину пропадает. Статический - переживает смену сцены.
        private static readonly Dictionary<string, State> States = new Dictionary<string, State>();

        private float _warned = -10;
        private bool _critical, _hidden;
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

        // Секунды до гибели при высоте солнца sun (градусы).
        private static double Life(double sun)
        {
            if (sun >= 45) return 600 - 360 * Math.Min(1, (sun - 45) / 45);
            return 900 - 300 * Math.Max(0, (sun - 20) / 25);
        }

        private void FixedUpdate()
        {
            if (CheatOptions.IgnoreMaxTemperature) return;
            double now = Planetarium.GetUniversalTime();

            foreach (Vessel vessel in FlightGlobals.VesselsLoaded.ToArray())
            {
                if (vessel == null || vessel.mainBody.bodyName != BodyName) continue;
                if (vessel.altitude > vessel.mainBody.atmosphereDepth) continue;
                // Копия: взрыв меняет vessel.parts. Кербонавт в открытом кресле - деталь чужого аппарата.
                foreach (Part part in vessel.parts.ToArray())
                    if (part != null && part.FindModuleImplementing<KerbalEVA>() != null) Step(part, now);
            }
        }

        private void Step(Part part, double now)
        {
            CelestialBody body = part.vessel.mainBody;
            Vector3d up = (Vector3d)part.transform.position - body.position;
            double sun = 90 - Vector3d.Angle(up, Planetarium.fetch.Sun.position - body.position);
            string name = part.partInfo.name + "|" + (part.protoModuleCrew.Count > 0 ? part.protoModuleCrew[0].name : part.vessel.vesselName);

            // Загрузка сохранения: время ушло назад или счёта ещё нет - он восстанавливается по нагреву скафандра.
            if (!States.TryGetValue(name, out State state) || now < state.Seen)
                States[name] = state = new State
                {
                    Heat = Math.Max(0, Math.Min(0.95, (part.skinTemperature - StartTemp) / (part.skinMaxTemp * EndShare - StartTemp))),
                    Seen = now,
                };

            double passed = now - state.Seen, tick = TimeWarp.fixedDeltaTime;
            state.Seen = now;
            // Ускорение времени: счёт стоит. Пропускать аппарат нельзя - перерыв сошёл бы за отдых в кабине.
            if (part.vessel.packed) return;
            // Перерыв - сидел в кабине или был далеко.
            if (passed > 2) state.Heat = Math.Max(0, state.Heat - passed / CoolSeconds);

            if (sun < MinSun)
            {
                state.Heat = Math.Max(0, state.Heat - tick / CoolSeconds);
                return;
            }
            state.Heat += tick / Life(sun);

            double temp = StartTemp + state.Heat * (part.skinMaxTemp * EndShare - StartTemp);
            if (state.Heat > 0.02)
            {
                part.temperature = Math.Max(part.temperature, temp);
                part.skinTemperature = Math.Max(part.skinTemperature, temp);
            }

            if (state.Heat >= 0.5 && part.vessel == FlightGlobals.ActiveVessel)
            {
                _warned = Time.time;
                _critical = state.Heat >= 0.8;
            }
            if (state.Heat < 1) return;
            States.Remove(name);
            Debug.Log("[KerbIgni] Кербонавт погиб от перегрева: " + name + ", солнце " + sun.ToString("F0") + "°");
            part.explode();
        }

        // Ниже надписи о лаве, чтобы они не накладывались.
        private void OnGUI()
        {
            if (_hidden || FlightDriver.Pause || Time.time - _warned > 0.5f) return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            _style.fontSize = Mathf.RoundToInt((_critical ? 44 : 32) * GameSettings.UI_SCALE);

            string text = Localizer.Format(_critical ? "#LOC_KerbIgni_HeatCritical" : "#LOC_KerbIgni_HeatWarning");
            var area = new Rect(0, Screen.height * 0.2f, Screen.width, Screen.height * 0.12f);
            float outline = 3 * GameSettings.UI_SCALE;
            _style.normal.textColor = Color.black;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (x != 0 || y != 0) GUI.Label(new Rect(area.x + x * outline, area.y + y * outline, area.width, area.height), text, _style);
            _style.normal.textColor = _critical ? new Color(1, 0.4f, 0.3f) : Color.white;
            GUI.Label(area, text, _style);
        }
    }
}
