using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Панель чисел двигателя, хранилища и конвертера (2026-12-22): поля ввода, а не ползунки (по слову автора).
    /// Вкладка «Детали» окна Игни, в цехе и в полёте, только при включённой отладке: числа меняют баланс. До 2026-12-23
    /// была своим окном, которое включал Kerb Navigator.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public class PartTuner : MonoBehaviour
    {
        internal const string FocusPrefix = "kerbIgniPart.";

        private readonly Dictionary<PartTuning.Field, string> _texts = new Dictionary<PartTuning.Field, string>();

        internal static PartTuner Instance { get; private set; }

        internal bool Ready => (HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight) && PartTuning.Fields != null;

        private void Awake() => Instance = this;

        internal void Draw()
        {
            string part = null;
            foreach (PartTuning.Field f in PartTuning.Fields)
            {
                if (f.Part != part)
                {
                    part = f.Part;
                    GUILayout.Label("<b>" + PartLoader.getPartInfoByName(part).title + "</b>");
                }
                if (!_texts.TryGetValue(f, out string text)) _texts[f] = text = Format(f.Value);
                GUILayout.BeginHorizontal();
                GUILayout.Label(f.Label, GUILayout.Width(330));
                GUI.SetNextControlName(FocusPrefix + f.Part + f.Key);
                _texts[f] = GUILayout.TextField(text, 12, GUILayout.Width(110));
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Loc.T("btn_save", "Записать"))) Save();
            if (GUILayout.Button(Loc.T("btn_reset", "Вернуть исходное"))) Reset();
            GUILayout.EndHorizontal();
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null
                && GUILayout.Button(Loc.T("btn_heat", "Хранилище: нагреть до следующего порога")))
                KerbIgniContainmentSystem.Advance(FlightGlobals.ActiveVessel);
        }

        private static string Format(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        // Сначала проверяются все поля: при ошибке в одном не меняется и не записывается ничего.
        private void Save()
        {
            var values = new Dictionary<PartTuning.Field, float>();
            foreach (PartTuning.Field f in PartTuning.Fields)
            {
                string text = _texts[f].Trim().Replace(',', '.');
                // Нетронутое поле не разбирается: в нём округлённый текст, и число из конфига разошлось бы с ним.
                if (text == Format(f.Value)) values[f] = f.Value;
                else if (TunedFile.TryFloat(text, out float v) && v >= f.Min && !float.IsInfinity(v)) values[f] = v;
                else
                {
                    ScreenMessages.PostScreenMessage(Loc.T("msg_badvalue", "Неверное число: {0}",
                        PartLoader.getPartInfoByName(f.Part).title + ", " + f.Label), 6f);
                    return;
                }
            }
            foreach (KeyValuePair<PartTuning.Field, float> pair in values) pair.Key.Value = pair.Value;
            PartTuning.Apply();
            PartTuning.Save();
            Refresh();
        }

        // Как в других панелях: меняет то, что действует сейчас, а в файл попадает только по «Записать».
        private void Reset()
        {
            foreach (PartTuning.Field f in PartTuning.Fields) f.Value = f.Default;
            PartTuning.Apply();
            Refresh();
        }

        // Поле под курсором держит свой текст, пока с него не снять фокус.
        private void Refresh()
        {
            GUIUtility.keyboardControl = 0;
            _texts.Clear();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
