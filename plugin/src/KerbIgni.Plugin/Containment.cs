using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Хранилище антиматерии (2026-12-23): нагрев и строка в меню детали. Всё считает KerbIgniContainmentSystem на уровне
    /// аппарата, потому что ток делится на все хранилища поровну, а отсчёт и взрыв относятся ко всему кораблю.
    /// </summary>
    public class KerbIgniContainment : PartModule
    {
        /// <summary>Нагрев в секундах без тока: при Limit отказ. Сохраняется с кораблём.</summary>
        [KSPField(isPersistant = true)]
        public double heat;

        [KSPField(guiActive = true, guiName = "#LOC_KerbIgni_Blueprints_TankHeat")]
        public string status = "0 %";

        private int _percent = -1;
        private int _left = -1;

        public double Antimatter
        {
            get
            {
                PartResource resource = part.Resources.Get("KerbIgniAntimatter");
                return resource == null ? 0 : resource.amount;
            }
        }

        /// <summary>left - секунд до отказа, меньше нуля - хранилище не греется.</summary>
        public void Show(double left)
        {
            int percent = (int)(heat / KerbIgniContainmentSystem.Limit * 100);
            int seconds = left < 0 ? -1 : (int)Math.Ceiling(Math.Min(left, 359999));
            if (percent == _percent && seconds == _left) return;
            _percent = percent;
            _left = seconds;
            status = percent + " %";
            if (seconds < 0) return;
            TimeSpan time = TimeSpan.FromSeconds(seconds);
            status += time.TotalHours >= 1
                ? string.Format(", {0}:{1:00}:{2:00}", (int)time.TotalHours, time.Minutes, time.Seconds)
                : string.Format(", {0:00}:{1:00}", time.Minutes, time.Seconds);
        }
    }

    /// <summary>
    /// Ток на удержание (DEVELOPMENT.md, «Ток на удержание в хранилище»). Только у загруженных аппаратов: дальние замирают.
    /// </summary>
    public class KerbIgniContainmentSystem : VesselModule
    {
        public const double Limit = 3600;

        // Электричества в секунду на хранилище: удержание и отдельно охлаждение после перегрева.
        private const double Hold = 20;
        private const double Cool = 20;

        private const double FirstWarning = 1800;
        private const double LastWarning = 300;
        private const float CountdownSeconds = 60;
        // Ток на грани хватает через раз: без выдержки «обесточено» и «восстановлено» чередовались бы каждый кадр и
        // раз за разом сбрасывали ускорение.
        private const double RestoreDelay = 3;

        private readonly List<KerbIgniContainment> _tanks = new List<KerbIgniContainment>();
        private bool _alarm;
        private bool _warned30;
        private bool _warned5;
        private double _restored;
        // Доля тока, измеренная по полному запросу: см. Draw.
        private double _supply = 1;
        private float _countdown = -1;
        private int _shown;
        private ScreenMessage _message;

        /// <summary>Отладка: нагрев на 10 с не доходя до следующего порога (30 минут, 5 минут, отказ), чтобы не ждать час.</summary>
        public static void Advance(Vessel vessel)
        {
            foreach (Part p in vessel.parts)
            {
                var tank = p.FindModuleImplementing<KerbIgniContainment>();
                if (tank == null || tank.Antimatter <= 0) continue;
                double first = Limit - FirstWarning - 10, last = Limit - LastWarning - 10;
                tank.heat = tank.heat < first ? first : tank.heat < last ? last : Math.Max(tank.heat, Limit - 10);
            }
        }

        public override Activation GetActivation() => Activation.LoadedVessels;

        public override void OnUnloadVessel() => Clear();

        private void Clear()
        {
            _alarm = _warned30 = _warned5 = false;
            _restored = 0;
            _supply = 1;
            StopCountdown();
        }

        private void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready || vessel == null || !vessel.loaded) return;

            _tanks.Clear();
            int hot = 0;
            foreach (Part p in vessel.parts)
            {
                var tank = p.FindModuleImplementing<KerbIgniContainment>();
                if (tank == null) continue;
                // Пустому отказывать нечем, и тока оно не берёт.
                if (tank.Antimatter <= 0)
                {
                    tank.heat = 0;
                    tank.Show(-1);
                    continue;
                }
                _tanks.Add(tank);
                if (tank.heat > 0) hot++;
            }
            // До старта ток даёт наземная сеть космодрома: окна можно ждать часами.
            if (_tanks.Count == 0 || vessel.situation == Vessel.Situations.PRELAUNCH)
            {
                Clear();
                foreach (KerbIgniContainment tank in _tanks) tank.Show(-1);
                return;
            }

            double dt = TimeWarp.fixedDeltaTime;
            double hold, cool;
            Draw(dt, hot, out hold, out cool);

            double shortage = hold < 0.999 ? 1 - hold : 0;
            double max = 0;
            foreach (KerbIgniContainment tank in _tanks) max = Math.Max(max, tank.heat);

            if (shortage > 0) Heat(dt, shortage, max);
            else
            {
                foreach (KerbIgniContainment tank in _tanks)
                {
                    tank.heat = Math.Max(0, tank.heat - cool * dt);
                    tank.Show(-1);
                }
                Restore(dt);
            }
        }

        // Один запрос на всё: удержание берётся первым, остаток идёт на охлаждение, и всем хранилищам поровну.
        private void Draw(double dt, int hot, out double hold, out double cool)
        {
            double holdDemand = Hold * _tanks.Count * dt;
            double coolDemand = Cool * hot * dt;
            double demand = holdDemand + coolDemand;
            Part source = _tanks[0].part;
            int id = PartResourceLibrary.ElectricityHashcode;
            double amount, capacity;
            source.GetConnectedResourceTotals(id, out amount, out capacity, true);
            double got = source.RequestResource(id, demand);

            // На ускорении времени шаг берёт больше, чем влезает в аккумуляторы, и при достаточных панелях вышла бы ложная
            // нехватка. Если запас к этому шагу успел наполниться, доля берётся та, что измерена в обычном времени, а без
            // неё считается, что тока хватает.
            if (TimeWarp.CurrentRate > 1 && capacity > 0 && capacity < demand && got >= capacity * 0.9)
            {
                hold = _supply > 0 ? _supply : 1;
                cool = coolDemand > 0 && hold >= 0.999 ? 1 : 0;
                return;
            }

            hold = Math.Min(1, got / holdDemand);
            cool = coolDemand > 0 ? Math.Max(0, Math.Min(1, (got - holdDemand) / coolDemand)) : 0;
            _supply = hold;
        }

        private void Heat(double dt, double shortage, double max)
        {
            _restored = 0;
            if (!_alarm)
            {
                _alarm = true;
                Say("TankNoPower", "Хранилище Антиматерии обесточено! Восстановите энергоснабжение в течение часа.", 8);
            }

            // На ускорении времени один шаг перескочил бы порог: нагрев останавливается на нём, чтобы после сброса
            // ускорения у игрока остались обещанные 30 или 5 минут.
            double left = (Limit - max) / shortage;
            double step = dt;
            if (left > FirstWarning + 0.5 && left - step < FirstWarning) step = left - FirstWarning;
            else if (left > LastWarning + 0.5 && left - step < LastWarning) step = left - LastWarning;

            max = 0;
            foreach (KerbIgniContainment tank in _tanks)
            {
                tank.heat = Math.Min(Limit, tank.heat + shortage * step);
                tank.Show((Limit - tank.heat) / shortage);
                max = Math.Max(max, tank.heat);
            }
            left = (Limit - max) / shortage;

            if (max >= Limit - 0.001)
            {
                CountDown();
                return;
            }
            StopCountdown();
            if (!_warned5 && left <= LastWarning + 0.5)
            {
                _warned5 = _warned30 = true;
                StopWarp();
                Say("Tank5", "5 минут до отказа Хранилища! Вот теперь пора паниковать.", 10);
            }
            else if (!_warned30 && left <= FirstWarning + 0.5)
            {
                _warned30 = true;
                StopWarp();
                Say("Tank30", "До отказа Хранилища 30 минут. Паниковать пока рано, но самое время найти, кто выдернул вилку из розетки.", 10);
            }
        }

        private void CountDown()
        {
            // Отсчёт идёт только в обычном времени; просто замирать на ускорении он не должен, иначе взрыв откладывался бы вечно.
            if (TimeWarp.CurrentRate > 1)
            {
                StopWarp();
                return;
            }
            if (_countdown < 0)
            {
                _countdown = CountdownSeconds;
                _shown = 0;
            }
            else _countdown -= TimeWarp.fixedDeltaTime;

            if (_countdown <= 0)
            {
                Debug.Log("[KerbIgni] Перегрев хранилища антиматерии: взрыв " + vessel.vesselName);
                Clear();
                KerbIgniContainmentBlast.Explode(vessel, null);
                return;
            }
            int seconds = Mathf.CeilToInt(_countdown);
            if (seconds == _shown) return;
            _shown = seconds;
            if (_message != null) ScreenMessages.RemoveMessage(_message);
            string text = Loc.Blueprints("TankCountdown", "Перегрев Хранилища Антиматерии! До большого бада-бума {0} с.");
            _message = ScreenMessages.PostScreenMessage(text.Replace("{0}", seconds.ToString()), 1.5f,
                ScreenMessageStyle.UPPER_CENTER);
        }

        private void StopCountdown()
        {
            _countdown = -1;
            if (_message != null) ScreenMessages.RemoveMessage(_message);
            _message = null;
        }

        private void Restore(double dt)
        {
            if (!_alarm) return;
            _restored += dt;
            // Отсчёт отменяется сразу: минута на исходе, ждать выдержки некогда.
            if (_countdown < 0 && _restored < RestoreDelay) return;
            StopCountdown();
            _alarm = _warned30 = _warned5 = false;
            Say("TankRestored", "Энергоснабжение Хранилища Антиматерии восстановлено. Отставить панику!", 6);
        }

        private static void StopWarp()
        {
            if (TimeWarp.CurrentRate > 1) TimeWarp.SetRate(0, true);
        }

        private static void Say(string key, string fallback, float seconds) =>
            ScreenMessages.PostScreenMessage(Loc.Blueprints(key, fallback), seconds, ScreenMessageStyle.UPPER_CENTER);
    }

    /// <summary>
    /// Разрушение хранилища с любым остатком антиматерии уносит весь корабль. Патч на Part.explode: через него идут удар,
    /// перегрев и лава, а возвращение и удаление аппарата - нет.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class KerbIgniContainmentBlast : MonoBehaviour
    {
        // Взрывы деталей корабля сами зовут explode: без флага соседние хранилища запускали бы всё заново.
        private static bool _exploding;

        private void Awake()
        {
            var original = AccessTools.Method(typeof(Part), nameof(Part.explode), new[] { typeof(float) });
            if (original == null)
            {
                Debug.LogError("[KerbIgni] Нет метода Part.explode: разрушенное хранилище не взорвёт корабль");
                return;
            }
            new Harmony(PluginStartup.HarmonyId).Patch(original,
                prefix: new HarmonyMethod(typeof(KerbIgniContainmentBlast), nameof(Prefix)));
        }

        private static void Prefix(Part __instance)
        {
            if (_exploding || !HighLogic.LoadedSceneIsFlight || __instance.State == PartStates.DEAD) return;
            var tank = __instance.FindModuleImplementing<KerbIgniContainment>();
            if (tank == null || tank.Antimatter <= 0 || __instance.vessel == null) return;
            Debug.Log("[KerbIgni] Разрушено хранилище антиматерии: взрыв " + __instance.vessel.vesselName);
            Explode(__instance.vessel, __instance);
        }

        /// <summary>Взрывает все детали аппарата, кроме except: её добивает сама игра.</summary>
        public static void Explode(Vessel vessel, Part except)
        {
            Part[] parts = vessel.parts.ToArray();
            _exploding = true;
            try
            {
                // С конца: дети раньше родителей, чтобы корабль не распадался на куски посреди обхода.
                for (int i = parts.Length - 1; i >= 0; i--)
                    if (parts[i] != null && parts[i] != except && parts[i].State != PartStates.DEAD) parts[i].explode();
            }
            finally
            {
                _exploding = false;
            }
        }
    }
}
