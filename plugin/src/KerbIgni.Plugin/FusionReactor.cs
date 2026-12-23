using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Термоядерный реактор (DEVELOPMENT.md, «Охлаждение реактора»): ток, расход гелия-3, нагрев и отсчёт. Нагрев свой, а не
    /// стоковая тепловая модель: она на ускорении времени приблизительна. Только у загруженных аппаратов: дальние замирают.
    /// Кнопки «Заглушить» нет по слову автора 2026-12-22: с ней взрыва не было бы никогда.
    /// </summary>
    public class KerbIgniReactor : PartModule
    {
        /// <summary>Свой ресурс, а не гелий бака: тот переливается и его наливают буры, а реактор не перезаправляется.</summary>
        public const string Fuel = "KerbIgniReactorHelium";

        public const double Power = 150;
        // 100 кербинских лет по 426 дней из 6 часов на полной мощности.
        private const double Life = 100 * 426 * 21600.0;
        // Тепло в единицах maxEnergyTransfer стоковых радиаторов: два больших раскладных дают ровно столько.
        private const double Waste = 100000;

        // Нагрев в секундах без охлаждения: час полной мощности, затем пять часов спада до нуля.
        private const double Reserve = 3600;
        private const double Decline = 18000;
        private const double Limit = Reserve + Decline;
        private const double LastHour = Limit - 3600;
        // Полное охлаждение снимает самый сильный нагрев за час.
        private const double CoolRate = Limit / 3600;
        private const float CountdownSeconds = 60;

        [KSPField(isPersistant = true)]
        public double heat;

        [KSPField(guiActive = true, guiName = "Output")]
        public string output = "";

        [KSPField(guiActive = true, guiName = "Cooling")]
        public string cooling = "";

        [KSPField(guiActive = true, guiName = "Fuel lasts")]
        public string lasts = "";

        private bool _alarm;
        private float _countdown = -1;
        private int _shown;
        private ScreenMessage _message;

        private static bool _glowFailed;
        private ReactorGlow _glow;
        private float _level;

        public override void OnStart(StartState state)
        {
            Fields["output"].guiName = Loc.Blueprints("ReactorOutput", "Output");
            Fields["cooling"].guiName = Loc.Blueprints("ReactorCooling", "Cooling");
            Fields["lasts"].guiName = Loc.Blueprints("ReactorLasts", "Fuel lasts");
            _alarm = heat > Reserve;
        }

        // Сияние солнца: в полёте по выработке, в цехе всегда полное. Не ребёнок детали: иначе подсветка детали красила бы
        // ореол, а свечение гравитации считало бы его частью корабля (как струя двигателя).
        private void LateUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight && !HighLogic.LoadedSceneIsEditor) return;
            if (_glow == null)
            {
                if (_glowFailed) return;
                Shader shader = LavaAssets.Shader("KerbIgni/ReactorGlow");
                if (shader == null)
                {
                    // Ошибка уже в журнале, второй раз набор не спрашиваем каждый кадр.
                    _glowFailed = true;
                    return;
                }
                _glow = new ReactorGlow(shader);
            }
            _glow.Root.position = part.transform.position;
            _glow.Root.rotation = part.transform.rotation;
            _glow.Set(HighLogic.LoadedSceneIsEditor ? 1 : _level);
        }

        private void OnDestroy()
        {
            if (_glow != null) _glow.Destroy();
            _glow = null;
        }

        public override string GetInfo() => Loc.Blueprints("ReactorInfo",
            "150 electric charge per second.\nFull cooling: 2 large deployable radiators anywhere on the vessel, or 10 large fixed panels on the reactor itself.");

        public override string GetModuleDisplayName() => Loc.Blueprints("ReactorPartTitle", "TR-1 Reactor");

        private void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready || vessel == null || !vessel.loaded) return;

            PartResource fuel = part.Resources.Get(Fuel);
            if (fuel == null) return;
            double dt = TimeWarp.fixedDeltaTime;
            // Без гелия тепла нет: пустой реактор только остывает.
            if (fuel.amount <= 0)
            {
                heat = Math.Max(0, heat - CoolRate * dt);
                _alarm = false;
                StopCountdown();
                Show(0, 0, fuel);
                return;
            }

            double share = CoolingShare(part, vessel.parts, false);
            // На столе и полосе не греется: окна старта можно ждать часами.
            if (vessel.situation != Vessel.Situations.PRELAUNCH) Heat(dt, share);
            else StopCountdown();

            // Панелей мало - мощность не ниже доли, которую они отводят.
            double level = heat <= Reserve ? 1 : Math.Max(share, 1 - (heat - Reserve) / Decline);
            level = Math.Max(0, Math.Min(1, level));
            if (level > 0)
            {
                part.RequestResource(PartResourceLibrary.ElectricityHashcode, -Power * level * dt);
                fuel.amount = Math.Max(0, fuel.amount - fuel.maxAmount / Life * level * dt);
            }
            Show(level, share, fuel);
        }

        // Доля тепла, которую отводят радиаторы. Раскладные на всём корабле делятся между работающими реакторами поровну,
        // неподвижные считаются только прикреплённые к самому реактору, как в стоке.
        // design - расчёт в цехе: сложенные радиаторы считаются раскрытыми, раскрыть их успеют в полёте.
        public static double CoolingShare(Part self, List<Part> parts, bool design)
        {
            double shared = 0, own = 0;
            int reactors = 0;
            foreach (Part p in parts)
            {
                var reactor = p.FindModuleImplementing<KerbIgniReactor>();
                if (reactor != null)
                {
                    PartResource fuel = p.Resources.Get(Fuel);
                    if (fuel != null && fuel.amount > 0) reactors++;
                    continue;
                }
                var radiator = p.FindModuleImplementing<ModuleActiveRadiator>();
                // IsCooling не проверяется: в сохранениях у неподвижных панелей он бывает выключен без участия игрока.
                if (radiator == null) continue;
                var deployable = p.FindModuleImplementing<ModuleDeployableRadiator>();
                if (deployable != null)
                {
                    if (design || deployable.deployState == ModuleDeployablePart.DeployState.EXTENDED)
                        shared += radiator.maxEnergyTransfer;
                }
                else if (p.parent == self || self.parent == p) own += radiator.maxEnergyTransfer;
            }
            return Math.Min(1, (own + shared / Math.Max(1, reactors)) / Waste);
        }

        private void Heat(double dt, double share)
        {
            bool full = share >= 0.999;
            // Где нагрев остановится: при мало панелей - на отметке, где мощность равна отводимой доле.
            double cap = full ? 0 : Reserve + Decline * (1 - share);
            double before = heat;
            if (heat < cap)
            {
                // Один шаг на ускорении перескочил бы отметку с предупреждением: нагрев останавливается на ней.
                double next = Math.Min(cap, heat + dt);
                if (before < Reserve && next > Reserve) next = Reserve + 0.001;
                else if (share <= 0 && before < LastHour && next > LastHour) next = LastHour;
                heat = next;
            }
            else heat = Math.Max(cap, heat - CoolRate * dt);

            if (!_alarm && !full && heat > Reserve)
            {
                _alarm = true;
                StopWarp();
                Say("ReactorFalling", "The reactor is short of cooling, its output is dropping.", 10);
            }
            if (share <= 0 && before < LastHour && heat >= LastHour)
            {
                StopWarp();
                Say("ReactorLastHour", "One hour until the reactor fails! Deploy the radiators.", 10);
            }
            if (_alarm && full)
            {
                _alarm = false;
                Say("ReactorRestored", "Reactor cooling restored.", 6);
            }

            // Взрывается только без панелей совсем: с любыми панелями реактор взорвать нельзя (решено 2026-12-22).
            if (share <= 0 && heat >= Limit - 0.001) CountDown();
            else StopCountdown();
        }

        private void CountDown()
        {
            // Отсчёт идёт только в обычном времени; на ускорении оно сбрасывается, иначе взрыв откладывался бы вечно.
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
                Debug.Log("[KerbIgni] Перегрев реактора: взрыв детали на " + vessel.vesselName);
                StopCountdown();
                part.explode();
                return;
            }
            int seconds = Mathf.CeilToInt(_countdown);
            if (seconds == _shown) return;
            _shown = seconds;
            if (_message != null) ScreenMessages.RemoveMessage(_message);
            string text = Loc.Blueprints("ReactorCountdown", "The reactor is overheating! Explosion in {0} s.", seconds.ToString());
            _message = ScreenMessages.PostScreenMessage(text, 1.5f,
                ScreenMessageStyle.UPPER_CENTER);
        }

        private void StopCountdown()
        {
            _countdown = -1;
            if (_message != null) ScreenMessages.RemoveMessage(_message);
            _message = null;
        }

        private void Show(double level, double share, PartResource fuel)
        {
            _level = (float)level;
            output = (Power * level).ToString("0") + " " + Loc.Blueprints("ReactorPerSecond", "/s");
            cooling = (share * 100).ToString("0") + " %";
            // Остаток при полной мощности, в кербинских годах.
            lasts = (fuel.amount / fuel.maxAmount * 100).ToString("0.0") + " " + Loc.Blueprints("ReactorYears", "years");
        }

        private static void StopWarp()
        {
            if (TimeWarp.CurrentRate > 1) TimeWarp.SetRate(0, true);
        }

        private static void Say(string key, string fallback, float seconds) =>
            ScreenMessages.PostScreenMessage(Loc.Blueprints(key, fallback), seconds, ScreenMessageStyle.UPPER_CENTER);
    }
}
