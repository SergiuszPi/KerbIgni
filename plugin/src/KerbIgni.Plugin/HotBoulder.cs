using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Остывающая глыба вулканической бомбы (2026-12-23): где лежит, когда упала, насколько свежая. Лежит до конца сезона.
    /// Список ведёт LavaBombs; для науки сезона (этап 15) отсюда берутся <see cref="Nearest"/>, <see cref="Freshness"/>,
    /// <see cref="Position"/> и <see cref="Body"/>. Сама глыба существует и без картинки: далёкие не рисуются.
    /// </summary>
    internal sealed class HotBoulder
    {
        /// <summary>Глыбы вокруг активного аппарата, и показанные, и нет.</summary>
        public static readonly List<HotBoulder> Known = new List<HotBoulder>();

        // Слой рельефа, а на нём имя россыпи: её лучи за землёй пропускают предметы с этим именем (ScatterField.TryLand).
        private const int TerrainLayer = 15;
        // Слои деталей и кербонавта, как в ScatterSolid.
        private const int VesselLayers = (1 << 0) | (1 << 17);
        private const double RayUp = 20, RayTrust = 5;
        // Дымит, пока свежее этого.
        private const double SmokeFreshness = 0.75;

        public readonly double Latitude, Longitude;
        /// <summary>Метры от вулкана на восток и на север.</summary>
        public readonly double X, Y;
        /// <summary>Время падения, с.</summary>
        public readonly double Fell;
        /// <summary>Поперечник, м.</summary>
        public readonly float Size;

        private readonly CelestialBody _planet;
        private readonly double _seed;
        // Разбилась об аппарат, утонула в лаве или на её месте уже стоит аппарат: её нет.
        private bool _gone, _landed;
        private double _ground;
        private GameObject _root;
        private ParticleSystem _smoke;

        public HotBoulder(CelestialBody planet, BombFall bomb, double x, double y, float size)
        {
            _planet = planet;
            _seed = bomb.Seed;
            X = x;
            Y = y;
            Fell = bomb.Hit;
            Size = size;
            GroundRules.ToLatLon(planet.Radius, x, y, out Latitude, out Longitude);
        }

        /// <summary>Свежесть сейчас: 1 - только упала, 0 - остыла.</summary>
        public double Freshness => GroundRules.Freshness(Planetarium.GetUniversalTime() - Fell);

        /// <summary>Место в мире сейчас, у земли.</summary>
        public Vector3d Position => _planet.GetWorldSurfacePosition(Latitude, Longitude, Ground);

        /// <summary>Глыба на сцене с коллайдером, если аппарат рядом; null, если она не показана.</summary>
        public GameObject Body => _root;

        public bool Shown => _root != null;
        public bool Gone => _gone;

        private double Ground
        {
            get
            {
                if (_landed) return _ground;
                _landed = true;
                return _ground = _planet.TerrainAltitude(Latitude, Longitude, true);
            }
        }

        /// <summary>
        /// Ближайшая показанная глыба не дальше within метров и не холоднее freshness, или null. Показанные - все в
        /// километре от активного аппарата, если их не больше LavaBombs.MostShown.
        /// </summary>
        public static HotBoulder Nearest(Vector3d place, double within, double freshness)
        {
            HotBoulder best = null;
            foreach (HotBoulder boulder in Known)
            {
                if (!boulder.Shown || boulder.Freshness < freshness) continue;
                double gap = (boulder.Position - place).magnitude;
                if (gap > within) continue;
                within = gap;
                best = boulder;
            }
            return best;
        }

        /// <summary>
        /// Ставит глыбу на землю. False - её здесь нет: упала в лаву или место занято аппаратом. Глыбы за время ускорения или
        /// отлучки появляются разом, и одна из них могла бы возникнуть внутри стоящего корабля. Занято - только если детали
        /// задевают саму глыбу: у ровера, который остановился рядом с ней, она после загрузки должна остаться.
        /// </summary>
        public bool Show(SeasonSpan season, List<LavaBombs.Craft> crafts)
        {
            if (_gone || Shown) return Shown;
            double ground = Ground;
            Vector3d up = _planet.GetSurfaceNVector(Latitude, Longitude);
            _gone = InLava(_planet, Latitude, Longitude, ground, season.Strength(Fell));
            if (_gone) return false;
            Settle(up);
            _root = new GameObject(ScatterField.RockName) { layer = TerrainLayer };
            _root.transform.SetParent(_planet.bodyTransform, true);
            _root.transform.position = (Vector3)(Position - up * (Size * 0.1));
            if (VentRocks.Bomb(_root.transform, (Vector3)up, Size, _seed) == null)
            {
                Hide();
                _gone = true;
                return false;
            }
            if (Occupied(_root.transform.GetChild(0)))
            {
                Hide();
                _gone = true;
                return false;
            }
            Refresh(crafts);
            return true;
        }

        /// <summary>Лава ли в этой точке: море или озеро, каким оно было при силе сезона strength.</summary>
        public static bool InLava(CelestialBody planet, double lat, double lon, double ground, double strength)
        {
            if (ground < 0.5) return true;
            return ground < LavaLake.LevelAt(strength)
                && LavaLake.Above(planet, planet.position + planet.GetSurfaceNVector(lat, lon) * planet.Radius);
        }

        // Формула рельефа местами расходится с землёй на метры (DEVELOPMENT.md §7): рядом с аппаратом высоту даёт луч.
        private void Settle(Vector3d up)
        {
            Vector3d from = _planet.GetWorldSurfacePosition(Latitude, Longitude, Ground + RayUp);
            if (!Physics.Raycast((Vector3)from, (Vector3)(-up), out RaycastHit hit, (float)(2 * RayUp), 1 << TerrainLayer,
                    QueryTriggerInteraction.Ignore) || hit.collider.gameObject.name == ScatterField.RockName) return;
            double shift = RayUp - hit.distance;
            if (Math.Abs(shift) <= RayTrust) _ground += shift;
        }

        /// <summary>Остывание, дым и коллайдер: он нужен только рядом с аппаратом у земли.</summary>
        public void Refresh(List<LavaBombs.Craft> crafts)
        {
            if (_root == null) return;
            double fresh = Freshness;
            GameObject rock = _root.transform.GetChild(0).gameObject;
            VentRocks.Cool(rock, _seed, fresh);
            Smoke(fresh);

            float radius = VolcanoTuning.SolidRadius;
            double nearest = double.MaxValue;
            foreach (LavaBombs.Craft craft in crafts)
                nearest = Math.Min(nearest, (craft.Place - Position).magnitude - craft.Radius);
            MeshCollider solid = rock.GetComponent<MeshCollider>();
            if (solid != null)
            {
                if (radius < 1 || nearest > radius * 1.2 + 5) UnityEngine.Object.Destroy(solid);
                return;
            }
            if (radius < 1 || nearest > radius) return;
            // Внутри глыбы, пока она была проходимой, мог кто-то встать: твёрдой она станет, когда он выйдет.
            if (Occupied(rock.transform)) return;
            rock.name = ScatterField.RockName;
            rock.layer = TerrainLayer;
            rock.AddComponent<MeshCollider>().sharedMesh = VentRocks.BombMesh(_seed);
        }

        private bool Occupied(Transform rock)
        {
            Bounds bounds = VentRocks.BombMesh(_seed).bounds;
            return Physics.CheckBox(rock.position + rock.rotation * (bounds.center * Size), bounds.extents * Size * 0.9f, rock.rotation,
                VesselLayers, QueryTriggerInteraction.Ignore);
        }

        private void Smoke(double fresh)
        {
            if (fresh < SmokeFreshness)
            {
                if (_smoke == null) return;
                _smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                UnityEngine.Object.Destroy(_smoke.gameObject, 8);
                _smoke = null;
                return;
            }
            if (_smoke != null) return;
            Vector3 up = (Vector3)_planet.GetSurfaceNVector(Latitude, Longitude);
            _smoke = LavaFx.Emitter(_root.transform, _planet, up, false, new Color(0.2f, 0.17f, 0.14f, 0.35f), 3, 7, 0.8f, 2.2f,
                0.8f * Size, 1.8f * Size, 12, 0.3f * Size, 3, 0);
            if (_smoke == null) return;
            var emission = _smoke.emission;
            emission.rateOverTime = 3;
            _smoke.Play();
        }

        public void Hide()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
            _smoke = null;
        }
    }
}
