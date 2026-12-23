using System;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Своя модель детали звездолёта (этап 7): сетки строятся кодом (PartModel), без .mu и PartTools, как развалины.
    /// Сетки ставятся в префаб детали при загрузке игры, поэтому из них же получаются значок в списке деталей и все
    /// копии детали. Стоковый MODEL в part.cfg пустая модель Parts/stub.mu: без модели игра деталь не загрузит.
    /// В part.cfg модуль стоит первым: ModuleEngines должен найти уже наш thrustTransform.
    /// </summary>
    public class KerbIgniPartModel : PartModule
    {
        private const string HolderName = "kerbIgniModel";

        [KSPField]
        public string kind = "";

        private static Material[] _materials;

        public override void OnLoad(ConfigNode node)
        {
            // Только префаб: у копий детали сетки уже есть.
            if (HighLogic.LoadedScene != GameScenes.LOADING) return;
            try
            {
                Build();
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Модель детали " + kind + " не построена: " + e);
            }
        }

        private void Build()
        {
            Transform root = part.transform.Find("model");
            if (root == null || root.Find(HolderName) != null) return;
            PartModel model = kind == "Drive" ? PartModel.Drive() : kind == "Tank" ? PartModel.Tank()
                : kind == "Gravity" ? PartModel.Gravity() : kind == "Converter" ? PartModel.Converter() : kind == "HeliumTank" ? PartModel.HeliumTank()
                : kind == "Reactor" ? PartModel.Reactor() : null;
            if (model == null) throw new ArgumentException("неизвестный вид детали");
            // Материалы до удаления пустышки: если шейдера нет, в префабе ничего не меняется.
            Material[] materials = Materials();

            for (int i = root.childCount - 1; i >= 0; i--) DestroyImmediate(root.GetChild(i).gameObject);
            var holder = new GameObject(HolderName);
            holder.transform.SetParent(root, false);
            var bounds = new Bounds();
            bool first = true;
            for (int i = 0; i < PartModel.Materials; i++)
            {
                Mesh mesh = model.ToMesh(i);
                if (mesh == null) continue;
                if (first) bounds = mesh.bounds;
                else bounds.Encapsulate(mesh.bounds);
                first = false;
                var child = Child(holder.transform, "m" + i);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                child.AddComponent<MeshRenderer>().sharedMaterial = materials[i];
            }

            // Столкновения - выпуклый цилиндр по габариту: по самой модели с кольцами физика считала бы долго.
            // У двигателя книзу шире: кольца 4,6 м при стыке 2,5 м, цилиндр по ним упирался бы в соседей хранилища.
            var collider = Child(holder.transform, "collider").AddComponent<MeshCollider>();
            float top = Mathf.Min(bounds.extents.x, kind == "Reactor" ? 1.875f : 1.25f);
            collider.sharedMesh = Cylinder(kind == "Drive" ? PartModel.DriveRingR[2] : top, top, bounds.min.y, bounds.max.y);
            collider.convex = true;

            if (kind == "Drive")
            {
                var thrust = Child(holder.transform, "thrustTransform").transform;
                thrust.localPosition = new Vector3(0, -PartModel.DriveMouth, 0);
                // Ось z смотрит по струе, вниз.
                thrust.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            }
            Debug.Log("[KerbIgni] Модель детали построена: " + kind);
        }

        private static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            return go;
        }

        // Материалы общие у всех деталей. Шейдеры KSP: с ними работают подсветка детали и накал.
        private static Material[] Materials()
        {
            if (_materials != null) return _materials;
            var materials = new Material[PartModel.Materials];
            for (int i = 0; i < materials.Length; i++)
            {
                // Огоньки без света и теней: свойство накала у Emissive занял бы нагрев детали, и они бы гасли.
                Shader shader = Shader.Find(i == PartModel.Lamp ? "KSP/Unlit" : "KSP/Specular");
                if (shader == null) throw new InvalidOperationException("нет шейдера KSP");
                materials[i] = new Material(shader) { mainTexture = PartModel.Texture(i) };
                if (i == PartModel.Lamp) continue;
                float gloss = PartModel.Gloss[i];
                materials[i].SetColor("_SpecColor", new Color(gloss, gloss, gloss));
                materials[i].SetFloat("_Shininess", 0.4f);
            }
            return _materials = materials;
        }

        private static Mesh Cylinder(float radius, float topRadius, float bottom, float top)
        {
            const int sides = 16;
            var v = new Vector3[sides * 2 + 2];
            var t = new int[sides * 12];
            v[sides * 2] = new Vector3(0, bottom, 0);
            v[sides * 2 + 1] = new Vector3(0, top, 0);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                v[i] = new Vector3(Mathf.Cos(a) * radius, bottom, Mathf.Sin(a) * radius);
                v[sides + i] = new Vector3(Mathf.Cos(a) * topRadius, top, Mathf.Sin(a) * topRadius);
                int n = (i + 1) % sides;
                int[] faces = { i, sides + i, sides + n, i, sides + n, n, sides * 2, i, n, sides * 2 + 1, sides + n, sides + i };
                faces.CopyTo(t, i * 12);
            }
            var mesh = new Mesh { name = "kerbIgniPartCollider" };
            mesh.vertices = v;
            mesh.triangles = t;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
