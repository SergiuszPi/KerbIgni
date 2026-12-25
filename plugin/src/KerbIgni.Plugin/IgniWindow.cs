using System;
using System.Globalization;
using System.Reflection;
using KSP.UI.Screens;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Окно Игни (решено автором 2026-12-23): история, прогноз, настройки вида планеты по вкладкам, справка кнопкой в
    /// заголовке, как
    /// в Kerb Navigator. Раньше каждая панель была своим окном, а включал их Kerb Navigator под отладкой, и
    /// без него игроку панели было не открыть. Открывается кнопкой на панели игры: историю читает игрок.
    /// Kerb Navigator показывает всё это и у себя, и в его настройках кнопку Игни можно убрать (решено автором 2026-12-23).
    /// Шестерёнка со страницей настроек убрана 2026-12-23, когда голос, отладка и «Детали» ушли со звездолётом в KerbRelic,
    /// и вернулась 2026-12-24 с кнопками отчёта и отзыва (выбор автора). Пока ни одна форма не настроена, её нет.
    /// Один объект на всю игру, щелчки только записывают намерение, состояние меняется в Update: между проходами одного
    /// кадра IMGUI число строк меняться не должно.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class IgniWindow : MonoBehaviour
    {
        private enum Page { History, Forecast, Planet }
        private enum Look { Atmo, Surface, Volcano, Crystal, Fountain, Season }

        private const string Lock = "KerbIgniWindow", BodyName = "Igni";
        private const int WindowId = 12230717;
        // Размеры окна Kerb Navigator (просьба автора 2026-12-23): ширина 600 и полоса прокрутки, высота как у его
        // настроек, «Контрактов» и «Атласа». Там высота своя у каждой вкладки, от 596 до 696, а здесь одна.
        private const float BaseWidth = 600, MaxHeight = 636, Margin = 12;
        private const float TabGap = 4;
        private const int MinTabFont = 11;
        // Размер «Закрыть» как на «Поиске кораблей» в Kerb Navigator (просьба автора 2026-12-23).
        private const float CloseHeight = 40, CloseWidth = 110;
        // Содержимое без полей окна и полосы прокрутки.
        internal const float ContentWidth = BaseWidth - 28 - 2;

        private float Width => BaseWidth + _skin.ScrollbarWidth;

        private IgniSkin _skin;
        private ClickShield _shield;
        private ApplicationLauncherButton _button;
        private Rect _window = new Rect(60, 90, BaseWidth, MaxHeight);
        private Vector2 _scroll;
        private bool _open, _hidden, _loading, _locked, _help, _settings, _launcher;
        private float _nextButton;
        private Page _page;
        private Look _look;
        private Action _pending;
        private readonly FeedbackPage _feedback = new FeedbackPage();

        /// <summary>Планета Игни или null. В цехе FlightGlobals может не быть, PSystemManager живёт во всех сценах.</summary>
        internal static CelestialBody FindIgni()
        {
            var bodies = FlightGlobals.fetch != null ? FlightGlobals.Bodies
                : PSystemManager.Instance != null ? PSystemManager.Instance.localBodies : null;
            return bodies == null ? null : bodies.Find(b => b != null && b.bodyName == BodyName);
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            RatingPrompt.CountLaunch();
            _shield = ClickShield.Create(transform);
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton);
            GameEvents.onGUIApplicationLauncherDestroyed.Add(LauncherGone);
            GameEvents.onGameSceneLoadRequested.Add(SceneLeaving);
            GameEvents.onLevelWasLoadedGUIReady.Add(SceneReady);
            GameEvents.onHideUI.Add(HideUi);
            GameEvents.onShowUI.Add(ShowUi);
        }

        private void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton);
            GameEvents.onGUIApplicationLauncherDestroyed.Remove(LauncherGone);
            GameEvents.onGameSceneLoadRequested.Remove(SceneLeaving);
            GameEvents.onLevelWasLoadedGUIReady.Remove(SceneReady);
            GameEvents.onHideUI.Remove(HideUi);
            GameEvents.onShowUI.Remove(ShowUi);
            RemoveButton();
            Hold(false);
        }

        private void SceneLeaving(GameScenes scene)
        {
            _loading = true;
            if (scene == GameScenes.MAINMENU) _open = false;
        }

        private void SceneReady(GameScenes scene)
        {
            _loading = false;
            // Скрытый по F2 интерфейс новая сцена показывает снова.
            _hidden = false;
        }

        private void HideUi() => _hidden = true;
        private void ShowUi() => _hidden = false;

        private void AddButton()
        {
            _launcher = true;
            // Без планеты (сломан Kopernicus или конфиг) показывать нечего.
            if (_button != null || ApplicationLauncher.Instance == null || FindIgni() == null || NavigatorReplaces()) return;
            const ApplicationLauncher.AppScenes scenes = ApplicationLauncher.AppScenes.SPACECENTER
                | ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW
                | ApplicationLauncher.AppScenes.VAB | ApplicationLauncher.AppScenes.SPH
                | ApplicationLauncher.AppScenes.TRACKSTATION;
            _button = ApplicationLauncher.Instance.AddModApplication(OpenWindow, () => _open = false,
                null, null, null, null, scenes, GameDatabase.Instance.GetTexture("KerbIgni/Icons/toolbar", false));
            // Окно переживает смену сцены открытым, а кнопка новая: без этого первый щелчок по ней ничего бы не делал.
            if (_open) _button.SetTrue(false);
        }

        // Окно оценки приходит первым, окно Игни - после любой его кнопки: замок ввода и панель под окном закрыли бы
        // кнопки вопроса.
        private void OpenWindow()
        {
            if (!RatingPrompt.Pending)
            {
                _open = true;
                return;
            }
            RatingPrompt.Run(score =>
            {
                if (_button != null) _button.SetTrue(false);
                _open = true;
                if (score > 0) _feedback.ShowReview(score);
            });
        }

        private void LauncherGone()
        {
            _launcher = false;
            RemoveButton();
        }

        // Настройку в Kerb Navigator меняют на ходу, и кнопка появляется или пропадает сразу, без смены сцены.
        private void WatchNavigator()
        {
            if (!_launcher || Time.unscaledTime < _nextButton) return;
            _nextButton = Time.unscaledTime + 0.5f;
            if (_button == null) AddButton();
            else if (NavigatorReplaces())
            {
                _open = false;
                RemoveButton();
            }
        }

        private void RemoveButton()
        {
            if (_button != null && ApplicationLauncher.Instance != null)
                ApplicationLauncher.Instance.RemoveModApplication(_button);
            _button = null;
        }

        private static bool SceneAllowed => HighLogic.LoadedSceneIsFlight || HighLogic.LoadedSceneIsEditor
            || HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedScene == GameScenes.TRACKSTATION;

        private bool Visible => _open && !_hidden && !_loading && SceneAllowed;

        private void Update()
        {
            WatchNavigator();
            Action pending = _pending;
            _pending = null;
            if (pending != null)
            {
                pending();
                // Поле под фокусом с закрытой вкладки держало бы клавиатуру.
                GUIUtility.keyboardControl = 0;
            }
            _feedback.Update();
            // Окно закрывают крестиком, кнопкой, значком на панели и Kerb Navigator: здесь все пути сходятся.
            if (!_open) _feedback.Clear();
            if (Visible && !Aside && _page == Page.Forecast) Forecast.Refresh();
            if (Visible && !Aside && _page == Page.Planet && _look == Look.Surface && SurfaceTuner.Instance != null)
                SurfaceTuner.Instance.Opened = true;
        }

        // Справка и настройки показываются вместо вкладок.
        private bool Aside => _help || _settings;

        private void Close()
        {
            _open = false;
            if (_button != null) _button.SetFalse(false);
        }

        private void Go(Action change)
        {
            _pending = () =>
            {
                change();
                _scroll = Vector2.zero;
            };
        }

        private void OnGUI()
        {
            if (!Visible)
            {
                _feedback.Unfocus();
                Hold(false);
                return;
            }
            if (_skin == null || _skin.Stale) _skin = new IgniSkin();
            GUI.skin = _skin.Skin;

            _window.width = Width;
            _window.height = Mathf.Min(MaxHeight, Screen.height - 2 * Margin);
            // Заголовок всегда остаётся на экране, иначе утащенное окно не вернуть.
            _window.x = Mathf.Clamp(_window.x, 100 - Width, Screen.width - 100);
            _window.y = Mathf.Clamp(_window.y, 0, Screen.height - 50);

            var mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            // Глубина решает, чьё окно получит щелчок, когда окна разных модов перекрываются.
            GUI.depth = _window.Contains(mouse) ? -100 : 0;
            _window = GUILayout.Window(WindowId, _window, Draw, string.Empty, _skin.Window);
            _shield.Cover(_window);

            // Пока курсор в поле отзыва, клавиши принадлежат ему, где бы ни была мышь: иначе пробел ушёл бы в ступень.
            // Щелчок мимо окна снимает фокус.
            if (_feedback.Typing && Event.current.type == EventType.MouseDown && !_window.Contains(Event.current.mousePosition))
                _feedback.Unfocus();

            // Без замка щелчок по окну берёт деталь или здание под ним.
            Hold(_window.Contains(mouse) || _feedback.Typing);
        }

        private void Hold(bool on)
        {
            if (on == _locked) return;
            _locked = on;
            if (on) InputLockManager.SetControlLock(ControlTypes.All, Lock);
            else InputLockManager.RemoveControlLock(Lock);
        }

        private bool TitleButton(int place, string glyph)
        {
            var rect = new Rect(Width - 36 - 32 * place, 10, 26, 26);
            bool pressed = GUI.Button(rect, GUIContent.none, _skin.TitleButton);
            GUI.Label(rect, glyph, _skin.Glyph);
            return pressed;
        }

        private bool CloseButton()
        {
            var rect = new Rect(Width - 36, 10, 26, 26);
            bool pressed = GUI.Button(rect, GUIContent.none, _skin.TitleButton);
            float inset = (rect.width - CrossIcon.Size) / 2;
            GUI.DrawTexture(new Rect(rect.x + inset, rect.y + inset, CrossIcon.Size, CrossIcon.Size), CrossIcon.Texture);
            return pressed;
        }

        private void Draw(int id)
        {
            GUILayout.Label(Loc.Story("Window"), _skin.Title);
            if (CloseButton()) _pending = Close;
            // Страница отчёта и отзыва занимает окно целиком: вкладки увели бы с неё, а вернуться было бы нечем.
            if (_feedback.Open)
            {
                _feedback.Draw(_skin, ContentWidth);
                GUI.DragWindow(new Rect(0, 0, Width, 44));
                return;
            }
            if (TitleButton(1, _help ? "←" : "?")) Go(() => { _help = !_help; _settings = false; });
            if (FeedbackPage.ReportConfigured || FeedbackPage.ReviewConfigured) SettingsButton();

            float full = Width - _skin.Window.padding.horizontal;
            // Щелчок по вкладке, и по открытой тоже, закрывает справку и настройки.
            Strip((Page[])Enum.GetValues(typeof(Page)), _page, full, 30, Aside, p => { _page = p; _help = _settings = false; });
            _skin.Separator();
            bool planet = !Aside && _page == Page.Planet;
            if (planet)
            {
                Strip((Look[])Enum.GetValues(typeof(Look)), _look, full, 28, false, l => _look = l);
                GUILayout.Space(4);
            }

            const float width = ContentWidth;
            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, _skin.Scrollbar, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(width));
            if (_help) DrawHelp(width);
            else if (_settings) DrawSettings(width);
            else if (planet) DrawPlanet(width);
            else if (_page == Page.Forecast) Forecast.Draw(_skin, width);
            else DrawHistory(width);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            // Внизу, как в Kerb Navigator: у справки «Назад», у вкладок «Закрыть», чтобы не вести мышь к крестику.
            _skin.Separator();
            if (Aside)
            {
                if (GUILayout.Button(Loc.Story("Back"))) Go(() => _help = _settings = false);
            }
            else
            {
                GUILayout.BeginHorizontal();
                // Кнопки вкладки в том же ряду, а не под ползунками: до них приходилось прокручивать (просьба автора 2026-12-23).
                DrawButtons();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Loc.Story("Close"), GUILayout.Height(CloseHeight), GUILayout.MinWidth(CloseWidth))) _pending = Close;
                GUILayout.EndHorizontal();
            }
            GUI.DragWindow(new Rect(0, 0, Width, 44));
        }

        private void SettingsButton()
        {
            if (_settings)
            {
                if (TitleButton(2, "←")) Go(() => _settings = false);
                return;
            }
            var rect = new Rect(Width - 36 - 32 * 2, 10, 26, 26);
            if (GUI.Button(rect, GUIContent.none, _skin.TitleButton)) Go(() => { _settings = true; _help = false; });
            float inset = (rect.width - GearIcon.Size) / 2;
            GUI.DrawTexture(new Rect(rect.x + inset, rect.y + inset, GearIcon.Size, GearIcon.Size), GearIcon.Texture);
        }

        private void DrawSettings(float width)
        {
            GUILayout.Label(Loc.Story("FeedbackSettingsTitle"), _skin.Header, GUILayout.Width(width));
            _feedback.DrawEntries();
        }

        // Вкладки по ширине подписей, лишняя ширина поровну. Меряется жирным: открытая вкладка не должна обрезаться.
        // Немецкие и французские подписи длиннее русских: шрифт ряда уменьшается, пока он не поместится.
        private void Strip<T>(T[] list, T current, float width, float height, bool reopen, Action<T> choose) where T : struct
        {
            float available = width - TabGap * (list.Length - 1), needed;
            var widths = new float[list.Length];
            int size = IgniSkin.SmallSize;
            while (true)
            {
                _skin.Tab.fontSize = _skin.TabActive.fontSize = size;
                needed = 0;
                for (int i = 0; i < list.Length; i++)
                    needed += widths[i] = _skin.TabActive.CalcSize(new GUIContent(Loc.Story("Tab" + list[i]))).x;
                if (needed <= available || size <= MinTabFont) break;
                size--;
            }
            float extra = Mathf.Max(0, (available - needed) / list.Length);

            GUILayout.BeginHorizontal(GUILayout.Height(height));
            for (int i = 0; i < list.Length; i++)
            {
                if (i > 0) GUILayout.Space(TabGap);
                T picked = list[i];
                bool on = picked.Equals(current);
                if (GUILayout.Button(Loc.Story("Tab" + picked), on ? _skin.TabActive : _skin.Tab,
                        GUILayout.Width(widths[i] + extra), GUILayout.Height(height)) && (!on || reopen))
                    Go(() => choose(picked));
            }
            GUILayout.EndHorizontal();
        }

        private void Section(float width, string key)
        {
            GUILayout.Label(Loc.Story(key + "Title"), _skin.Header, GUILayout.Width(width));
            GUILayout.Label(Loc.Story(key + "Text"), _skin.Paragraph, GUILayout.Width(width));
            GUILayout.Space(4);
        }

        private void Sections(float width, string prefix, int from, int to)
        {
            for (int i = from; i <= to; i++) Section(width, prefix + i.ToString(CultureInfo.InvariantCulture));
        }

        private void DrawHelp(float width)
        {
            // Help2 говорила, как найти звездолёт, и ушла с ним в KerbRelic; номера остальных не сдвинуты, чтобы не менять ключи.
            Sections(width, "Help", 1, 1);
            Section(width, "Route");
            GUILayout.Label(Loc.Story(NavigatorInstalled ? "RouteHave" : "RouteOffer"), _skin.Paragraph, GUILayout.Width(width));
            // Только открывает страницу в браузере: сам мод ничего не скачивает.
            if (!NavigatorInstalled) NavigatorLink();
            Sections(width, "Help", 3, 5);
        }

        // Kerb Navigator не обязателен (решено автором 2026-12-23), ссылки на его сборку нет: проверяется только имя.
        private static Assembly _navigator;
        private static bool _navigatorSearched;

        private static bool NavigatorInstalled => Navigator != null;

        private static Assembly Navigator
        {
            get
            {
                if (_navigatorSearched) return _navigator;
                _navigatorSearched = true;
                foreach (AssemblyLoader.LoadedAssembly loaded in AssemblyLoader.loadedAssemblies)
                    if (loaded.assembly.GetName().Name == "KerbNavigator") _navigator = loaded.assembly;
                return _navigator;
            }
        }

        // Просит ли Kerb Navigator убрать кнопку: игрок включил это в его настройках, и всё из окна Игни там есть. Одного
        // имени сборки мало: старый Kerb Navigator страниц Игни не знает, и игрок остался бы без окна. Свойства нет или
        // оно упало - кнопка остаётся. По этому методу он узнаёт, что Игни умеет убирать кнопку: не переименовывать.
        private static bool NavigatorReplaces()
        {
            try
            {
                if (!_replacesSearched)
                {
                    _replacesSearched = true;
                    MethodInfo get = Navigator?.GetType("KerbNavigator.Ui.IgniLink")?.GetProperty("ReplacesWindow",
                        BindingFlags.Static | BindingFlags.Public)?.GetGetMethod();
                    if (get != null) _replaces = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), get);
                }
                bool yes = _replaces != null && _replaces();
                if (yes != _replaced) Debug.Log("[KerbIgni] Kerb Navigator: кнопка Игни " + (yes ? "убрана" : "возвращена"));
                return _replaced = yes;
            }
            catch (Exception e)
            {
                _replaces = null;
                Debug.LogWarning("[KerbIgni] Kerb Navigator не ответил, кнопка своя: " + e);
                return false;
            }
        }

        private static bool _replacesSearched, _replaced;
        private static Func<bool> _replaces;

        private static void NavigatorLink()
        {
            if (GUILayout.Button(Loc.Story("RouteOpen"), GUILayout.ExpandWidth(false)))
                Application.OpenURL("https://sergiuszpi.github.io/KerbNavigator/");
        }

        private void DrawHistory(float width)
        {
            Sections(width, "Planet", 1, 4);
        }

        private void DrawPlanet(float width)
        {
            if (_look == Look.Atmo)
            {
                if (AtmoTuner.Instance != null && AtmoTuner.Instance.Ready) AtmoTuner.Instance.Draw();
                else GUILayout.Label(Loc.Story("NoteAtmo"), _skin.Paragraph, GUILayout.Width(width));
            }
            else if (_look == Look.Surface && SurfaceTuner.Instance != null && SurfaceTuner.Instance.Ready) SurfaceTuner.Instance.Draw();
            else if (_look != Look.Surface && VolcanoTuner.Instance != null && VolcanoTuner.Instance.Ready)
            {
                if (_look == Look.Volcano) VolcanoTuner.Instance.Draw();
                else if (_look == Look.Crystal) VolcanoTuner.Instance.DrawCrystals();
                else if (_look == Look.Fountain) VolcanoTuner.Instance.DrawFountains();
                else VolcanoTuner.Instance.DrawSeason();
            }
            else GUILayout.Label(Loc.Story("NoteFlight"), _skin.Paragraph, GUILayout.Width(width));

            if (NavigatorInstalled) return;
            _skin.Separator();
            GUILayout.Label(Loc.Story("PlanetOffer"), _skin.Note, GUILayout.Width(width));
            NavigatorLink();
        }

        private void DrawButtons()
        {
            if (_page != Page.Planet) return;
            if (_look == Look.Atmo)
            {
                if (AtmoTuner.Instance != null && AtmoTuner.Instance.Ready) AtmoTuner.Instance.DrawButtons();
            }
            else if (_look == Look.Surface)
            {
                if (SurfaceTuner.Instance != null && SurfaceTuner.Instance.Ready) SurfaceTuner.Instance.DrawButtons();
            }
            else if (VolcanoTuner.Instance != null && VolcanoTuner.Instance.Ready)
            {
                if (_look == Look.Volcano) VolcanoTuner.Instance.DrawButtons();
                else if (_look == Look.Crystal) VolcanoTuner.Instance.DrawCrystalButtons();
                else if (_look == Look.Fountain) VolcanoTuner.Instance.DrawFountainButtons();
                else VolcanoTuner.Instance.DrawSeasonButtons();
            }
        }

        /// <summary>Кнопка нижнего ряда: по высоте как «Закрыть», по ширине как подпись.</summary>
        internal static bool FooterButton(string text)
            => GUILayout.Button(text, GUILayout.Height(CloseHeight), GUILayout.ExpandWidth(false));

        /// <summary>
        /// Строка с ползунком, общая для всех вкладок настройки. Исходное значение <paramref name="start"/> всегда в
        /// середине (просьба автора 2026-12-23): левая половина идёт от него до <paramref name="min"/>, правая до
        /// <paramref name="max"/>. Симметричная шкала потеряла бы часть пределов или вышла за допустимое.
        /// </summary>
        internal static float Slider(string label, float value, float min, float start, float max, string format)
        {
            const float labelWidth = 320, barWidth = 170, barHeight = 16, gap = 8;
            GUIStyle text = GUI.skin.label;
            var name = new GUIContent(label);
            float height = Mathf.Max(26, text.CalcHeight(name, labelWidth));
            Rect row = GUILayoutUtility.GetRect(ContentWidth, height, GUIStyle.none, GUILayout.ExpandWidth(false));
            GUI.Label(new Rect(row.x, row.y, labelWidth, height), name, text);

            // На краю шкалы середины нет: там обычный ползунок.
            float middle = start > min && start < max ? start : (min + max) / 2;
            float old = value <= middle ? 0.5f * Mathf.InverseLerp(min, middle, value)
                : 0.5f + 0.5f * Mathf.InverseLerp(middle, max, value);
            var bar = new Rect(row.x + labelWidth + gap, row.y + (height - barHeight) / 2, barWidth, barHeight);
            float now = GUI.HorizontalSlider(bar, old, 0, 1);
            // Нетронутый ползунок возвращает число как есть: пересчёт туда и обратно менял бы его в последнем знаке.
            if (now != old)
                value = now <= 0.5f ? Mathf.Lerp(min, middle, 2 * now) : Mathf.Lerp(middle, max, 2 * now - 1);

            var number = new GUIContent(value.ToString(format, CultureInfo.InvariantCulture));
            GUI.Label(new Rect(bar.xMax + gap, row.y, ContentWidth - labelWidth - barWidth - 2 * gap, height), number, text);
            return value;
        }
    }
}
