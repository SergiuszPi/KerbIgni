using System.Collections.Generic;
using Expansions;
using KSP.Localization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Делает объект Игни целью руки Breaking Ground (решено автором 2026-12-22: изучать то, что на планете уже стоит).
    /// Рука принимает любой коллайдер слоя рельефа с меткой «ROC» и компонентом ROC и проводит опыт ROCScience_вид
    /// (Config/IgniScan.cfg). Свои ROC_DEFINITION не годятся: игра расставляла бы свои модели, а не эти камни.
    /// </summary>
    internal static class ScanTarget
    {
        public const string Boulder = "KerbIgniBoulder", Slab = "KerbIgniSlab", Crystals = "KerbIgniCrystals",
            Spire = "KerbIgniSpire", Fumarole = "KerbIgniFumarole", Lava = "KerbIgniLava",
            // Только в сезон (SeasonScan).
            FreshBoulder = "KerbIgniFreshBoulder", Ash = "KerbIgniAsh";

        /// <summary>
        /// model - имя дочернего объекта: по нему игра считает точки прибора, points - точки внутри формы, в его осях.
        /// </summary>
        public static void Mark(GameObject target, string type, string model, List<Vector3> points)
        {
            // Без дополнения компонент удаляет себя сам, а метка без компонента сыпала бы в журнал.
            if (!ExpansionsLoader.IsExpansionInstalled("Serenity")) return;
            if (target.transform.Find(model) == null)
                new GameObject(model).transform.SetParent(target.transform, false);

            target.tag = "ROC";
            ROC roc = target.AddComponent<ROC>();
            roc.type = type;
            roc.displayName = Localizer.Format("#LOC_KerbIgni_Scan_" + type.Substring("KerbIgni".Length) + "Name");
            roc.modelName = model;
            roc.localSpaceScanPoints = points;
            roc.myCelestialBodies = new List<RocCBDefinition>();
            // Не мелкий и не подбираемый: кербонавту кнопка подбора не положена, а удар аппарата объект не взрывает.
            roc.smallROC = false;
            roc.canbetaken = false;
            roc.collisionThreshold = float.MaxValue;
        }

        /// <summary>Точки внутри камня или куста: середина и четыре по сторонам, выше земли.</summary>
        public static List<Vector3> Points(Bounds bounds)
        {
            float top = bounds.max.y, x = bounds.extents.x * 0.4f, z = bounds.extents.z * 0.4f;
            return new List<Vector3>
            {
                new Vector3(0, top * 0.2f, 0), new Vector3(0, top * 0.5f, 0),
                new Vector3(x, top * 0.3f, 0), new Vector3(-x, top * 0.3f, 0),
                new Vector3(0, top * 0.3f, z), new Vector3(0, top * 0.3f, -z)
            };
        }
    }
}
