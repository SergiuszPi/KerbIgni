using System;
using System.Collections.Generic;
using KSP.Localization;
using KSP.UI.Screens;
using PreFlightTests;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Детали «Чертежей» в инженерном отчёте цеха (2026-12-23, по слову автора): до этого отчёт молчал, и игрок узнавал о
    /// токе для Хранилища и об охлаждении реактора уже в полёте. Тексты - Localization/IgniReport.cfg. Отчёт перечитывает
    /// заголовок и текст после каждой правки корабля, поэтому в них живые числа.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class DesignChecks : MonoBehaviour
    {
        // Отчёт создаётся заново в каждом цехе, порядок с этим аддоном не определён: ждём события, а готовый берём сразу.
        private EngineersReport _filled;

        private void Awake() => GameEvents.onGUIEngineersReportReady.Add(Fill);

        private void Start()
        {
            if (EngineersReport.Ready) Fill();
        }

        private void OnDestroy() => GameEvents.onGUIEngineersReportReady.Remove(Fill);

        private void Fill()
        {
            EngineersReport report = EngineersReport.Instance;
            if (report == null || report == _filled) return;
            _filled = report;
            // По важности: Хранилище без тока за час уносит весь корабль, реактор без радиаторов - через шесть часов и только себя.
            report.AddTest(new StoragePower());
            report.AddTest(new ReactorNoCooling());
            report.AddTest(new ReactorWeakCooling());
            report.AddTest(new HeliumStock());
            report.AddTest(new PowerBudget());
            report.AddTest(new DriveInAtmosphere());
        }
    }

    /// <summary>Общее у проверок: ключ текста, числа для него и детали, которые отчёт подсветит.</summary>
    internal abstract class DesignCheck : DesignConcernBase
    {
        private readonly string _key;
        private readonly DesignConcernSeverity _severity;
        protected readonly List<Part> Affected = new List<Part>();
        protected string First = "", Second = "";

        protected DesignCheck(string key, DesignConcernSeverity severity)
        {
            _key = key;
            _severity = severity;
        }

        /// <summary>Есть ли замечание. Affected уже пуст.</summary>
        protected abstract bool Bad(List<Part> parts);

        // Игра ждёт true, когда всё в порядке.
        public override bool TestCondition()
        {
            Affected.Clear();
            try
            {
                ShipConstruct ship = EditorLogic.fetch == null ? null : EditorLogic.fetch.ship;
                return ship == null || !Bad(ship.parts);
            }
            catch (Exception e)
            {
                // Исключение здесь остановило бы весь отчёт, стоковые проверки тоже.
                Debug.LogError("[KerbIgni] Проверка отчёта " + _key + ": " + e);
                return true;
            }
        }

        public override string GetConcernTitle() => Localizer.Format("#LOC_KerbIgni_Report_" + _key + "Title", First, Second);

        public override string GetConcernDescription() => Localizer.Format("#LOC_KerbIgni_Report_" + _key + "Text", First, Second);

        public override DesignConcernSeverity GetSeverity() => _severity;

        public override EditorFacilities GetEditorFacilities() => EditorFacilities.ALL;

        public override List<Part> GetAffectedParts() => Affected;

        protected static string Number(double value) => Math.Floor(value + 0.001).ToString("0");
    }

    /// <summary>Ток на корабле в секунду: что дают источники и что берут детали «Чертежей».</summary>
    internal static class ShipPower
    {
        /// <summary>
        /// Источники, которые работают без тяги. Генератора двигателя здесь нет: на пассивном полёте он молчит, а Хранилище
        /// берёт ток всегда. Реактор - в долю своего охлаждения: столько он даёт после первого часа.
        /// </summary>
        public static double Supply(List<Part> parts)
        {
            double sum = 0;
            foreach (Part part in parts)
            {
                // Генератор стартовых креплений остаётся на столе.
                if (part.FindModuleImplementing<LaunchClamp>() != null) continue;
                if (IsFuelled(part)) sum += KerbIgniReactor.Power * KerbIgniReactor.CoolingShare(part, parts, true);
                foreach (PartModule module in part.Modules)
                {
                    if (module is ModuleGenerator generator)
                    {
                        foreach (ModuleResource output in generator.resHandler.outputResources)
                            if (output.name == "ElectricCharge") sum += output.rate;
                    }
                    else if (module is ModuleDeployableSolarPanel panel)
                    {
                        if (panel.resourceName == "ElectricCharge") sum += panel.chargeRate;
                    }
                    else if (module is BaseConverter converter)
                    {
                        foreach (ResourceRatio output in converter.outputList)
                            if (output.ResourceName == "ElectricCharge") sum += output.Ratio;
                    }
                }
            }
            return sum;
        }

        /// <summary>
        /// Реактор, залитый в цехе. Для охлаждения склад не важен: до 2026-12-23 при пустом складе отчёт писал только про
        /// гелий и молчал о радиаторах, и игрок узнал бы о них, лишь добыв гелий.
        /// </summary>
        public static bool IsLoaded(Part part)
        {
            if (part.FindModuleImplementing<KerbIgniReactor>() == null) return false;
            PartResource fuel = part.Resources.Get(KerbIgniReactor.Fuel);
            return fuel != null && fuel.amount > 0;
        }

        /// <summary>Реактор, который будет работать: в карьере при пустом складе он уедет на старт без гелия.</summary>
        public static bool IsFuelled(Part part)
        {
            if (!IsLoaded(part)) return false;
            KerbIgniHeliumStore store = KerbIgniHeliumStore.Instance;
            return !KerbIgniHeliumStore.Limited || store == null || store.stock > 0;
        }

        public static List<Part> Storages(List<Part> parts)
        {
            var found = new List<Part>();
            foreach (Part part in parts)
            {
                var tank = part.FindModuleImplementing<KerbIgniContainment>();
                // Пустое тока не берёт.
                if (tank != null && tank.Antimatter > 0) found.Add(part);
            }
            return found;
        }
    }

    /// <summary>Тока не хватает даже на удержание антиматерии.</summary>
    internal sealed class StoragePower : DesignCheck
    {
        public StoragePower() : base("Storage", DesignConcernSeverity.CRITICAL) { }

        protected override bool Bad(List<Part> parts)
        {
            Affected.AddRange(ShipPower.Storages(parts));
            if (Affected.Count == 0) return false;
            double need = Affected.Count * KerbIgniContainmentSystem.Hold, supply = ShipPower.Supply(parts);
            First = Number(need);
            Second = Number(supply);
            return supply < need - 0.01;
        }
    }

    /// <summary>У заправленного реактора нет ни одного радиатора: единственный случай, когда он взрывается.</summary>
    internal sealed class ReactorNoCooling : DesignCheck
    {
        public ReactorNoCooling() : base("NoCooling", DesignConcernSeverity.CRITICAL) { }

        protected override bool Bad(List<Part> parts)
        {
            foreach (Part part in parts)
                if (ShipPower.IsLoaded(part) && KerbIgniReactor.CoolingShare(part, parts, true) <= 0) Affected.Add(part);
            return Affected.Count > 0;
        }
    }

    /// <summary>Радиаторы есть, но отводят не всё: взрыва не будет, выработка упадёт до этой доли.</summary>
    internal sealed class ReactorWeakCooling : DesignCheck
    {
        public ReactorWeakCooling() : base("WeakCooling", DesignConcernSeverity.WARNING) { }

        protected override bool Bad(List<Part> parts)
        {
            double worst = 1;
            foreach (Part part in parts)
            {
                if (!ShipPower.IsLoaded(part)) continue;
                double share = KerbIgniReactor.CoolingShare(part, parts, true);
                if (share <= 0 || share >= 0.999) continue;
                Affected.Add(part);
                worst = Math.Min(worst, share);
            }
            First = Number(worst * 100);
            Second = Number(worst * KerbIgniReactor.Power);
            return Affected.Count > 0;
        }
    }

    /// <summary>В карьере гелия на складе меньше, чем залито в баки и реакторы: недостачу уберут при выкатывании.</summary>
    internal sealed class HeliumStock : DesignCheck
    {
        public HeliumStock() : base("Helium", DesignConcernSeverity.WARNING) { }

        protected override bool Bad(List<Part> parts)
        {
            KerbIgniHeliumStore store = KerbIgniHeliumStore.Instance;
            if (!KerbIgniHeliumStore.Limited || store == null) return false;
            double wanted = 0;
            foreach (Part part in parts)
            {
                double amount = Amount(part, KerbIgniHeliumStore.Resource) + Amount(part, KerbIgniReactor.Fuel);
                if (amount <= 0) continue;
                Affected.Add(part);
                wanted += amount;
            }
            First = Number(wanted);
            Second = Number(store.stock);
            return wanted - store.stock >= 0.5;
        }

        private static double Amount(Part part, string name)
        {
            PartResource resource = part.Resources.Get(name);
            return resource == null ? 0 : resource.amount;
        }
    }

    /// <summary>
    /// На Хранилище тока хватает, а вместе с гравитацией или конвертером - нет. Из этих двух берётся больший: гравитация
    /// работает вдали от планет, а руду для конвертера добывают на них.
    /// </summary>
    internal sealed class PowerBudget : DesignCheck
    {
        public PowerBudget() : base("Power", DesignConcernSeverity.WARNING) { }

        protected override bool Bad(List<Part> parts)
        {
            double hold = ShipPower.Storages(parts).Count * KerbIgniContainmentSystem.Hold, gravity = 0, converters = 0;
            foreach (Part part in parts)
            {
                if (part.FindModuleImplementing<KerbIgniGravity>() != null)
                {
                    // Второй генератор на корабле ничего не добавляет, включают один.
                    gravity = KerbIgniGravitySystem.Power;
                    Affected.Add(part);
                    continue;
                }
                var converter = part.FindModuleImplementing<BaseConverter>();
                if (converter == null || !Makes(converter, "KerbIgniAntimatter")) continue;
                foreach (ResourceRatio input in converter.inputList)
                    if (input.ResourceName == "ElectricCharge") converters += input.Ratio;
                Affected.Add(part);
            }
            if (Affected.Count == 0) return false;
            double need = hold + Math.Max(gravity, converters), supply = ShipPower.Supply(parts);
            First = Number(need);
            Second = Number(supply);
            // Нехватка на само Хранилище - отдельная, более серьёзная строка.
            return supply < need - 0.01 && supply >= hold - 0.01;
        }

        private static bool Makes(BaseConverter converter, string name)
        {
            foreach (ResourceRatio output in converter.outputList)
                if (output.ResourceName == name) return true;
            return false;
        }
    }

    /// <summary>Кроме двигателя антиматерии, на корабле нет ни одного: с Кербина такой не взлетит.</summary>
    internal sealed class DriveInAtmosphere : DesignCheck
    {
        public DriveInAtmosphere() : base("Drive", DesignConcernSeverity.WARNING) { }

        protected override bool Bad(List<Part> parts)
        {
            bool other = false;
            foreach (Part part in parts)
            {
                if (part.FindModuleImplementing<KerbIgniVacuumEngine>() != null) Affected.Add(part);
                else if (part.FindModuleImplementing<ModuleEngines>() != null) other = true;
            }
            return Affected.Count > 0 && !other;
        }
    }
}
