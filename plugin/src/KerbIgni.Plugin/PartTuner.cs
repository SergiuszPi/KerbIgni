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
                    if (part != null) GUILayout.Space(10);
                    part = f.Part;
                    GUILayout.Label("<b>" + PartLoader.getPartInfoByName(part).title + "</b>");
                }
                if (!_texts.TryGetValue(f, out string text)) _texts[f] = text = Format(f.Value);
                _texts[f] = Row(f, text);
            }
        }

        // Место строки считается самим, как у ползунков (IgniWindow.Slider): у поля скина игры нет внешних отступов, и поля
        // соседних строк сливались в одно (замечено автором 2026-12-23).
        private static string Row(PartTuning.Field f, string text)
        {
            const float labelWidth = 330, fieldWidth = 110, fieldHeight = 28, gap = 8, between = 8;
            var name = new GUIContent(f.Label);
            float height = Mathf.Max(fieldHeight, GUI.skin.label.CalcHeight(name, labelWidth));
            Rect row = GUILayoutUtility.GetRect(IgniWindow.ContentWidth, height + between, GUIStyle.none, GUILayout.ExpandWidth(false));
            GUI.Label(new Rect(row.x, row.y, labelWidth, height), name);
            GUI.SetNextControlName(FocusPrefix + f.Part + f.Key);
            return GUI.TextField(new Rect(row.x + labelWidth + gap, row.y + (height - fieldHeight) / 2, fieldWidth, fieldHeight), text, 12);
        }

        // Ряд внизу окна, вне прокрутки (просьба автора 2026-12-23); им же пользуется Kerb Navigator, по имени.
        internal void DrawButtons()
        {
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null)
            {
                if (IgniWindow.FooterButton(Loc.T("btn_heat", "Хранилище: нагреть до следующего порога")))
                    KerbIgniContainmentSystem.Advance(FlightGlobals.ActiveVessel);
                // В один ряд с «Закрыть» эта подпись не помещается: ряд открыло окно, здесь начинается второй.
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
            }
            if (IgniWindow.FooterButton(Loc.T("btn_save", "Записать"))) Save();
            if (IgniWindow.FooterButton(Loc.T("btn_reset", "Вернуть исходное"))) Reset();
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
