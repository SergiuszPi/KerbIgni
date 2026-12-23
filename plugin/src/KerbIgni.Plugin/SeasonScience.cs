using System;
using System.Collections.Generic;
using KSP.Localization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Наука сезона без дополнений (этап 15, 2026-12-23): кербонавт берёт образец свежей глыбы, экипаж докладывает об
    /// извержении с земли и с низкой орбиты. Кнопки добавляются в меню самих деталей на ходу: патчей ModuleManager у Игни
    /// нет, а свой модуль на чужих деталях остался бы в сохранениях. Данные ложатся в обычное хранилище кабины или скафандра,
    /// дальше их ведёт игра. Повторный сезон ничего не добавляет: предмет науки один на все годы, и у него есть потолок.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class SeasonScience : MonoBehaviour
    {
        private const float Interval = 0.5f;

        private readonly List<BaseEvent> _shown = new List<BaseEvent>();
        private float _next;

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Interval;

            foreach (BaseEvent button in _shown) button.active = false;
            _shown.Clear();
            Vessel vessel = FlightGlobals.ready ? FlightGlobals.ActiveVessel : null;
            if (vessel == null || !vessel.loaded || vessel.mainBody.bodyName != "Igni" || SeasonNow.Strength <= 0) return;

            if (vessel.isEVA)
            {
                Part kerbal = vessel.rootPart;
                if (HasCrew(kerbal) && Boulder(vessel) != null && Missing(ScienceRules.Sample, vessel, out _, out _))
                    Show(kerbal, ScienceRules.Sample, () => Take(kerbal, ScienceRules.Sample, ScienceRules.SampleTransmit));
                return;
            }
            if (!Erupts(vessel) || !Missing(ScienceRules.Report, vessel, out _, out _)
                || Container(vessel.rootPart) == null) return;
            foreach (Part part in vessel.parts)
                // Кербонавт в открытом кресле - тоже деталь с экипажем, но доклад ведут из кабины.
                if (HasCrew(part) && part.FindModuleImplementing<KerbalEVA>() == null)
                {
                    Part cabin = part;
                    Show(cabin, ScienceRules.Report, () => Take(cabin, ScienceRules.Report, ScienceRules.ReportTransmit));
                }
        }

        // Туристы науку не ведут, как и в самой игре.
        private static bool HasCrew(Part part) => part != null && part.protoModuleCrew.Exists(c => c.type == ProtoCrewMember.KerbalType.Crew);

        private static bool Erupts(Vessel vessel)
            => ScienceRules.Eruption(SeasonNow.Strength, vessel.Landed, SeasonNow.FromVolcano(vessel, out _, out _));

        // Свежая глыба, до которой кербонавт дотянется.
        private static HotBoulder Boulder(Vessel kerbal)
        {
            if (!kerbal.Landed) return null;
            foreach (HotBoulder boulder in HotBoulder.Known)
                if (boulder.Shown && ScienceRules.Fresh(SeasonNow.Strength, boulder.Freshness)
                    && (boulder.Position - kerbal.CoMD).magnitude <= boulder.Size / 2 + ScienceRules.Reach) return boulder;
            return null;
        }

        // Опыт здесь проводится, и таких данных на борту ещё нет. Предмет науки один на планету и положение: ни биома, ни года
        // в нём нет. Имя собрано так же, как в конструкторе ScienceSubject: GetExperimentSubject завёл бы в архиве игрока
        // пустую запись от одного показа кнопки.
        private static bool Missing(string id, Vessel vessel, out ScienceExperiment experiment, out ExperimentSituations situation)
        {
            experiment = ResearchAndDevelopment.GetExperiment(id);
            situation = ScienceUtil.GetExperimentSituation(vessel);
            return experiment != null && experiment.IsAvailableWhile(situation, vessel.mainBody)
                && !Carried(vessel, id + "@" + vessel.mainBody.name + situation);
        }

        private static bool Carried(Vessel vessel, string subject)
        {
            foreach (IScienceDataContainer holder in vessel.FindPartModulesImplementing<IScienceDataContainer>())
                foreach (ScienceData data in holder.GetData())
                    if (data != null && data.subjectID == subject) return true;
            return false;
        }

        // Своё хранилище детали, а у кабины без него - любое на аппарате.
        private static ModuleScienceContainer Container(Part part)
        {
            ModuleScienceContainer own = part.FindModuleImplementing<ModuleScienceContainer>();
            if (own != null) return own;
            List<ModuleScienceContainer> all = part.vessel.FindPartModulesImplementing<ModuleScienceContainer>();
            return all.Count > 0 ? all[0] : null;
        }

        private void Show(Part part, string id, BaseEventDelegate click)
        {
            BaseEvent button = part.Events.Contains(id) ? part.Events[id] : null;
            if (button == null)
            {
                string name = id == ScienceRules.Sample ? "#LOC_KerbIgni_Season_SampleAction" : "#LOC_KerbIgni_Season_ReportAction";
                // isPersistent остаётся false: в сохранение кнопка не попадает.
                button = new BaseEvent(part.Events, id, click, new KSPEvent { guiActive = true, guiName = Localizer.Format(name) });
                part.Events.Add(button);
            }
            button.active = true;
            _shown.Add(button);
        }

        // Меню могло остаться открытым с прошлой проверки: условие смотрится ещё раз.
        private static void Take(Part part, string id, float transmit)
        {
            Vessel vessel = part.vessel;
            bool allowed = vessel != null && (id == ScienceRules.Sample ? Boulder(vessel) != null : Erupts(vessel));
            if (!allowed || !Missing(id, vessel, out ScienceExperiment experiment, out ExperimentSituations situation)) return;
            ScienceSubject subject = ResearchAndDevelopment.GetExperimentSubject(experiment, situation, vessel.mainBody, "", "");
            ModuleScienceContainer container = Container(part);
            var data = new ScienceData(experiment.baseValue * experiment.dataScale, transmit, 0, subject.id, subject.title);
            if (container == null || !container.AddData(data)) return;
            Debug.Log("[KerbIgni] Наука сезона: " + subject.id);
            // Обычное окно доклада: оставить, передать, в лабораторию или выбросить.
            container.ReviewDataItem(data);
        }
    }
}
