using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using KSP.Localization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>Язык озвучки: Auto - как в игре, Off - только текст.</summary>
    internal enum VoiceMode { Auto, Ru, Pl, En, Off }

    /// <summary>
    /// Диалоги кербонавта и ЦУПа по ходу истории (этап 10, 2026-12-23; тексты и правила - DIALOGS.md). Реплики идут по
    /// очереди: запись из PluginData/voice и текст на экране. Своя озвучка русская, польская и английская, на остальных
    /// языках звучит английская, текст всегда на языке игрока.
    /// Один объект на всю игру: изучение кончается в любой сцене, а диалог должен пережить её смену. Какие диалоги уже
    /// были, помнит сохранение (KerbIgniStory.told).
    /// Записи лежат в PluginData, а не рядом с конфигами: оттуда игра загрузила бы все 84 в память при каждом запуске.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class StoryVoice : MonoBehaviour
    {
        /// <summary>События истории, номера как в DIALOGS.md и в именах записей.</summary>
        public const int Scan = 1, Near = 2, Plans = 3, Data = 4, Done = 5;

        private const string SettingsFile = "voice.txt", SettingsKey = "Voice", Tag = "#LOC_KerbIgni_Voice_";
        // Секунды: пауза между репликами и ожидание после загрузки сцены, пока экран ещё занят.
        private const float Gap = 0.5f, Settle = 3;
        // Сообщение снимается вместе с концом реплики. Свой срок у него заведомо длинный: он идёт и на паузе, когда голос
        // стоит, и текст исчез бы раньше.
        private const float MessageLife = 600;

        private static VoiceMode? _mode;

        private readonly Queue<int> _queue = new Queue<int>();
        private readonly List<string> _lines = new List<string>();
        private AudioSource _audio;
        private AudioClip _clip;
        private ScreenMessage _message;
        private string _kerbal;
        private int _event, _line;
        // Сколько ещё длится реплика вместе с паузой после неё.
        private float _left;
        private float _ready;
        private bool _loading = true, _paused, _speaking;

        internal static StoryVoice Instance { get; private set; }

        /// <summary>Настройка голоса доступна в любой сцене.</summary>
        internal bool Ready => true;

        /// <summary>Выбор игрока, один на все сохранения.</summary>
        internal static VoiceMode Mode
        {
            get
            {
                if (_mode.HasValue) return _mode.Value;
                VoiceMode mode = VoiceMode.Auto;
                try
                {
                    if (TunedFile.Read(SettingsFile).TryGetValue(SettingsKey, out string text)
                        && !(Enum.TryParse(text, true, out mode) && Enum.IsDefined(typeof(VoiceMode), mode)))
                        mode = VoiceMode.Auto;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[KerbIgni] Настройка голоса не прочиталась: " + e.Message);
                }
                _mode = mode;
                return mode;
            }
            set
            {
                _mode = value;
                try
                {
                    File.WriteAllText(TunedFile.Path(SettingsFile), SettingsKey + " = " + value + "\n");
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[KerbIgni] Настройка голоса не записалась: " + e.Message);
                }
            }
        }

        /// <summary>Диалог события, один раз за сохранение; повторный вызов ничего не делает.</summary>
        public static void Say(int what)
        {
            KerbIgniStory story = KerbIgniStory.Instance;
            if (Instance == null || story == null || story.WasTold(what)) return;
            if (Instance._event == what || Instance._queue.Contains(what)) return;
            Instance._queue.Enqueue(what);
        }

        /// <summary>Проба из отладки: диалог сразу и сколько угодно раз, отметки в сохранении не трогает.</summary>
        public static void Test(int what)
        {
            if (Instance == null) return;
            Instance.Clear();
            Instance.Begin(what);
        }

        /// <summary>Подпись или реплика на языке игры.</summary>
        public static string Text(string key) => Localizer.Format(Tag + key);

        // Польского языка в KSP нет, и блок pl сам не включится никогда: без этого голос был бы польский, а текст под ним
        // английский. Берём строку прямо из конфига.
        private static string Line(string key)
        {
            if (Mode == VoiceMode.Pl)
                foreach (ConfigNode root in GameDatabase.Instance.GetConfigNodes("Localization"))
                {
                    ConfigNode pl = root.GetNode("pl");
                    if (pl != null && pl.HasValue(Tag + key)) return pl.GetValue(Tag + key);
                }
            return Text(key);
        }

        private static string GameLanguage
        {
            get
            {
                string language = Localizer.CurrentLanguage ?? "";
                return language.StartsWith("ru") ? "ru" : language.StartsWith("pl") ? "pl" : "en";
            }
        }

        // Папка с записями или null без голоса.
        private static string Folder
            => Mode == VoiceMode.Off ? null : Mode == VoiceMode.Auto ? GameLanguage : Mode.ToString().ToLowerInvariant();

        // Голос на языке текста: читать отдельно не нужно.
        private static bool SameLanguage
            => Mode == VoiceMode.Pl || Folder == GameLanguage && (GameLanguage != "en" || (Localizer.CurrentLanguage ?? "").StartsWith("en"));

        // Названия языков на них самих: польского в игре нет, и найти его должен тот, кто читает по-польски.
        private static readonly string[] Names = { null, "Русский", "Polski", "English", null };

        /// <summary>
        /// Выбор голоса. Рисуют его окно Игни и вкладка «Игни» в настройках Kerb Navigator (просьба автора 2026-12-23):
        /// тот находит Instance, Ready, Draw и DrawTest по именам, не переименовывать. Стили только из GUI.skin.
        /// </summary>
        internal void Draw()
        {
            GUILayout.Label(Text("Title"), GUI.skin.GetStyle(IgniSkin.HeaderName));
            foreach (VoiceMode mode in (VoiceMode[])Enum.GetValues(typeof(VoiceMode)))
            {
                bool on = Mode == mode;
                if (IgniSkin.Check(on, Names[(int)mode] ?? Text(mode.ToString()), IgniWindow.ContentWidth) && !on) Mode = mode;
            }
            GUILayout.Label(Text("Hint"), GUI.skin.GetStyle(IgniSkin.NoteName));
        }

        /// <summary>
        /// Кнопки диалогов, только под отладкой: они раскрывают сюжет. Без них каждый звучит раз за сохранение, и
        /// проверить голос второй раз нельзя.
        /// </summary>
        internal static void DrawTest()
        {
            // Подпись по середине кнопок: у надписи свои отступы, и она стояла выше.
            GUIStyle button = GUI.skin.button;
            float height = Mathf.Ceil(button.CalcSize(new GUIContent("1")).y);
            var caption = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, margin = button.margin, wordWrap = false };
            GUILayout.BeginHorizontal();
            GUILayout.Label(Text("Test"), caption, GUILayout.ExpandWidth(false), GUILayout.Height(height));
            for (int what = Scan; what <= Done; what++)
                if (GUILayout.Button(what.ToString(CultureInfo.InvariantCulture), GUILayout.Width(36), GUILayout.Height(height))) Test(what);
            GUILayout.EndHorizontal();
        }

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 0;
            _audio.playOnAwake = false;
            // Рация уже наложена на запись: эхо и глушение от игры и модов её испортили бы.
            _audio.bypassEffects = _audio.bypassListenerEffects = _audio.bypassReverbZones = true;
            GameEvents.onGameSceneLoadRequested.Add(SceneLeaving);
            GameEvents.onLevelWasLoadedGUIReady.Add(SceneReady);
        }

        private void OnDestroy()
        {
            GameEvents.onGameSceneLoadRequested.Remove(SceneLeaving);
            GameEvents.onLevelWasLoadedGUIReady.Remove(SceneReady);
            Clear();
            if (Instance == this) Instance = null;
        }

        private void SceneLeaving(GameScenes scene)
        {
            _loading = true;
            // Начатая реплика повторится в новой сцене целиком: полфразы не понять.
            if (scene == GameScenes.MAINMENU) Clear();
            else StopLine();
        }

        private void SceneReady(GameScenes scene)
        {
            _loading = false;
            _ready = Time.unscaledTime + Settle;
        }

        private static bool SceneAllowed => HighLogic.LoadedSceneIsFlight || HighLogic.LoadedSceneIsEditor
            || HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedScene == GameScenes.TRACKSTATION;

        private void Update()
        {
            if (_event == 0 && _queue.Count == 0) return;
            try
            {
                Step();
            }
            catch (Exception e)
            {
                Clear();
                Debug.LogError("[KerbIgni] Диалог прерван: " + e);
            }
        }

        private void Step()
        {
            if (_loading || !SceneAllowed || Time.unscaledTime < _ready) return;
            bool paused = HighLogic.LoadedSceneIsFlight && FlightDriver.Pause;
            if (paused != _paused)
            {
                _paused = paused;
                if (paused) _audio.Pause();
                else _audio.UnPause();
            }
            if (paused) return;

            if (_event == 0)
            {
                KerbIgniStory story = KerbIgniStory.Instance;
                if (story == null) return;
                int next = _queue.Dequeue();
                if (story.WasTold(next)) return;
                story.Tell(next);
                Begin(next);
            }
            if (!_speaking)
            {
                Play(_lines[_line]);
                return;
            }
            _audio.volume = GameSettings.VOICE_VOLUME;
            // Долгий кадр (подгрузка, сохранение) не должен съедать текст реплики.
            _left -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_left > 0 || _audio.isPlaying) return;
            StopLine();
            if (++_line >= _lines.Count) _event = 0;
        }

        private void Begin(int what)
        {
            _event = what;
            _line = 0;
            _kerbal = Kerbal();
            // Кербонавта рядом нет - говорит только ЦУП; в событии 3 он есть всегда, и записи без него не существует.
            string prefix = what + (_kerbal == null && what != Plans ? "u_" : "_");
            _lines.Clear();
            for (int i = 1; i <= 5; i++)
                foreach (string who in new[] { "K", "C" })
                    if (!Text(prefix + i + "_" + who).StartsWith("#LOC_")) _lines.Add(prefix + i + "_" + who);
            Debug.Log("[KerbIgni] Диалог " + prefix.TrimEnd('_') + ": реплик " + _lines.Count + ", голос " + (Folder ?? "выключен"));
            if (_lines.Count == 0) _event = 0;
        }

        private static string Kerbal()
        {
            Vessel vessel = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            List<ProtoCrewMember> crew = vessel == null ? null : vessel.GetVesselCrew();
            // Имя через Format: в displayName после него стоит знак рода.
            return crew == null || crew.Count == 0 ? null : Localizer.Format("<<1>>", crew[0].displayName);
        }

        private void Play(string line)
        {
            string text = Line(line);
            // Пробел в японском и китайском не ставится, а иероглиф читается дольше буквы.
            float read = 1.5f;
            foreach (char c in text) read += c > '\u2E80' ? 0.15f : 0.06f;
            _clip = Folder == null ? null : Load(LavaAssets.Data + "voice/" + Folder + "/" + line + ".wav");
            float length = _clip == null ? read : SameLanguage ? _clip.length : Mathf.Max(_clip.length, read);
            _left = length + Gap;
            _speaking = true;

            string who = line.EndsWith("K") && _kerbal != null ? _kerbal : line.EndsWith("K") ? null : Line("Control");
            string color = line.EndsWith("K") ? "#B4E51A" : "#7FC8FF";
            _message = ScreenMessages.PostScreenMessage(
                who == null ? text : "<color=" + color + ">" + who + ":</color> " + text, MessageLife, ScreenMessageStyle.LOWER_CENTER);
            if (_clip == null) return;
            _audio.clip = _clip;
            _audio.volume = GameSettings.VOICE_VOLUME;
            _audio.Play();
        }

        private void StopLine()
        {
            _speaking = false;
            _paused = false;
            if (_audio != null)
            {
                _audio.Stop();
                _audio.clip = null;
            }
            if (_clip != null) Destroy(_clip);
            _clip = null;
            ScreenMessage message = _message;
            _message = null;
            if (message != null) ScreenMessages.RemoveMessage(message);
        }

        private void Clear()
        {
            StopLine();
            _queue.Clear();
            _event = 0;
        }

        // Записи своего вида: WAV, 16 бит, один канал, данные сразу за заголовком в 44 байта. Нет записи - остаётся текст.
        private static AudioClip Load(string path)
        {
            const int header = 44;
            byte[] file = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
            if (file.Length <= header + 1 || BitConverter.ToInt16(file, 22) != 1 || BitConverter.ToInt16(file, 34) != 16)
            {
                Debug.LogWarning("[KerbIgni] Запись не прочиталась: " + path);
                return null;
            }
            var samples = new float[(file.Length - header) / 2];
            for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(file, header + 2 * i) / 32768f;
            AudioClip clip = AudioClip.Create("KerbIgniVoice", samples.Length, 1, BitConverter.ToInt32(file, 24), false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
