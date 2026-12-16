using System;
using System.Reflection;

namespace KerbIgni
{
    /// <summary>
    /// Раздел «Игни» в настройках сложности (пауза - «Настройки» - «Настройки сложности»), хранится в сохранении.
    /// Переключатели отладочных панелей видны только при включённой отладке, выключение отладки гасит их все
    /// (решено автором 2026-12-16). Новая панель: поле bool с CustomParameterUI, строка в Enabled, показ через PanelOn.
    /// </summary>
    public class IgniSettings : GameParameters.CustomParameterNode
    {
        [GameParameters.CustomParameterUI("#LOC_KerbIgni_Settings_Debug")]
        public bool debug;

        [GameParameters.CustomParameterUI("#LOC_KerbIgni_Settings_AtmoPanel")]
        public bool atmoPanel;

        [GameParameters.CustomParameterUI("#LOC_KerbIgni_Settings_SurfacePanel")]
        public bool surfacePanel;

        public override string Title => "#LOC_KerbIgni_Settings_Title";
        public override string Section => "KerbIgni";
        public override string DisplaySection => "#LOC_KerbIgni_Settings_Title";
        public override int SectionOrder => 1;
        public override GameParameters.GameMode GameMode => GameParameters.GameMode.ANY;
        public override bool HasPresets => false;

        // Игра спрашивает это каждый кадр, пока открыты настройки: здесь же и гасим спрятанные переключатели.
        public override bool Enabled(MemberInfo member, GameParameters parameters)
        {
            if (member.Name == nameof(debug)) return true;
            if (!debug) atmoPanel = surfacePanel = false;
            return debug;
        }

        internal static bool SurfacePanel => PanelOn(s => s.surfacePanel);

        /// <summary>Показывать ли панель: включены и отладка, и её переключатель.</summary>
        internal static bool PanelOn(Func<IgniSettings, bool> toggle)
        {
            if (HighLogic.CurrentGame == null) return false;
            IgniSettings settings = HighLogic.CurrentGame.Parameters.CustomParams<IgniSettings>();
            return settings.debug && toggle(settings);
        }
    }
}
