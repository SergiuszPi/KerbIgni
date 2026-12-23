using System;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Склад гелия-3 на Кербине (DEVELOPMENT.md §10): одно число в сохранении. Возвращённый аппарат отдаёт гелий на склад,
    /// новый корабль берёт его только оттуда. В песочнице склада нет. Списание - по OnVesselRollout: игра шлёт его до
    /// копии для «Вернуться к запуску», поэтому этот возврат не списывает второй раз, а возврат в цех берёт состояние до
    /// выкатывания и гелий на складе снова есть.
    /// </summary>
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.SPACECENTER, GameScenes.FLIGHT,
        GameScenes.TRACKSTATION, GameScenes.EDITOR)]
    public class KerbIgniHeliumStore : ScenarioModule
    {
        public const string Resource = "KerbIgniHelium3";

        [KSPField(isPersistant = true)]
        public double stock;

        public static KerbIgniHeliumStore Instance { get; private set; }

        public static bool Limited => HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode != Game.Modes.SANDBOX;

        public override void OnAwake()
        {
            Instance = this;
            GameEvents.onVesselRecovered.Add(Recovered);
            GameEvents.OnVesselRollout.Add(Rollout);
        }

        private void OnDestroy()
        {
            GameEvents.onVesselRecovered.Remove(Recovered);
            GameEvents.OnVesselRollout.Remove(Rollout);
            if (Instance == this) Instance = null;
        }

        private void Recovered(ProtoVessel vessel, bool quick)
        {
            try
            {
                if (!Limited || vessel == null) return;
                double got = 0;
                foreach (ProtoPartSnapshot part in vessel.protoPartSnapshots)
                    foreach (ProtoPartResourceSnapshot r in part.resources)
                        if (r.resourceName == Resource || r.resourceName == KerbIgniReactor.Fuel) got += r.amount;
                if (got < 0.5) return;
                stock += got;
                Say("HeliumReceived", "Helium-3 received: {0}. In storage: {1}.", got, stock);
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Гелий-3 с возвращённого аппарата не зачислен: " + e);
            }
        }

        // Части ShipConstruct здесь - уже части аппарата на старте, поэтому недостачу убираем прямо из их баков.
        private void Rollout(ShipConstruct ship)
        {
            try
            {
                if (!Limited || ship == null) return;
                double wanted = 0, loaded = 0;
                // Баки и реакторы берут из одного запаса.
                foreach (Part part in ship.parts)
                    foreach (string name in new[] { Resource, KerbIgniReactor.Fuel })
                    {
                        PartResource r = part.Resources[name];
                        if (r == null || r.amount <= 0) continue;
                        wanted += r.amount;
                        double take = Math.Min(r.amount, stock);
                        r.amount = take;
                        stock -= take;
                        loaded += take;
                    }
                if (wanted <= 0) return;
                Debug.Log("[KerbIgni] Гелий-3 со склада: " + loaded + " из " + wanted + ", осталось " + stock);
                if (wanted - loaded >= 0.5)
                    Say("HeliumShort", "Not enough helium-3 in storage: {0} of {1} loaded into the tanks.", loaded, wanted);
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Гелий-3 со склада не списан: " + e);
            }
        }

        private static void Say(string key, string fallback, double first, double second)
        {
            string text = Loc.Blueprints(key, fallback, Math.Floor(first).ToString("0"), Math.Floor(second).ToString("0"));
            ScreenMessages.PostScreenMessage(text, 8f);
            Debug.Log("[KerbIgni] " + text);
        }
    }

    /// <summary>Строка «На складе» в меню бака и реактора в сборочном цехе.</summary>
    public class KerbIgniHeliumTank : PartModule
    {
        [KSPField(guiActiveEditor = true, guiActive = false, guiName = "In storage")]
        public string inStorage = "";

        public override void OnStart(StartState state)
        {
            Fields["inStorage"].guiName = Loc.Blueprints("HeliumStock", "In storage");
            Fields["inStorage"].guiActiveEditor = KerbIgniHeliumStore.Limited;
        }

        private void Update()
        {
            KerbIgniHeliumStore store = KerbIgniHeliumStore.Instance;
            if (HighLogic.LoadedSceneIsEditor && store != null) inStorage = Math.Floor(store.stock).ToString("0");
        }
    }
}
