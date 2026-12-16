using System;
using System.Collections.Generic;
using KSP.Localization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Лава разрушает то, что в неё погружено (решено автором 2026-12-16). Для игры океан Игни - вода: аппарат
    /// в нём плавал и не горел, потому что жар HazardousBody не выше 1500 К, а детали держат 2000 К и больше.
    /// Свой счёт времени, а не нагрев средствами игры: вода охлаждает погружённые детали и спорила бы с плагином.
    /// Берег не задет: считаются только детали, касающиеся океана.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class LavaDamage : MonoBehaviour
    {
        private const string BodyName = "Igni";

        // Секунды в лаве до разрушения детали с пределом обшивки 2000 К; у более стойких дольше, у слабых меньше.
        private const double Seconds = 10;
        // Теплозащита держится дольше, чтобы на спецаппарате удавалось садиться на лаву.
        private const double HeatShieldFactor = 6;
        // За сколько секунд вне лавы деталь остывает полностью.
        private const double CoolSeconds = 30;

        // Доля от 0 до 1: при 1 деталь разрушается.
        private readonly Dictionary<Part, double> _heat = new Dictionary<Part, double>();
        private readonly List<Part> _parts = new List<Part>();
        private readonly Dictionary<Part, LavaFire> _fires = new Dictionary<Part, LavaFire>();
        // Больше огней разом ничего не добавляют, а частицы стоят кадров.
        private const int MaxFires = 12;
        // Надпись своя, а не ScreenMessages: та мелкая, сверху и оранжевая, и на фоне лавы её было не видно
        // (2026-12-16).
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

        // Белые буквы с чёрной обводкой видны и на лаве, и на небе. Стоят в верхней части экрана: по центру они
        // закрывали сам горящий аппарат (замечено автором 2026-12-16).
        private void OnGUI()
        {
            if (_hidden || FlightDriver.Pause || Time.time - _warned > 0.5f) return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            _style.fontSize = Mathf.RoundToInt(48 * GameSettings.UI_SCALE);

            string text = Localizer.Format("#LOC_KerbIgni_LavaWarning");
            var area = new Rect(0, 0, Screen.width, Screen.height * 0.36f);
            float outline = 3 * GameSettings.UI_SCALE;
            _style.normal.textColor = Color.black;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (x != 0 || y != 0) GUI.Label(new Rect(x * outline, y * outline, area.width, area.height), text, _style);
            _style.normal.textColor = Color.white;
            GUI.Label(area, text, _style);
        }

        private void FixedUpdate()
        {
            if (CheatOptions.IgnoreMaxTemperature) return;

            foreach (Vessel vessel in FlightGlobals.VesselsLoaded.ToArray())
            {
                if (vessel == null || vessel.packed || vessel.mainBody.bodyName != BodyName) continue;

                // Копия списка: взрыв детали меняет vessel.parts.
                _parts.Clear();
                _parts.AddRange(vessel.parts);
                foreach (Part part in _parts)
                    Step(part, TimeWarp.fixedDeltaTime);
            }
        }

        private void Warn(Vessel vessel)
        {
            if (vessel == FlightGlobals.ActiveVessel) _warned = Time.time;
        }

        private void Burn(Part part, double heat)
        {
            if (!_fires.TryGetValue(part, out LavaFire fire) || fire == null || !fire.Alive)
            {
                int burning = 0;
                foreach (LavaFire f in _fires.Values)
                    if (f != null && f.Alive) burning++;
                if (burning >= MaxFires) return;
                _fires[part] = fire = LavaFire.Create(part);
            }
            fire.Feed(heat);
        }

        private void Step(Part part, double seconds)
        {
            if (part == null) return;
            bool inLava = part.WaterContact || part.submergedPortion > 0 || LavaLake.Touches(part);
            _heat.TryGetValue(part, out double heat);
            if (!inLava && heat <= 0) return;
            if (inLava) Warn(part.vessel);

            if (!inLava)
            {
                heat -= seconds / CoolSeconds;
                if (heat <= 0) _heat.Remove(part);
                else _heat[part] = heat;
                return;
            }

            double life = Seconds * Math.Max(0.5, Math.Min(2, part.skinMaxTemp / 2000));
            if (part.FindModuleImplementing<ModuleAblator>() != null) life *= HeatShieldFactor;
            heat += seconds / life;
            Burn(part, heat);

            // Обшивка раскаляется на глазах: игра сама покажет шкалу перегрева. Чуть ниже предела, чтобы
            // разрушение оставалось за этим счётом.
            part.skinTemperature = Math.Max(part.skinTemperature, heat * part.skinMaxTemp * 0.98);

            if (heat < 1)
            {
                _heat[part] = heat;
                return;
            }
            _heat.Remove(part);
            Debug.Log("[KerbIgni] Лава разрушила деталь " + part.partInfo.name);
            part.explode();
        }
    }
}
