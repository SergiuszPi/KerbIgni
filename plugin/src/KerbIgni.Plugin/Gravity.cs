using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KerbIgni
{
    /// <summary>
    /// Генератор силы тяжести (2026-12-23): выключатель и строка в меню детали. Ток, свечение и надписи считает
    /// KerbIgniGravitySystem на уровне аппарата: тяжесть на корабле одна, и второй генератор не должен брать ток.
    /// </summary>
    public class KerbIgniGravity : PartModule
    {
        [KSPField(isPersistant = true)]
        public bool switchedOn;

        [KSPField(guiActive = true, guiName = "#LOC_KerbIgni_Blueprints_GravityStatus")]
        public string status = "";

        [KSPEvent(guiActive = true, guiName = "#LOC_KerbIgni_Blueprints_GravityStart")]
        public void Toggle() => Set(!switchedOn);

        [KSPAction("#LOC_KerbIgni_Blueprints_GravityToggle")]
        public void ToggleAction(KSPActionParam param) => Set(!switchedOn);

        // Выключатель общий: иначе «Отключить» на одном генераторе ничего бы не меняло, пока включён другой.
        private void Set(bool on)
        {
            if (vessel == null) return;
            foreach (Part p in vessel.parts)
            {
                var other = p.FindModuleImplementing<KerbIgniGravity>();
                if (other != null) other.switchedOn = on;
            }
        }

        public void Show(string text)
        {
            status = text;
            Events["Toggle"].guiName = Loc.Blueprints(switchedOn ? "GravityStop" : "GravityStart",
                switchedOn ? "Отключить гравитацию" : "Включить гравитацию");
        }

        // Без этого заголовок подсказки в списке деталей игра делает из имени класса: «Kerb Igni Gravity» (замечено автором
        // 2026-12-23).
        public override string GetModuleDisplayName() => Loc.Blueprints("GravityPartTitle", "Gravity Generator");

        public override string GetInfo() => Loc.Blueprints("GravityInfo",
            "Электричество: 100 в секунду\nТолько вне сфер тяготения планет\nНаука по связи: +25 %");
    }

    public class KerbIgniGravitySystem : VesselModule
    {
        private const double Power = 100;
        public const float ScienceBonus = 0.25f;

        // Ток на грани хватает через раз: одиночный недобор тяжесть не выключает.
        private const double Patience = 1;

        private readonly List<KerbIgniGravity> _generators = new List<KerbIgniGravity>();
        private double _starved;
        private bool _lastSupply = true;
        private Glow _glow;

        /// <summary>Тяжесть сейчас работает: по этому начисляется прибавка к науке.</summary>
        public bool Working { get; private set; }

        public override Activation GetActivation() => Activation.LoadedVessels;

        public override void OnUnloadVessel() => Stop();

        private void OnDestroy() => Stop();

        private void Stop()
        {
            Working = false;
            _starved = 0;
            _lastSupply = true;
            if (_glow != null) _glow.Destroy();
            _glow = null;
        }

        private void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready || vessel == null || !vessel.loaded) return;

            _generators.Clear();
            bool on = false;
            foreach (Part p in vessel.parts)
            {
                var generator = p.FindModuleImplementing<KerbIgniGravity>();
                if (generator == null) continue;
                _generators.Add(generator);
                on |= generator.switchedOn;
            }
            if (_generators.Count == 0)
            {
                Stop();
                return;
            }

            // Вне сфер тяготения планет - значит, в сфере самой звезды; сфера спутника лежит внутри сферы планеты.
            bool deep = vessel.mainBody != null && vessel.mainBody.isStar;
            bool working = on && deep;
            if (working && !Draw(TimeWarp.fixedDeltaTime))
            {
                _starved += TimeWarp.fixedDeltaTime;
                // Выключатель сбрасывается: иначе при нехватке тяжесть мигала бы и сыпала надписями.
                if (_starved >= Patience)
                {
                    foreach (KerbIgniGravity generator in _generators) generator.switchedOn = false;
                    working = on = false;
                    Say("GravityNoPower", "Искусственная гравитация отключена. Нет тока, нет низа. Держите кружки.");
                    Working = false;
                }
            }
            else _starved = 0;

            if (working != Working)
            {
                Working = working;
                if (working) Say("GravityOn", "Искусственная гравитация включена");
                else Say("GravityOff", "Искусственная гравитация отключена");
            }

            string status = Working ? Loc.Blueprints("GravityOn", "Искусственная гравитация включена")
                : on && !deep ? Loc.Blueprints("GravityIdle", "Ждёт выхода из сферы тяготения планеты")
                : Loc.Blueprints("GravityOff", "Искусственная гравитация отключена");
            foreach (KerbIgniGravity generator in _generators) generator.Show(status);
        }

        private bool Draw(double dt)
        {
            Part source = _generators[0].part;
            int id = PartResourceLibrary.ElectricityHashcode;
            double amount, capacity, demand = Power * dt;
            source.GetConnectedResourceTotals(id, out amount, out capacity, true);
            double got = source.RequestResource(id, demand);

            // На ускорении времени шаг берёт больше, чем влезает в аккумуляторы, и при достаточных панелях вышла бы ложная
            // нехватка (как у тока хранилища): если запас успел наполниться, верим замеру в обычном времени.
            if (TimeWarp.CurrentRate > 1 && capacity > 0 && capacity < demand && got >= capacity * 0.9) return _lastSupply;

            return _lastSupply = got >= demand * 0.99;
        }

        private void Say(string key, string fallback)
        {
            if (vessel.isActiveVessel)
                ScreenMessages.PostScreenMessage(Loc.Blueprints(key, fallback), 6f, ScreenMessageStyle.UPPER_CENTER);
        }

        private void LateUpdate()
        {
            if (!Working || vessel == null || !vessel.loaded || vessel.rootPart == null)
            {
                if (_glow != null) _glow.Hide();
                return;
            }
            if (_glow == null) _glow = Glow.Create();
            if (_glow != null) _glow.Place(vessel);
        }

        /// <summary>
        /// Оболочка-эллипсоид вокруг корабля (шейдер KerbIgni/GravityGlow, вид выбран автором 2026-12-23: с волнами).
        /// Не дочерняя деталям: иначе попала бы в их подсветку и расчёт сопротивления.
        /// </summary>
        private sealed class Glow
        {
            private GameObject _object;
            private Material _material;
            private Bounds _bounds;
            private float _measured = -10;
            private int _parts;

            // Шейдера нет - ошибка уже в журнале, второй раз набор не спрашиваем каждый кадр.
            private static bool _failed;

            public static Glow Create()
            {
                if (_failed) return null;
                Shader shader = LavaAssets.Shader("KerbIgni/GravityGlow");
                if (shader == null)
                {
                    _failed = true;
                    return null;
                }
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                // Столкновения у шара убираются сразу: иначе он растолкал бы корабль изнутри.
                UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
                sphere.name = "kerbIgniGravityGlow";
                var glow = new Glow { _object = sphere, _material = new Material(shader) };
                var renderer = sphere.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = glow._material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return glow;
            }

            // Ось «низа» - минус y корневой детали, а не той, откуда управляют: при управлении от стыковочного узла
            // волны побежали бы вбок.
            public void Place(Vessel vessel)
            {
                Transform root = vessel.rootPart.transform;
                // Габариты меряются не каждый кадр: раскрытые панели и отделённые ступени подхватятся за секунду.
                if (_parts != vessel.parts.Count || Time.unscaledTime - _measured > 1)
                {
                    _parts = vessel.parts.Count;
                    _measured = Time.unscaledTime;
                    _bounds = Measure(vessel, root);
                }
                _object.SetActive(true);
                _object.transform.position = root.TransformPoint(_bounds.center);
                _object.transform.rotation = root.rotation;
                // Те же запасы, что на картинке PartShots.Gravity.
                _object.transform.localScale = _bounds.size * 1.35f + Vector3.one * 2;
            }

            // Свои габариты, а не Vessel.vesselSize: у того есть только размер, а центр корабля не совпадает с центром масс.
            private static Bounds Measure(Vessel vessel, Transform root)
            {
                var bounds = new Bounds();
                bool first = true;
                foreach (Part part in vessel.parts)
                    foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>())
                    {
                        var renderer = filter.GetComponent<MeshRenderer>();
                        if (renderer == null || !renderer.enabled || filter.sharedMesh == null) continue;
                        Bounds mesh = filter.sharedMesh.bounds;
                        for (int i = 0; i < 8; i++)
                        {
                            var corner = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                            Vector3 point = root.InverseTransformPoint(
                                filter.transform.TransformPoint(mesh.center + Vector3.Scale(mesh.extents, corner)));
                            if (first) bounds = new Bounds(point, Vector3.zero);
                            else bounds.Encapsulate(point);
                            first = false;
                        }
                    }
                return bounds;
            }

            public void Hide() => _object.SetActive(false);

            public void Destroy()
            {
                UnityEngine.Object.Destroy(_object);
                UnityEngine.Object.Destroy(_material);
            }
        }
    }

    /// <summary>
    /// Прибавка к науке: +25 % к тому, что аппарат с работающей тяжестью передал по связи. Возвращение на Кербин идёт
    /// из сферы тяготения планеты, где генератор не работает, поэтому прибавки там нет.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class KerbIgniGravityScience : MonoBehaviour
    {
        private void Awake()
        {
            DontDestroyOnLoad(this);
            GameEvents.OnScienceRecieved.Add(Received);
        }

        private void Received(float science, ScienceSubject subject, ProtoVessel vessel, bool reverseEngineered)
        {
            try
            {
                if (science <= 0 || vessel == null || vessel.vesselRef == null || !vessel.vesselRef.loaded
                    || ResearchAndDevelopment.Instance == null) return;
                var system = vessel.vesselRef.FindVesselModuleImplementing<KerbIgniGravitySystem>();
                if (system == null || !system.Working) return;
                float bonus = science * KerbIgniGravitySystem.ScienceBonus;
                ResearchAndDevelopment.Instance.AddScience(bonus, TransactionReasons.ScienceTransmission);
                Debug.Log("[KerbIgni] Прибавка к науке за искусственную тяжесть: " + bonus);
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Прибавка к науке не начислена: " + e);
            }
        }
    }
}
