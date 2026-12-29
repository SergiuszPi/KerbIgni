using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Крупные камни (валуны и плиты радиусом от MinSolid) и крупные кристаллы (кусты и шпили от MinCrystal в высоту) твёрдые рядом с аппаратами у земли и с развалинами
    /// (просьба автора 2026-12-22: сквозь них проходили и кербонавт, и аппарат). Картинку по-прежнему рисует видеокарта,
    /// а здесь только невидимые статичные MeshCollider на тех же местах. Мелочь проходима. Кристаллы твёрдые с
    /// 2026-12-22: автор проходил сквозь них.
    /// Коллайдеры появляются и у аппарата, который ещё летит ниже радиуса: если ждать посадки, камень возник бы внутри
    /// севшего аппарата. Камень, в который уже что-то вошло, не создаётся по той же причине.
    /// Их список не связан с участками россыпи: участки при прыжке камеры и пересборке пустеют, и камень под стоящим
    /// ровером пропадал бы.
    /// </summary>
    public partial class ScatterField
    {
        // Парное с RuinsShip.RockName в KerbRelic: по имени он не ставит мелочь звездолёта на эти камни.
        internal const string RockName = "KerbIgniRock";
        // Кристаллы до 2026-12-28 были твёрдыми с 1,5 м: на серных пятнах это 70 препятствий из 100. Тонкие и хрупкие, низкие
        // ровер теперь подминает; камни остались с 1,2 м, сквозь валун проезжать заметно (решено автором).
        private const float MinSolid = 1.2f, MinCrystal = 2.5f;
        // Сначала ближайшее: кристаллов много, и без этого кербонавт успевал бы войти в куст до его коллайдера.
        private const float FirstReach = 30;
        // Новых коллайдеров за один проход: PhysX готовит каждый при создании.
        private const int SolidPerPass = 60;
        // Слои деталей и кербонавта.
        private const int VesselLayers = (1 << 0) | (1 << 17);

        private static readonly RaycastHit[] Under = new RaycastHit[32];

        // Первое под лучом, не считая наших камней. 2026-12-29: луч, попавший в собственный твёрдый камень, бросался, и
        // предмет ставился по формуле рельефа. Через 8 секунд после прыжка россыпь строится заново, когда коллайдеры уже
        // есть, и на гребне кратера, где формула выше земли до 4 м, все крупные камни повисали (снимок автора).
        internal static bool GroundRay(Vector3 from, Vector3 down, float reach, out RaycastHit hit)
        {
            const int mask = 1 << TerrainLayer;
            if (!Physics.Raycast(from, down, out hit, reach, mask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.collider.gameObject.name != RockName) return true;
            int count = Physics.RaycastNonAlloc(from, down, Under, reach, mask, QueryTriggerInteraction.Ignore);
            var found = false;
            for (int i = 0; i < count; i++)
                if (Under[i].collider.gameObject.name != RockName && (!found || Under[i].distance < hit.distance))
                {
                    hit = Under[i];
                    found = true;
                }
            return found;
        }

        private readonly Dictionary<Vector3Int, GameObject> _solid = new Dictionary<Vector3Int, GameObject>();
        private readonly List<Vector3d> _centers = new List<Vector3d>();
        private readonly List<Vector3Int> _gone = new List<Vector3Int>();
        private float _nextSolid;

        // Где аппарат уже стоял, когда появился в сцене (просьба автора 2026-12-22): он мог сесть туда, пока камни были
        // проходимыми, и твёрдый камень под ним подбросил бы или разбил его. Пока он не отъехал, камни там не создаются.
        private struct Parked
        {
            public Vector3d Place;      // в осях тела, м
            public double Radius;
        }

        private readonly Dictionary<Guid, Parked> _parked = new Dictionary<Guid, Parked>();
        private readonly HashSet<Guid> _known = new HashSet<Guid>();
        // Отъехал дальше этого от места стоянки, м, - защита снимается.
        private const double LeftDistance = 5;

        private void TrackParked(Quaternion inverse)
        {
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == null || v.mainBody != _body) continue;
                Vector3d place = Rotate(inverse, v.CoMD - _body.position);
                if (_known.Add(v.id))
                {
                    if (!v.Landed && !v.Splashed) continue;
                    double radius = 0;
                    foreach (Part part in v.parts)
                        radius = Math.Max(radius, ((Vector3d)part.transform.position - v.CoMD).magnitude);
                    _parked[v.id] = new Parked { Place = place, Radius = radius + 2 };
                }
                else if (_parked.TryGetValue(v.id, out Parked parked) && Flat(place, parked.Place) > LeftDistance)
                    _parked.Remove(v.id);
            }
        }

        // Расстояние по земле: высоту аппарата игра при распаковке поправляет.
        private static double Flat(Vector3d a, Vector3d b)
        {
            Vector3d up = b.normalized, gap = a - b;
            return (gap - up * Vector3d.Dot(gap, up)).magnitude;
        }

        private bool UnderParked(Vector3d place, double size)
        {
            foreach (Parked parked in _parked.Values)
                if (Flat(place, parked.Place) < parked.Radius + size) return true;
            return false;
        }

        private void UpdateSolid()
        {
            if (Time.time < _nextSolid) return;
            _nextSolid = Time.time + 0.25f;
            float radius = VolcanoTuning.SolidRadius;
            Quaternion inverse = Quaternion.Inverse(_body.bodyTransform.rotation);
            TrackParked(inverse);

            // Центры - в осях тела.
            _centers.Clear();
            if (radius >= 1)
            {
                foreach (Vessel v in FlightGlobals.VesselsLoaded)
                    if (v != null && v.mainBody == _body && (v.Landed || v.Splashed || v.radarAltitude < radius))
                        _centers.Add(Rotate(inverse, v.CoMD - _body.position));
                if (_centers.Count > 0 && RelicSite.TryGet(out double shipLat, out double shipLon))
                    _centers.Add(Rotate(inverse, _body.GetWorldSurfacePosition(shipLat, shipLon,
                        _body.TerrainAltitude(shipLat, shipLon, true)) - _body.position));
            }

            _gone.Clear();
            foreach (KeyValuePair<Vector3Int, GameObject> pair in _solid)
                if (!Near((Vector3d)pair.Value.transform.localPosition, radius * 1.2 + 5 + pair.Value.transform.localScale.x))
                    _gone.Add(pair.Key);
            foreach (Vector3Int key in _gone)
            {
                Destroy(_solid[key]);
                _solid.Remove(key);
            }
            UpdateVents(radius);
            UpdateLava();
            if (_centers.Count == 0) return;

            int made = 0;
            foreach (float reach in new[] { Math.Min(FirstReach, radius), radius })
            foreach (Dictionary<Vector3Int, Chunk> tier in _chunks)
            foreach (Chunk chunk in tier.Values)
            {
                // Участки в стороне не перебираются: предметов в них десятки тысяч.
                if (!NearChunk(chunk, reach)) continue;
                foreach (Group group in new[] { Group.Boulder, Group.Slab, Group.Cluster, Group.Spire })
                for (int v = 0; v < 2; v++)
                {
                    int slot = (int)group * 2 + v;
                    List<Matrix4x4> list = chunk.Placed[slot];
                    if (list == null) continue;
                    bool crystal = group == Group.Cluster || group == Group.Spire;
                    float top = _meshes[slot].bounds.max.y;
                    foreach (Matrix4x4 m in list)
                    {
                        var scale = new Vector3(((Vector3)m.GetColumn(0)).magnitude, ((Vector3)m.GetColumn(1)).magnitude,
                            ((Vector3)m.GetColumn(2)).magnitude);
                        // Камень отбирается по радиусу, кристалл - по высоте: он узкий и высокий.
                        if (crystal ? scale.y * top < MinCrystal : scale.x < MinSolid) continue;
                        Vector3d place = chunk.AnchorLocal + (Vector3d)(Vector3)m.GetColumn(3);
                        var key = new Vector3Int((int)Math.Round(place.x * 2), (int)Math.Round(place.y * 2),
                            (int)Math.Round(place.z * 2));
                        if (_solid.ContainsKey(key) || !Near(place, reach + scale.x) || UnderParked(place, scale.x)) continue;
                        Quaternion turn = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                        if (!AddSolid(key, _meshes[slot], place, turn, scale, ScanType(group))) continue;
                        if (++made >= SolidPerPass) return;
                    }
                }
            }
        }

        // Участок задевает радиус хоть у одного центра. Середина участка лежит на уровне моря, поэтому расстояние по земле.
        private bool NearChunk(Chunk chunk, double reach)
        {
            foreach (Vector3d center in _centers)
                if (Flat(center, chunk.Center) <= reach + chunk.Tier.Cell * 1.5) return true;
            return false;
        }

        private bool Near(Vector3d place, double distance)
        {
            foreach (Vector3d center in _centers)
                if ((place - center).sqrMagnitude <= distance * distance) return true;
            return false;
        }

        private static string ScanType(Group group)
        {
            if (group == Group.Boulder) return ScanTarget.Boulder;
            if (group == Group.Slab) return ScanTarget.Slab;
            return group == Group.Cluster ? ScanTarget.Crystals : ScanTarget.Spire;
        }

        private bool AddSolid(Vector3Int key, Mesh mesh, Vector3d place, Quaternion turn, Vector3 scale, string scan)
        {
            Quaternion rotation = _body.bodyTransform.rotation;
            var position = (Vector3)(_body.position + Rotate(rotation, place));
            Quaternion world = rotation * turn;
            // Внутренние 70 % камня: стоящий на нём сверху сюда не достаёт, а вошедший в него - достаёт.
            Bounds bounds = mesh.bounds;
            if (Physics.CheckBox(position + world * Vector3.Scale(bounds.center, scale),
                Vector3.Scale(bounds.extents, scale) * 0.7f, world, VesselLayers, QueryTriggerInteraction.Ignore)) return false;

            GameObject rock = Solid(mesh, position, world, scale);
            ScanTarget.Mark(rock, scan, "model", ScanTarget.Points(bounds));
            _solid[key] = rock;
            return true;
        }

        private void ClearSolid()
        {
            ClearScan();
            foreach (GameObject rock in _solid.Values) Destroy(rock);
            _solid.Clear();
        }
    }
}
