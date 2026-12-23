using System;
using KSP.Localization;
using KSP.UI.Screens;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Открытие «Чертежей» (решено автором 2026-12-17): только кербонавт на EVA внутри корабля; аппарат чертежей не
    /// найдёт. Нужно быть не дальше VaultReach по горизонтали от кристалла-накопителя в хранилище за разломом, на палубе или под ней. Было (2026-12-22):
    /// хватало 150 м по земле от середины, и заходить в корабль было незачем (замечено автором). Отметка в сохранении -
    /// состояние узла (блок Tech).
    /// С 2026-12-22 здесь выдаются только данные доклада, узел открывается после передачи или возвращения (Blueprints.cs).
    /// Проверка раз в секунду, пока чертежи не найдены.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class BlueprintsFinder : MonoBehaviour
    {
        // Середина хранилища в осях модели корабля: кристалл в ShipModel.Interior стоит на палубе (0, 2,4, 6).
        private static readonly Vector3 Vault = new Vector3(0, 3.4f, 6);
        // По горизонтали, м. 2026-12-22: было 6 м по прямой, а кристалл в 6 м над грунтом (корабль поднят на 3 м), и
        // кербонавту под палубой сообщение не приходило вовсе (снимок автора).
        private const float VaultReach = 12;
        // Выше этого в осях корабля - уже крыша, а не нутро.
        private const float VaultCeiling = 9;

        private static bool InVault(Vector3 local)
            => local.y < VaultCeiling && new Vector2(local.x - Vault.x, local.z - Vault.z).magnitude <= VaultReach;
        // Только если корабль не построился: тогда хватает быть у места развалин, иначе чертежи не найти вовсе.
        private const double Radius = 150;
        private const string BodyName = "Igni";
        private float _next;
        private bool _done;
        // Сколько секунд подряд кербонавт в хранилище. 2026-12-22: после телепорта узел открылся в ту же секунду, до постройки
        // корабля, и надпись на экране автор не увидел. Теперь ждём корабль и пару секунд, а сообщение дублируется в почту.
        private int _near;
        private bool _given;
        private const int Settle = 2, NoShip = 20;

        private bool AtVault(Vessel vessel, out bool built)
        {
            GameObject ship = GameObject.Find(RuinsShip.ObjectName);
            built = ship != null;
            return built
                ? InVault(ship.transform.InverseTransformPoint(vessel.transform.position))
                : RuinsSite.SurfaceDistance(vessel.mainBody.Radius, vessel.latitude, vessel.longitude) <= Radius;
        }

        // Чертежи не открываются сразу: кербонавт получает данные, о которых надо доложить, как о пробе или докладе экипажа.
        private static void Report(Vessel vessel)
        {
            ScienceExperiment experiment = ResearchAndDevelopment.GetExperiment(BlueprintsPatch.BlueprintsId);
            ModuleScienceContainer container = vessel.rootPart.FindModuleImplementing<ModuleScienceContainer>();
            if (experiment == null || container == null)
            {
                Debug.LogError("[KerbIgni] Доклад о чертежах не выдан: нет эксперимента или хранилища данных у кербонавта");
                return;
            }
            ScienceSubject subject = ResearchAndDevelopment.GetExperimentSubject(experiment, ExperimentSituations.SrfLanded,
                vessel.mainBody, "", "");
            if (Carried(subject.id)) return;
            var data = new ScienceData(experiment.baseValue * experiment.dataScale, 1, 0, subject.id, subject.title);
            if (!container.AddData(data)) return;
            // Окна передачи снаружи нет (решено автором 2026-12-22): кербонавт возвращается в аппарат и передаёт оттуда.
            Debug.Log("[KerbIgni] Чертежи найдены: " + vessel.vesselName + " в хранилище, данные ждут доклада");
            StoryVoice.Say(StoryVoice.Plans);
            Announce(Loc.Blueprints("Found", "There are starship plans in the wreck. Get back into your craft and transmit the data."));
        }

        // Данные уже у кого-то из аппаратов рядом: кербонавт сходил в кабину и вышел снова.
        private static bool Carried(string subjectId)
        {
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
                foreach (IScienceDataContainer holder in v.FindPartModulesImplementing<IScienceDataContainer>())
                    foreach (ScienceData data in holder.GetData())
                        if (data.subjectID == subjectId) return true;
            return false;
        }

        /// <summary>Надпись на экране и то же сообщение в почте игры.</summary>
        public static void Announce(string text, string title = null)
        {
            ScreenMessages.PostScreenMessage(text, 15f, ScreenMessageStyle.UPPER_CENTER);
            if (MessageSystem.Instance != null)
                MessageSystem.Instance.AddMessage(new MessageSystem.Message(title ?? Loc.Blueprints("BlueprintsTitle", "Blueprints"),
                    text, MessageSystemButton.MessageButtonColor.GREEN, MessageSystemButton.ButtonIcons.ACHIEVE), true);
        }

        private void Update()
        {
            if (_done || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                if (!RuinsSite.Chosen) { _done = true; return; }
                if (BlueprintsPatch.IsUnlocked()) { _done = true; return; }
                Vessel vessel = FlightGlobals.ActiveVessel;
                bool built = false;
                if (vessel == null || !vessel.isEVA || vessel.packed || vessel.mainBody == null || vessel.mainBody.bodyName != BodyName
                    || !AtVault(vessel, out built))
                {
                    _near = 0;
                    _given = false;
                    return;
                }
                _near++;
                // Без корабля ждём дольше: если он не построится, чертежи всё равно должны найтись.
                if (_given || _near < (built ? Settle : NoShip)) return;
                // Второй раз за один заход окно не открывается: иначе «Сбросить» возвращало бы его тут же.
                _given = true;
                Report(vessel);
            }
            catch (Exception e)
            {
                _done = true;
                Debug.LogError("[KerbIgni] Поиск чертежей остановлен: " + e);
            }
        }
    }
}
