using System;
using KSP.Localization;
using KSP.UI.Screens;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Открытие «Чертежей» (решено автором 2026-12-17): только кербонавт на EVA у места развалин; аппарат чертежей не
    /// найдёт. Место - RuinsSite.Latitude и Longitude, радиус Radius метров по поверхности (высота не считается;
    /// корабль вместе с двигателями лежит внутри этого радиуса). Отметка в сохранении - состояние узла (блок Tech).
    /// С 2026-12-22 здесь выдаются только данные доклада, узел открывается после передачи или возвращения (Blueprints.cs).
    /// Проверка раз в секунду, пока чертежи не найдены.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class BlueprintsFinder : MonoBehaviour
    {
        public const double Radius = 150;
        private const string BodyName = "Igni";
        private float _next;
        private bool _done;
        // Сколько секунд подряд кербонавт у развалин. 2026-12-22: после телепорта узел открылся в ту же секунду, до постройки
        // корабля, и надпись на экране автор не увидел. Теперь ждём корабль и пару секунд, а сообщение дублируется в почту.
        private int _near;
        private bool _given;
        private const int Settle = 3, NoShip = 20;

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
            Debug.Log("[KerbIgni] Чертежи найдены: " + vessel.vesselName + " у развалин, данные ждут доклада");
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
        public static void Announce(string text)
        {
            ScreenMessages.PostScreenMessage(text, 15f, ScreenMessageStyle.UPPER_CENTER);
            if (MessageSystem.Instance != null)
                MessageSystem.Instance.AddMessage(new MessageSystem.Message(Loc.Blueprints("BlueprintsTitle", "Blueprints"),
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
                if (vessel == null || !vessel.isEVA || vessel.packed || vessel.mainBody == null || vessel.mainBody.bodyName != BodyName
                    || RuinsSite.SurfaceDistance(vessel.mainBody.Radius, vessel.latitude, vessel.longitude) > Radius)
                {
                    _near = 0;
                    _given = false;
                    return;
                }
                _near++;
                // Без корабля ждём дольше: если он не построится, чертежи всё равно должны найтись.
                if (_given || _near < (GameObject.Find(RuinsShip.ObjectName) != null ? Settle : NoShip)) return;
                // Второй раз у тех же развалин окно не открывается: иначе «Сбросить» возвращало бы его тут же.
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
