using System;
using System.Collections.Generic;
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

        private void Step(Part part, double seconds)
        {
            if (part == null) return;
            bool inLava = part.WaterContact || part.submergedPortion > 0;
            _heat.TryGetValue(part, out double heat);
            if (!inLava && heat <= 0) return;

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
