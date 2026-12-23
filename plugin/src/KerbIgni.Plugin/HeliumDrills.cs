using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Добавляет добычу и обзор гелия-3 стоковым бурам и сканерам (2026-12-23): патчей ModuleManager у Игни нет
    /// (DEVELOPMENT.md §10), поэтому модули ставятся в префабы деталей, когда все они уже загружены. Настройки берутся
    /// копией из модуля руды самой детали: анимация, нагрев и бонус инженера остаются как у неё. Модуль добавляется
    /// последним, иначе у аппаратов из сохранений разъехались бы настройки модулей руды.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class HeliumDrillsPatch : MonoBehaviour
    {
        // Доля эффективности бура по руде: 1,5 у большого стокового бура даёт 0,109, то есть 1 000 единиц за 10 кербинских
        // дней в «море» (5 %) с инженером 3★ без перегрева (решено автором 2026-12-23). Малый бур во столько же раз слабее.
        private const float Share = 0.0726f;

        private void Start()
        {
            int drills = 0, scanners = 0;
            foreach (AvailablePart info in PartLoader.LoadedPartsList)
            {
                try
                {
                    if (info.partPrefab == null || info.partConfig == null) continue;
                    foreach (ConfigNode module in info.partConfig.GetNodes("MODULE"))
                    {
                        if (module.GetValue("ResourceName") != "Ore") continue;
                        string name = module.GetValue("name");
                        if (name == "ModuleResourceHarvester" && module.GetValue("HarvesterType") == "0")
                        {
                            Add(info.partPrefab, Drill(module));
                            drills++;
                        }
                        else if (name == "ModuleResourceScanner")
                        {
                            ConfigNode scanner = module.CreateCopy();
                            scanner.SetValue("ResourceName", KerbIgniHeliumStore.Resource);
                            Add(info.partPrefab, scanner);
                            scanners++;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("[KerbIgni] Гелий-3 не добавлен детали " + info.name + ": " + e);
                }
            }
            Debug.Log("[KerbIgni] Гелий-3: буров " + drills + ", сканеров " + scanners);
        }

        private static ConfigNode Drill(ConfigNode ore)
        {
            ConfigNode node = ore.CreateCopy();
            node.SetValue("name", nameof(KerbIgniHeliumHarvester));
            node.SetValue("ResourceName", KerbIgniHeliumStore.Resource);
            float efficiency = float.Parse(node.GetValue("Efficiency"), CultureInfo.InvariantCulture);
            node.SetValue("Efficiency", (efficiency * Share).ToString("R", CultureInfo.InvariantCulture), true);
            // Порог малого бура 2,5 % выше залежей вне «морей».
            node.SetValue("HarvestThreshold", "0", true);
            node.SetValue("ConverterName", Loc.Blueprints("HeliumDrill", "Helium-3 harvester"), true);
            node.SetValue("StartActionName", Loc.Blueprints("HeliumStart", "Start helium-3 harvester"), true);
            node.SetValue("StopActionName", Loc.Blueprints("HeliumStop", "Stop helium-3 harvester"), true);
            node.SetValue("ToggleActionName", Loc.Blueprints("HeliumToggle", "Toggle helium-3 harvester"), true);
            return node;
        }

        private static void Add(Part prefab, ConfigNode node)
        {
            PartModule module = prefab.AddModule(node, true);
            if (module == null) throw new InvalidOperationException("модуль " + node.GetValue("name") + " не добавлен");
        }
    }

    /// <summary>
    /// Стоковый бур на гелий-3. Свой класс ради одного: до узла «Добыча гелия-3» его кнопок и действий нет.
    /// </summary>
    public class KerbIgniHeliumHarvester : ModuleResourceHarvester
    {
        private bool _locked;

        public override void OnStart(StartState state)
        {
            base.OnStart(state);
            _locked = !BlueprintsPatch.IsResearched(BlueprintsPatch.HeliumId);
            Hide();
        }

        // Стоковый модуль сам включает кнопку пуска, поэтому прячем после него.
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            Hide();
        }

        private void Hide()
        {
            if (!_locked) return;
            foreach (BaseEvent e in Events) e.active = false;
            foreach (BaseAction a in Actions) a.active = false;
            foreach (BaseField f in Fields) f.guiActive = f.guiActiveEditor = false;
        }
    }
}
