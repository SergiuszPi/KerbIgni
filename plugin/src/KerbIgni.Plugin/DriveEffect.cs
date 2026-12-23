using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Струя и гул двигателя антиматерии в полёте (2026-12-23): сама струя в DrivePlume, звук в DriveSound, здесь тяга и место. Свой шейдер,
    /// а не Waterfall: лишняя зависимость игроку не нужна.
    /// </summary>
    public class KerbIgniDrivePlume : PartModule
    {
        // Доля полной тяги в секунду: струя разгорается и гаснет, а не щёлкает.
        private const float Rise = 2.5f, Fall = 3.5f;

        // Шейдера нет - ошибка уже в журнале, второй раз набор не спрашиваем каждый кадр.
        private static bool _failed;

        private ModuleEngines _engine;
        private DrivePlume _plume;
        private float _level;
        private static AudioClip _hum;
        private AudioSource _sound;

        public override void OnStart(StartState state)
        {
            _engine = part.FindModuleImplementing<ModuleEngines>();
        }

        private void LateUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || _engine == null) return;
            bool burning = _engine.EngineIgnited && !_engine.flameout && vessel != null && !vessel.packed && _engine.maxThrust > 0;
            // По настоящей тяге, а не по газу: ограничитель тяги, пустой бак и воздух учитываются сами.
            float target = burning ? Mathf.Clamp01(_engine.finalThrust / _engine.maxThrust) : 0;
            _level = Mathf.MoveTowards(_level, target, (target > _level ? Rise : Fall) * Time.deltaTime);

            Hum();
            if (_level <= 0)
            {
                if (_plume != null) _plume.Set(0);
                return;
            }
            if (_plume == null && !Create()) return;
            // Не ребёнок детали: иначе подсветка детали красила бы струю, а свечение гравитации считало бы её частью корабля.
            Transform nozzle = _engine.thrustTransforms.Count > 0 ? _engine.thrustTransforms[0] : part.transform;
            _plume.Root.position = nozzle.position;
            _plume.Root.rotation = nozzle.rotation;
            _plume.Set(_level);
        }

        // Звук отдельно от струи: без шейдеров двигатель всё равно гудит.
        private void Hum()
        {
            if (_level <= 0)
            {
                if (_sound != null && _sound.isPlaying) _sound.Stop();
                return;
            }
            if (_sound == null)
            {
                if (_hum == null)
                {
                    float[] data = DriveSound.Loop();
                    _hum = AudioClip.Create("KerbIgniDriveHum", data.Length, 1, DriveSound.Rate, false);
                    _hum.SetData(data, 0);
                    DontDestroyOnLoad(_hum);
                }
                _sound = gameObject.AddComponent<AudioSource>();
                _sound.clip = _hum;
                _sound.loop = true;
                _sound.playOnAwake = false;
                _sound.spatialBlend = 1;
                _sound.dopplerLevel = 0;
                _sound.rolloffMode = AudioRolloffMode.Logarithmic;
                _sound.minDistance = 12;
                _sound.maxDistance = 1000;
            }
            _sound.volume = FlightDriver.Pause || MapView.MapIsEnabled ? 0 : 0.8f * DriveSound.Volume(_level) * GameSettings.SHIP_VOLUME;
            _sound.pitch = DriveSound.Pitch(_level);
            if (!_sound.isPlaying) _sound.Play();
        }

        private bool Create()
        {
            if (_failed) return false;
            Shader beam = LavaAssets.Shader("KerbIgni/DriveBeam"), field = LavaAssets.Shader("KerbIgni/DriveField");
            if (beam == null || field == null)
            {
                _failed = true;
                return false;
            }
            _plume = new DrivePlume(beam, field);
            return true;
        }

        private void OnDestroy()
        {
            if (_plume != null) _plume.Destroy();
            _plume = null;
        }
    }
}
