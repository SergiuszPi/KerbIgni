using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Твёрдые фумаролы и место для пробы лавы (решено автором 2026-12-22). Было: конус и глыбы фумаролы - только
    /// картинка, и руке не за что было бы навестись. Правила те же, что у камней (ScatterSolid): только рядом с
    /// аппаратами, и не там, где аппарат уже стоит. Пар остаётся проходимым.
    /// </summary>
    public partial class ScatterField
    {
        private readonly Dictionary<GameObject, GameObject> _vents = new Dictionary<GameObject, GameObject>();
        private readonly List<GameObject> _ventsGone = new List<GameObject>();
        // Глыбы фумарол стоят не дальше этого от жерла, в радиусах конуса.
        private const float VentReach = 2;

        private void UpdateVents(float radius)
        {
            _ventsGone.Clear();
            foreach (KeyValuePair<GameObject, GameObject> pair in _vents)
                if (pair.Key == null || !Near((Vector3d)pair.Value.transform.localPosition,
                        radius * 1.2 + 5 + pair.Value.transform.localScale.x * VentReach))
                    _ventsGone.Add(pair.Key);
            // Ключ уничтоженного объекта остаётся тем же управляемым объектом, поэтому по нему он и удаляется.
            foreach (GameObject key in _ventsGone)
            {
                Destroy(_vents[key]);
                _vents.Remove(key);
            }

            VentRocks.Live.RemoveAll(root => root == null);
            if (_centers.Count == 0) return;
            Quaternion inverse = Quaternion.Inverse(_body.bodyTransform.rotation);
            foreach (GameObject root in VentRocks.Live)
            {
                if (_vents.ContainsKey(root)) continue;
                Vector3d place = Rotate(inverse, (Vector3d)root.transform.position - _body.position);
                float size = root.transform.lossyScale.x;
                if (!Near(place, radius + size * VentReach) || UnderParked(place, size * VentReach)) continue;

                Mesh mesh = root.transform.Find(VentRocks.RockPart).GetComponent<MeshFilter>().sharedMesh;
                Bounds bounds = mesh.bounds;
                Vector3 scale = root.transform.lossyScale;
                if (Physics.CheckBox(root.transform.position + root.transform.rotation * Vector3.Scale(bounds.center, scale),
                        Vector3.Scale(bounds.extents, scale) * 0.9f, root.transform.rotation, VesselLayers,
                        QueryTriggerInteraction.Ignore)) continue;

                GameObject solid = Solid(mesh, root.transform.position, root.transform.rotation, scale);
                // Точки на склоне конуса: середина кратера пуста (конус радиусом 1, высота кромки меньше).
                VentShape shape = root.GetComponent<VentShape>();
                Vector3 OnSlope(float x, float z) => new Vector3(x, 0.1f + shape.Rise(x, z), z);
                ScanTarget.Mark(solid, ScanTarget.Fumarole, "model", new List<Vector3>
                {
                    OnSlope(0.6f, 0), OnSlope(-0.6f, 0), OnSlope(0, 0.6f), OnSlope(0, -0.6f)
                });
                _vents[root] = solid;
            }
        }

        private GameObject Solid(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var rock = new GameObject(RockName) { layer = TerrainLayer };
            MeshCollider collider = rock.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            Transform t = rock.transform;
            t.position = position;
            t.rotation = rotation;
            t.localScale = scale;
            t.SetParent(_body.bodyTransform, true);
            return rock;
        }

        // Проба лавы: невидимая площадка на поверхности лавы у берега рядом с активным аппаратом.
        private GameObject _lava;
        private Vector3d _lavaFrom;
        private const double ShoreReach = 15, ShoreStep = 1, Moved = 3;

        private void UpdateLava()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null || vessel.mainBody != _body || !vessel.Landed || vessel.isEVA)
            {
                ClearLava();
                return;
            }
            Vector3d here = Rotate(Quaternion.Inverse(_body.bodyTransform.rotation), vessel.CoMD - _body.position);
            // Пока аппарат стоит, площадка на месте: иначе рука потеряла бы цель во время работы.
            // На ходу берег не ищется: сотни запросов высоты, а рука работает только на стоянке.
            if (vessel.srfSpeed > 0.5 || Flat(here, _lavaFrom) < Moved) return;
            _lavaFrom = here;
            if (_lava != null) Destroy(_lava);
            _lava = null;

            double lat = _body.GetLatitude(vessel.CoMD), lon = _body.GetLongitude(vessel.CoMD);
            double degree = 180 / Math.PI / _body.Radius;
            double east = degree / Math.Max(0.1, Math.Cos(lat * Math.PI / 180));
            // Кругами от аппарата: первым находится ближайший берег.
            for (double away = 2; away <= ShoreReach; away += ShoreStep)
            for (int i = 0; i < 24; i++)
            {
                double angle = i * Math.PI / 12;
                double pointLat = lat + (away + 0.5) * Math.Sin(angle) * degree;
                double pointLon = lon + (away + 0.5) * Math.Cos(angle) * east;
                double ground = _body.TerrainAltitude(pointLat, pointLon, true);
                Vector3d up = _body.GetSurfaceNVector(pointLat, pointLon);
                bool lake = ground < LavaLake.Level - 0.1 && LavaLake.Above(_body, _body.position + up * _body.Radius);
                if (!lake && ground > -0.1) continue;

                _lava = new GameObject(RockName) { layer = TerrainLayer };
                BoxCollider box = _lava.AddComponent<BoxCollider>();
                box.center = new Vector3(0, -0.15f, 0);
                box.size = new Vector3(1.5f, 0.3f, 1.5f);
                Transform t = _lava.transform;
                t.position = (Vector3)(_body.position + up * (_body.Radius + (lake ? LavaLake.Level : 0)));
                t.rotation = Quaternion.FromToRotation(Vector3.up, (Vector3)up);
                t.SetParent(_body.bodyTransform, true);
                ScanTarget.Mark(_lava, ScanTarget.Lava, "model", new List<Vector3> { new Vector3(0, -0.1f, 0) });
                Debug.Log("[KerbIgni] Проба лавы: берег в " + away.ToString("0") + " м");
                return;
            }
        }

        private void ClearLava()
        {
            if (_lava != null) Destroy(_lava);
            _lava = null;
            _lavaFrom = Vector3d.zero;
        }

        private void ClearScan()
        {
            foreach (GameObject solid in _vents.Values) Destroy(solid);
            _vents.Clear();
            ClearLava();
        }
    }
}
