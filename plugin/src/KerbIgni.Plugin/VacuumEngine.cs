namespace KerbIgni
{
    /// <summary>
    /// Двигатель антиматерии не работает в атмосфере (2026-12-22): при давлении выше FullPressure тяга падает по кривой
    /// импульса, с ZeroPressure двигатель глохнет с сообщением. Одной кривой мало: без тяги он продолжал бы тратить
    /// антиматерию. Раньше тяга отключалась по плотности (atmChangeFlow), и игра подписывала в подсказке «240 кН (1 атм)»,
    /// как у реактивных.
    /// </summary>
    public class KerbIgniVacuumEngine : PartModule
    {
        // Доли кербинского давления (по слову автора 2026-12-22: на Дюне с её 6,7 % двигатель должен работать).
        public const float FullPressure = 0.07f;
        public const float ZeroPressure = 0.1f;

        // Не ноль, чтобы игра нигде не делила на него; подсказка с форматом «0.###» показывает 0.
        private const float NoIsp = 0.0001f;

        private ModuleEngines _engine;

        /// <summary>Кривая импульса от давления, та же, что в конфиге детали: по ней панель ставит свой импульс.</summary>
        public static FloatCurve Curve(float isp)
        {
            var curve = new FloatCurve();
            curve.Add(0, isp, 0, 0);
            curve.Add(FullPressure, isp, 0, 0);
            curve.Add(ZeroPressure, NoIsp, 0, 0);
            return curve;
        }

        public override void OnStart(StartState state)
        {
            _engine = part.FindModuleImplementing<ModuleEngines>();
        }

        private void FixedUpdate()
        {
            // Только под газом: включённый ступенью с нулевым газом ничего не тратит и пригодится выше.
            if (!HighLogic.LoadedSceneIsFlight || _engine == null || !_engine.EngineIgnited || _engine.currentThrottle <= 0
                || part.staticPressureAtm < ZeroPressure) return;
            _engine.Shutdown();
            ScreenMessages.PostScreenMessage(Loc.T("msg_noatmo", "Двигатель антиматерии не работает в атмосфере"), 6f);
        }
    }
}
