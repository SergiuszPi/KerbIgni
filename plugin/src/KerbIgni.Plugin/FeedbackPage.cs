using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using KSP.Localization;
using UnityEngine;
using UnityEngine.Networking;

namespace KerbIgni
{
    /// <summary>
    /// «Сообщить о проблеме» и отзыв с оценкой (2026-12-24, просьба автора): своя страница в окне Игни, отправка в
    /// Google Форму прямо из игры. Это единственное место мода, которое выходит в сеть, и только по кнопке «Отправить»
    /// (AGENTS.md, «Отправка данных через интернет»). Рисование только ставит намерения, всё меняет <see cref="Update"/>:
    /// между проходами одного кадра IMGUI число строк меняться не должно.
    /// </summary>
    internal sealed class FeedbackPage
    {
        private enum Kind { Report, Review }

        private enum Status { None, Sending, Sent, Failed }

        /// <summary>
        /// Форма отчётов: адрес <c>.../viewform</c> и номера полей. Пока адрес пуст, кнопки «Сообщить о проблеме» нет.
        /// Форму и номера даёт скрипт <c>tools/report-form.gs</c>.
        /// </summary>
        private const string ReportForm =
            "https://docs.google.com/forms/d/e/1FAIpQLSflVtSWrYYv8owN7e8AIucDg6Q9RzaU4oLjjNiiOTk4MU50hQ/viewform";
        private const string ReportModEntry = "entry.1398486852", ReportVersionEntry = "entry.1279173654",
            ReportGameEntry = "entry.2132812217", ReportLanguageEntry = "entry.1896177703",
            ReportTextEntry = "entry.211383666", ReportLogEntry = "entry.249237009";

        /// <summary>
        /// Форма отзывов, одна на все языки: игрок саму форму не видит, язык приходит своим полем. Пока адрес пуст, оценку
        /// не просят. Форму и номера даёт <c>tools/review-form.gs</c>.
        /// </summary>
        private const string ReviewForm =
            "https://docs.google.com/forms/d/e/1FAIpQLSen4lIv0NNF1I5bwDEdazSagTNKKjgXslf-OELixiZyWkBFsw/viewform";
        private const string ReviewScoreEntry = "entry.150820856", ReviewTextEntry = "entry.1858498501",
            ReviewVersionEntry = "entry.1023389709", ReviewLanguageEntry = "entry.141994005";

        private const string ModName = "Kerb Igni";
        private const string TextName = "igniFeedbackText";
        private const int TextLimit = 4000;
        private const int TimeoutSeconds = 30;
        private const float StarSize = 36f, LabelWidth = 130f;

        /// <summary>Конца журнала такой длины хватает на тысячи строк мода, а читается он мгновенно.</summary>
        private const int LogTailBytes = 4 * 1024 * 1024;

        private static readonly Color Dim = new Color(1f, 1f, 1f, 0.25f);
        private static string _version;

        private Kind _kind, _sentKind;
        private Status _status;
        private Vector2 _scroll;
        private string _report = string.Empty, _review = string.Empty;
        private bool _attach = true;
        private int _score;

        private int? _pendingScore;
        private bool _pendingAttach, _send, _back;
        private Kind? _pendingKind;

        private UnityWebRequest _request;
        private Texture2D _star;
        private GUIStyle _area, _check;
        private IgniSkin _stylesOf;

        public static bool ReportConfigured => FeedbackPost.Endpoint(ReportForm).Length > 0;

        public static bool ReviewConfigured => FeedbackPost.Endpoint(ReviewForm).Length > 0;

        public bool Open { get; private set; }

        /// <summary>Курсор в поле текста: клавиши должны идти в него, где бы ни была мышь.</summary>
        public bool Typing { get; private set; }

        /// <summary>Кнопки входа на страницу, из отрисовки. Пока форма не настроена, кнопки нет.</summary>
        public void DrawEntries()
        {
            if (ReportConfigured && GUILayout.Button(Loc.Story("FeedbackReportButton"), GUILayout.ExpandWidth(false)))
                _pendingKind = Kind.Report;
            if (ReviewConfigured && GUILayout.Button(Loc.Story("FeedbackRateButton"), GUILayout.ExpandWidth(false)))
                _pendingKind = Kind.Review;
        }

        /// <summary>Не из отрисовки.</summary>
        public void ShowReport() => Show(Kind.Report);

        /// <summary>Не из отрисовки; <paramref name="score"/> 0 - звёзды ещё не выбраны.</summary>
        public void ShowReview(int score)
        {
            Show(Kind.Review);
            if (score > 0) _score = score;
        }

        private void Show(Kind kind)
        {
            Open = true;
            _kind = kind;
            _scroll = Vector2.zero;
            if (_request == null) _status = Status.None;
        }

        /// <summary>Уход со страницы набранное оставляет, стирает только закрытие окна мода (<see cref="Clear"/>).</summary>
        public void Close()
        {
            Open = false;
            Typing = false;
            _back = false;
            _send = false;
        }

        /// <summary>Окно мода закрыли: следующий отчёт и отзыв с пустыми полями (просьба автора, 2026-12-24).</summary>
        public void Clear()
        {
            Close();
            _report = string.Empty;
            _review = string.Empty;
            // 2026-12-25: стирались только тексты, и при следующем открытии звёзды стояли прежние.
            _score = 0;
            _pendingScore = null;
            if (_request == null) _status = Status.None;
        }

        /// <summary>Поле потеряло клавиатуру: щелчок мимо окна или окно спрятано.</summary>
        public void Unfocus()
        {
            if (!Typing) return;
            Typing = false;
            GUIUtility.keyboardControl = 0;
        }

        /// <summary>Каждый кадр, и при закрытом окне: ответ на отправку приходит позже.</summary>
        public void Update()
        {
            if (_request != null && _request.isDone) Finish();
            if (_pendingKind.HasValue)
            {
                Show(_pendingKind.Value);
                _pendingKind = null;
            }
            if (_pendingScore.HasValue)
            {
                _score = _pendingScore.Value;
                _pendingScore = null;
            }
            if (_pendingAttach)
            {
                _pendingAttach = false;
                _attach = !_attach;
            }
            if (_send)
            {
                _send = false;
                Send();
            }
            if (_back)
            {
                Close();
                // Поле под фокусом с закрытой страницы держало бы клавиатуру.
                GUIUtility.keyboardControl = 0;
            }
        }

        private void Send()
        {
            if (_request != null) return;
            try
            {
                string url = FeedbackPost.Endpoint(_kind == Kind.Report ? ReportForm : ReviewForm);
                if (url.Length == 0) return;
                List<KeyValuePair<string, string>> fields = _kind == Kind.Report ? ReportFields() : ReviewFields();
                byte[] body = new UTF8Encoding(false).GetBytes(FeedbackPost.Body(fields));
                _request = new UnityWebRequest(url, "POST")
                {
                    uploadHandler = new UploadHandlerRaw(body),
                    downloadHandler = new DownloadHandlerBuffer(),
                    // Форма с обязательным входом ответила бы переадресацией на вход: это не «отправлено».
                    redirectLimit = 0,
                    timeout = TimeoutSeconds
                };
                _request.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
                _request.SendWebRequest();
                _sentKind = _kind;
                _status = Status.Sending;
                // Текста сообщения в журнале нет: журнал игроки выкладывают открыто.
                Debug.Log("[KerbIgni] сообщение автору: отправляю, байт " + body.Length);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[KerbIgni] сообщение автору не отправилось: " + e);
                Abort();
                _status = Status.Failed;
            }
        }

        private void Finish()
        {
            long code = _request.responseCode;
            string error = _request.error;
            bool ok = code == 200 && string.IsNullOrEmpty(error);
            Abort();
            Debug.Log("[KerbIgni] сообщение автору: статус " + code + (ok ? "" : ", " + error));
            _status = ok ? Status.Sent : Status.Failed;
            if (!ok) return;
            if (_sentKind == Kind.Report) _report = string.Empty;
            else
            {
                _review = string.Empty;
                _score = 0;
                // Оценившим игрок считается только здесь, после ответа формы (решение автора 2026-12-24).
                RatingPrompt.Rated();
            }
        }

        private void Abort()
        {
            if (_request == null) return;
            _request.Dispose();
            _request = null;
        }

        private List<KeyValuePair<string, string>> ReportFields()
        {
            return new List<KeyValuePair<string, string>>
            {
                Field(ReportModEntry, ModName),
                Field(ReportVersionEntry, Version),
                Field(ReportGameEntry, Versioning.GetVersionString()),
                Field(ReportLanguageEntry, Localizer.CurrentLanguage),
                Field(ReportTextEntry, _report.Trim()),
                Field(ReportLogEntry, _attach ? Log() : ""),
            };
        }

        private List<KeyValuePair<string, string>> ReviewFields()
        {
            return new List<KeyValuePair<string, string>>
            {
                Field(ReviewScoreEntry, _score.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                Field(ReviewTextEntry, _review.Trim()),
                Field(ReviewVersionEntry, Version),
                Field(ReviewLanguageEntry, Localizer.CurrentLanguage),
            };
        }

        private static KeyValuePair<string, string> Field(string entry, string value)
            => new KeyValuePair<string, string>(entry, value);

        /// <summary>Не прочитался журнал - отчёт уходит без него, но с причиной: сообщение важнее.</summary>
        private static string Log()
        {
            try
            {
                var lines = new List<string>();
                string path = Path.Combine(KSPUtil.ApplicationRootPath, "KSP.log");
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (file.Length > LogTailBytes) file.Seek(-LogTailBytes, SeekOrigin.End);
                    using (var reader = new StreamReader(file, Encoding.UTF8))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null) lines.Add(line);
                    }
                }
                return LogExcerpt.Build(lines, Environment.UserName);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[KerbIgni] сообщение автору: журнал не прочитан: " + e.Message);
                // Только вид ошибки: в её тексте путь с именем пользователя.
                return "KSP.log: " + e.GetType().Name;
            }
        }

        /// <summary>Версия с коротким коммитом: по нему видно, из какой сборки отчёт.</summary>
        private static string Version
        {
            get
            {
                if (_version != null) return _version;
                Assembly assembly = typeof(FeedbackPage).Assembly;
                var info = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
                    assembly, typeof(AssemblyInformationalVersionAttribute));
                string version = info != null ? info.InformationalVersion : assembly.GetName().Version.ToString(3);
                int plus = version.IndexOf('+');
                return _version = plus >= 0 && version.Length > plus + 8 ? version.Substring(0, plus + 8) : version;
            }
        }

        public void Draw(IgniSkin skin, float width)
        {
            if (_area == null || _stylesOf != skin) MakeStyles(skin);
            bool report = _kind == Kind.Report;
            GUILayoutOption wide = GUILayout.Width(width);
            GUILayout.Label(Loc.Story(report ? "FeedbackReportTitle" : "FeedbackReviewTitle"), skin.Header, wide);

            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, skin.Scrollbar, GUILayout.ExpandHeight(true));
            bool was = GUI.enabled;
            Fixed(skin, Loc.Story("FeedbackMod"), ModName, width);
            Fixed(skin, Loc.Story("FeedbackVersion"), Version, width);
            if (!report) DrawStars(skin, width);

            GUILayout.Label(Loc.Story(report ? "FeedbackWhat" : "FeedbackReview"), GUI.skin.label, wide);
            GUI.SetNextControlName(TextName);
            if (report)
            {
                _report = GUILayout.TextArea(_report, TextLimit, _area, wide, GUILayout.MinHeight(140f));
                if (GUILayout.Toggle(_attach, Loc.Story("FeedbackAttach"), _check, wide) != _attach) _pendingAttach = true;
                GUILayout.Label(Loc.Story("FeedbackLogNote"), skin.Note, wide);
            }
            else _review = GUILayout.TextArea(_review, TextLimit, _area, wide, GUILayout.MinHeight(110f));
            Typing = GUI.GetNameOfFocusedControl() == TextName;

            GUILayout.Space(6f);
            // В отчёте нужен текст, в отзыве - оценка: без неё форма ответ не примет.
            bool ready = report ? _report.Trim().Length > 0 : _score > 0;
            GUI.enabled = was && ready && _status != Status.Sending;
            if (GUILayout.Button(Loc.Story("FeedbackSend"), GUILayout.ExpandWidth(false))) _send = true;
            GUI.enabled = was;
            if (_status == Status.Sending) GUILayout.Label(Loc.Story("FeedbackSending"), skin.Paragraph, wide);
            else if (_status == Status.Sent) GUILayout.Label(Loc.Story("FeedbackSent"), skin.Paragraph, wide);
            else if (_status == Status.Failed) GUILayout.Label(Loc.Story("FeedbackFailed"), skin.Paragraph, wide);
            GUILayout.Label(Loc.Story("FeedbackWhere"), skin.Note, wide);
            GUILayout.EndScrollView();

            skin.Separator();
            if (GUILayout.Button(Loc.Story("Back"))) _back = true;
        }

        private void MakeStyles(IgniSkin skin)
        {
            _stylesOf = skin;
            GUIStyle text = skin.Skin.label;
            _area = new GUIStyle(HighLogic.Skin.textArea)
            {
                font = text.font, fontSize = text.fontSize, alignment = TextAnchor.UpperLeft, wordWrap = true
            };
            _check = new GUIStyle(HighLogic.Skin.toggle) { font = text.font, fontSize = text.fontSize, wordWrap = true };
        }

        /// <summary>Заполненное модом: видно, но не меняется.</summary>
        private static void Fixed(IgniSkin skin, string label, string value, float width)
        {
            GUILayout.BeginHorizontal(GUILayout.Width(width));
            GUILayout.Label(label, GUI.skin.label, GUILayout.Width(LabelWidth));
            GUILayout.Label(value, skin.Note);
            GUILayout.EndHorizontal();
        }

        private void DrawStars(IgniSkin skin, float width)
        {
            if (_star == null) _star = StarIcon.Make(72);
            GUILayout.Label(Loc.Story("FeedbackScore"), GUI.skin.label, GUILayout.Width(width));
            GUILayout.BeginHorizontal(GUILayout.Width(width));
            for (int i = 1; i <= 5; i++)
            {
                Rect rect = GUILayoutUtility.GetRect(StarSize, StarSize, GUILayout.Width(StarSize));
                Color color = GUI.color;
                if (i > _score) GUI.color = color * Dim;
                GUI.DrawTexture(rect, _star);
                GUI.color = color;
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) _pendingScore = i;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
    }
}
