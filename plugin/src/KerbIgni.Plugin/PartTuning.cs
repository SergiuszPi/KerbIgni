using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Числа трёх деталей звездолёта, которые игрок меняет в панели (2026-12-22). Исходные значения берутся из конфигов
    /// деталей (одно место правды), записанные лежат в PluginData/parts_tuned.txt и применяются при запуске игры.
    /// Числа ставятся в префабы и в уже созданные детали, поэтому перезапуск после «Записать» не нужен.
    /// </summary>
    internal static class PartTuning
    {
        public const string FileName = "parts_tuned.txt";

        private const string DriveName = "kerbIgniDrive";
        private const string TankName = "kerbIgniTank";
        private const string ConverterName = "kerbIgniConverter";
        private const string Fuel = "KerbIgniAntimatter";

        public sealed class Field
        {
            public string Part, Key, Label;
            public float Min, Value, Default;
            public Func<AvailablePart, float> Read;
        }

        private static Field[] _fields;

        public static readonly string[] Parts = { DriveName, TankName, ConverterName };

        /// <summary>Поля всех деталей или null, пока игра не загрузила детали и ресурс.</summary>
        public static Field[] Fields
        {
            get
            {
                if (_fields != null) return _fields;
                if (PartLoader.getPartInfoByName(DriveName) == null || PartLoader.getPartInfoByName(TankName) == null
                    || PartLoader.getPartInfoByName(ConverterName) == null || Definition == null) return null;
                Field[] fields = Create();
                try
                {
                    foreach (Field f in fields) f.Value = f.Default = f.Read(PartLoader.getPartInfoByName(f.Part));
                }
                catch (Exception e)
                {
                    Debug.LogError("[KerbIgni] Числа деталей звездолёта не прочитаны: " + e);
                    return null;
                }
                return _fields = fields;
            }
        }

        private static PartResourceDefinition Definition => PartResourceLibrary.Instance.GetDefinition(Fuel);

        private static Field F(string part, string key, string label, float min, Func<AvailablePart, float> read)
            => new Field { Part = part, Key = key, Label = Loc.T("parts_" + key, label), Min = min, Read = read };

        // Min - наименьшее допустимое: ноль у массы, тяги, импульса и ёмкости ломает расчёты игры.
        private static Field[] Create() => new[]
        {
            F(DriveName, "mass", "Масса, т", 0.01f, a => a.partPrefab.mass),
            F(DriveName, "thrust", "Тяга в вакууме, кН", 0.1f, a => Engine(a.partPrefab).maxThrust),
            F(DriveName, "isp", "Удельный импульс, с", 1, a => Engine(a.partPrefab).atmosphereCurve.Evaluate(0)),
            F(DriveName, "power", "Ток от двигателя, /с", 0, a => (float)Power(a.partPrefab).rate),
            F(DriveName, "price", "Цена детали", 0, a => a.cost),
            F(DriveName, "entry", "Открытие детали", 0, a => a.entryCost),

            F(TankName, "mass", "Масса, т", 0.01f, a => a.partPrefab.mass),
            F(TankName, "capacity", "Антиматерии, ед.", 1, a => (float)a.partPrefab.Resources[Fuel].maxAmount),
            F(TankName, "dryprice", "Цена пустого", 0,
                a => a.cost - (float)a.partPrefab.Resources[Fuel].maxAmount * Definition.unitCost),
            F(TankName, "unitprice", "Цена единицы антиматерии", 0, a => Definition.unitCost),
            F(TankName, "crash", "Прочность к удару, м/с", 1, a => a.partPrefab.crashTolerance),
            F(TankName, "entry", "Открытие детали", 0, a => a.entryCost),

            F(ConverterName, "mass", "Масса, т", 0.01f, a => a.partPrefab.mass),
            F(ConverterName, "ore", "Руда, /с", 0.001f, a => Ratio(Converter(a.partPrefab).inputList, "Ore")),
            F(ConverterName, "ec", "Электричество, /с", 0, a => Ratio(Converter(a.partPrefab).inputList, "ElectricCharge")),
            F(ConverterName, "output", "Антиматерии на выходе, ед./с", 0.001f, a => Ratio(Converter(a.partPrefab).outputList, Fuel)),
            F(ConverterName, "price", "Цена детали", 0, a => a.cost),
            F(ConverterName, "entry", "Открытие детали", 0, a => a.entryCost),
        };

        private static ModuleEngines Engine(Part p) => p.FindModuleImplementing<ModuleEngines>();

        private static ModuleResourceConverter Converter(Part p) => p.FindModuleImplementing<ModuleResourceConverter>();

        private static ModuleResource Power(Part p)
            => p.FindModuleImplementing<ModuleAlternator>().resHandler.outputResources[0];

        private static float Ratio(List<ResourceRatio> list, string name)
        {
            foreach (ResourceRatio r in list)
                if (r.ResourceName == name) return (float)r.Ratio;
            throw new InvalidOperationException("в конвертере нет ресурса " + name);
        }

        private static void SetRatio(List<ResourceRatio> list, string name, float value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                ResourceRatio r = list[i];
                if (r.ResourceName != name) continue;
                r.Ratio = value;
                list[i] = r;
            }
        }

        private static float Value(string part, string key)
        {
            foreach (Field f in _fields)
                if (f.Part == part && f.Key == key) return f.Value;
            throw new ArgumentException(part + "." + key);
        }

        /// <summary>Применяет числа полей к префабам, ценам, подсказкам и деталям на сцене.</summary>
        public static void Apply()
        {
            if (Fields == null) return;
            typeof(PartResourceDefinition).GetField("_unitCost", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(Definition, Value(TankName, "unitprice"));

            foreach (string name in Parts)
            {
                AvailablePart info = PartLoader.getPartInfoByName(name);
                ApplyTo(info.partPrefab, name);
                info.cost = name == TankName
                    ? Value(name, "dryprice") + Value(name, "capacity") * Value(name, "unitprice")
                    : Value(name, "price");
                info.SetEntryCost(Mathf.RoundToInt(Value(name, "entry")));
                RebuildTooltip(info);
            }

            foreach (Part part in UnityEngine.Object.FindObjectsOfType<Part>())
                if (part.partInfo != null && Array.IndexOf(Parts, part.partInfo.name) >= 0) ApplyTo(part, part.partInfo.name);

            // Без события цех и расчёт дельты-v держат старые массу и цену до следующей правки корабля.
            if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch != null)
                GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null)
                GameEvents.onVesselWasModified.Fire(FlightGlobals.ActiveVessel);
        }

        private static void ApplyTo(Part part, string name)
        {
            part.mass = part.prefabMass = Value(name, "mass");
            if (name == DriveName)
            {
                ModuleEngines engine = Engine(part);
                engine.maxThrust = Value(name, "thrust");
                var curve = new FloatCurve();
                curve.Add(0, Value(name, "isp"));
                engine.atmosphereCurve = curve;
                // Расход игра считает из тяги и импульса один раз, при загрузке конфига.
                engine.maxFuelFlow = engine.maxThrust / (Value(name, "isp") * engine.g);
                Power(part).rate = Value(name, "power");
            }
            else if (name == TankName)
            {
                part.crashTolerance = Value(name, "crash");
                PartResource resource = part.Resources[Fuel];
                if (resource == null) return;
                // Доля заправки сохраняется: полный бак остаётся полным, слитый - пустым.
                double fill = resource.maxAmount > 0 ? resource.amount / resource.maxAmount : 1;
                resource.maxAmount = Value(name, "capacity");
                resource.amount = resource.maxAmount * fill;
            }
            else
            {
                ModuleResourceConverter converter = Converter(part);
                SetRatio(converter.inputList, "Ore", Value(name, "ore"));
                SetRatio(converter.inputList, "ElectricCharge", Value(name, "ec"));
                SetRatio(converter.outputList, Fuel, Value(name, "output"));
                // Игра держит собранный из списков рецепт; без сброса конвертер работал бы по старым числам.
                typeof(ModuleResourceConverter).GetField("_recipe", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(converter, null);
            }
        }

        // Подсказка в списке деталей собрана при загрузке игры; собираем тем же методом игры.
        private static void RebuildTooltip(AvailablePart info)
        {
            try
            {
                MethodInfo compile = typeof(PartLoader).GetMethod("CompilePartInfo",
                    BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                info.moduleInfos.Clear();
                info.resourceInfos.Clear();
                compile.Invoke(compile.IsStatic ? null : PartLoader.Instance, new object[] { info, info.partPrefab });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[KerbIgni] Подсказка детали " + info.name + " не пересобрана: " + e);
            }
        }

        public static void LoadSaved()
        {
            if (!File.Exists(TunedFile.Path(FileName))) return;
            try
            {
                var values = TunedFile.ReadCurrent(FileName);
                if (Fields == null || values.Count == 0) return;
                int applied = 0;
                foreach (Field f in Fields)
                    if (values.TryGetValue(f.Part + "." + f.Key, out string text) && TunedFile.TryFloat(text, out float v)
                        && v >= f.Min)
                    {
                        f.Value = v;
                        applied++;
                    }
                Apply();
                Debug.Log("[KerbIgni] Сохранённые числа деталей " + FileName + ": применено " + applied);
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Сохранённые числа деталей не применились: " + e);
            }
        }

        // Пишутся только отличия от конфигов: остальное и после правки конфига в новой версии мода берётся из него.
        public static void Save()
        {
            var text = new StringBuilder(TunedFile.Header);
            foreach (Field f in Fields)
                if (f.Value != f.Default)
                    text.Append(f.Part).Append('.').Append(f.Key).Append(" = ")
                        .Append(f.Value.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                File.WriteAllText(TunedFile.Path(FileName), text.ToString(), new UTF8Encoding(false));
                ScreenMessages.PostScreenMessage(Loc.T("msg_saved", "Записано в PluginData/{0}", FileName), 4f);
            }
            catch (Exception e)
            {
                ScreenMessages.PostScreenMessage(Loc.T("msg_failed", "Не записалось: {0}", e.Message), 6f);
            }
            Debug.Log("[KerbIgni] Числа деталей:\n" + text);
        }
    }
}
