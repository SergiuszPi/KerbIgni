using System;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Ход истории Игни в сохранении (решено автором 2026-12-23): про звездолёт в окне ничего нет, пока его не нашёл
    /// обзор с орбиты; после доклада о чертежах учёные изучают данные, и через StudyDays открывается вся история.
    /// Срок хранится концом, а не остатком: ускорение времени и дальние полёты его не сбивают.
    /// Имя класса - имя узла в сохранении, не переименовывать.
    /// </summary>
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.SPACECENTER, GameScenes.FLIGHT,
        GameScenes.TRACKSTATION, GameScenes.EDITOR)]
    public class KerbIgniStory : ScenarioModule
    {
        /// <summary>Сколько суток игры длится первичное изучение.</summary>
        private const int StudyDays = 30;
        private const string BodyName = "Igni";

        [KSPField(isPersistant = true)]
        public bool found;

        // Время игры, когда изучение закончится; 0 - данных ещё нет.
        [KSPField(isPersistant = true)]
        public double studyEnd;

        [KSPField(isPersistant = true)]
        public bool studied;

        // Какие диалоги (StoryVoice) уже были: бит на событие.
        [KSPField(isPersistant = true)]
        public int told;

        private float _next;
        private bool _failed;

        public static KerbIgniStory Instance { get; private set; }

        public bool Studying => studyEnd > 0 && !studied;

        public double Remaining => Math.Max(0, studyEnd - Planetarium.GetUniversalTime());

        public bool WasTold(int what) => (told & 1 << what) != 0;

        public void Tell(int what) => told |= 1 << what;

        /// <summary>
        /// Звездолёт рядом. После доклада о чертежах удивляться ему поздно, а в песочнице докладов нет, и там срок изучения
        /// идёт с самого обзора: молчим только после его конца.
        /// </summary>
        public void Approach()
        {
            if (!studied && (studyEnd <= 0 || Sandbox)) StoryVoice.Say(StoryVoice.Near);
        }

        public override void OnAwake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_failed || studied || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                bool reported = Reported();
                // Корабль могли найти и без обзора, пешком: после доклада о нём молчать поздно.
                if (!found && (reported || Scanned()))
                {
                    found = true;
                    Debug.Log("[KerbIgni] История: звездолёт найден");
                    if (!reported) StoryVoice.Say(StoryVoice.Scan);
                }
                if (studyEnd <= 0 && (reported || found && Sandbox))
                {
                    studyEnd = Planetarium.GetUniversalTime() + StudyDays * (double)KSPUtil.dateTimeFormatter.Day;
                    Debug.Log("[KerbIgni] История: изучение данных до " + studyEnd.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
                    // В песочнице передавать нечего: «Данные у нас» было бы неправдой.
                    if (reported && !Sandbox) StoryVoice.Say(StoryVoice.Data);
                }
                if (studyEnd <= 0 || Remaining > 0) return;
                studied = true;
                Debug.Log("[KerbIgni] История: данные изучены");
                StoryVoice.Say(StoryVoice.Done);
                BlueprintsFinder.Announce(Loc.Story("Studied"), Loc.Story("Window"));
            }
            catch (Exception e)
            {
                _failed = true;
                Debug.LogError("[KerbIgni] История остановлена: " + e);
            }
        }

        // Докладов в песочнице не бывает: там изучение начинается сразу после обзора.
        private static bool Sandbox => HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.SANDBOX;

        // Без Центра исследований IsUnlocked отвечает «да», а при загрузке сцены его какое-то время нет и в карьере:
        // без этой проверки история открылась бы сама.
        private static bool Reported() => ResearchAndDevelopment.Instance != null && BlueprintsPatch.IsUnlocked();

        // То же условие, что у метки на карте (RuinsMarker): история и метка появляются вместе.
        private static bool Scanned()
        {
            if (!RuinsSite.Chosen || ResourceMap.Instance == null || ResourceScenario.Instance == null) return false;
            CelestialBody body = IgniWindow.FindIgni();
            return body != null && ResourceMap.Instance.IsPlanetScanned(body.flightGlobalsIndex);
        }
    }
}
