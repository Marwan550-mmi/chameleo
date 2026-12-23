using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chameleo.Level02;
using Chameleo.Level03;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Pièces de décor partagées par les constructeurs de maps (cristaux, lueurs, lumières, accroches de langue). L'ancienne map 3
    /// (Niveau03_GrottesCristal), que cette classe construisait, a été retirée le 22/12/2026 à la demande de l'utilisateur ;
    /// la map 3 du jeu est Niveau03_GrottesLumiere (<see cref="Niveau03LumiereBuilder"/>).
    /// </summary>
    public static class Niveau03Builder
    {
        internal static Mesh crystalMesh, coneMesh, ringMesh;

        internal static Light PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
        {
            var l = Empty(name, parent, pos).AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        internal static Material Glow(string name, Color c, float emission, float alpha = 1f)
        {
            var m = ChameleoSetup.SaveMaterial(name, new Color(c.r, c.g, c.b, alpha), 0.9f, alpha < 1f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Pose un maillage centré sur <paramref name="center"/> et mis à la taille <paramref name="size"/>.</summary>
        internal static GameObject MeshAt(string name, Transform parent, Mesh mesh, Material mat, Vector3 center, Vector3 size, Quaternion? rot = null, int layer = 0)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.layer = layer;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var b = mesh.bounds;
            var scale = new Vector3(size.x / Mathf.Max(0.01f, b.size.x), size.y / Mathf.Max(0.01f, b.size.y), size.z / Mathf.Max(0.01f, b.size.z));
            go.transform.localScale = scale;
            go.transform.rotation = rot ?? Quaternion.identity;
            go.transform.position = center - go.transform.rotation * Vector3.Scale(b.center, scale);
            return go;
        }

        /// <summary>Amas de cristaux (un grand et deux petits penchés), posé au sol en <paramref name="foot"/>.</summary>
        internal static Renderer Crystal(string name, Transform parent, Vector3 foot, Material mat, float height)
        {
            var root = Empty(name, parent, foot).transform;
            var main = MeshAt("Cristal", root, crystalMesh, mat, foot + Vector3.up * height * 0.5f, new Vector3(height * 0.34f, height, height * 0.34f));
            MeshAt("Eclat_A", root, crystalMesh, mat, foot + new Vector3(0.22f, height * 0.25f, 0.1f) * 1f, new Vector3(height * 0.18f, height * 0.5f, height * 0.18f), Quaternion.Euler(0f, 0f, -28f));
            MeshAt("Eclat_B", root, crystalMesh, mat, foot + new Vector3(-0.2f, height * 0.2f, -0.12f), new Vector3(height * 0.15f, height * 0.4f, height * 0.15f), Quaternion.Euler(18f, 0f, 24f));
            return main.GetComponent<Renderer>();
        }

        /// <summary>Accroche de langue suspendue à une stalactite.</summary>
        internal static TongueAnchor Anchor(string name, Transform parent, Vector3 pos, TongueTargetKind kind, Vector3 swingDir, Transform landing = null, float hang = 6f)
        {
            var a = Empty(name, parent, pos);
            var ring = new GameObject("Anneau", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(a.transform, false);
            ring.GetComponent<MeshFilter>().sharedMesh = ringMesh;
            var gold = Glow("M3_Anneau_Cristal", new Color(0.55f, 0.95f, 1f), 1.2f);
            ring.GetComponent<MeshRenderer>().sharedMaterial = gold;
            ring.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(swingDir, Vector3.up));
            MeshAt("Stalactite", a.transform, coneMesh, Mat("M_Rock_S2", new Color(0.35f, 0.35f, 0.42f)), pos + Vector3.up * (0.45f + hang * 0.5f), new Vector3(1.1f, hang, 1.1f));
            MeshAt("Cristal_Pointe", a.transform, crystalMesh, Glow("M3_Cristal_Cyan", new Color(0.45f, 0.95f, 1f), 1.6f), pos + Vector3.up * 0.75f, new Vector3(0.28f, 0.7f, 0.28f), Quaternion.Euler(180f, 0f, 0f));
            var anchor = a.AddComponent<TongueAnchor>();
            anchor.kind = kind;
            anchor.swingDirection = swingDir;
            anchor.landingPoint = landing;
            anchor.highlight = ring.GetComponent<MeshRenderer>();
            return anchor;
        }

        /// <summary>Prisme hexagonal à pointe (cristal), facettes nettes.</summary>
        internal static Mesh CrystalMesh()
        {
            const int sides = 6;
            const float r = 0.5f, body = 1.4f, tip = 0.6f;
            var v = new List<Vector3>();
            var t = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            Vector3 Ring(int i, float y) { float a = i * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            var top = new Vector3(0f, body + tip, 0f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a0 = Ring(i, 0f), a1 = Ring(i + 1, 0f), b0 = Ring(i, body), b1 = Ring(i + 1, body);
                Tri(a0, b0, b1); Tri(a0, b1, a1);
                Tri(b0, top, b1);
                Tri(a1, Vector3.zero, a0);
            }
            var m = new Mesh { name = "Cristal" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Cône pointant vers le bas (stalactite), base en haut.</summary>
        internal static Mesh ConeMesh(float radius, float height, int sides)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            var tip = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * radius, height, Mathf.Sin(a0) * radius);
                var p1 = new Vector3(Mathf.Cos(a1) * radius, height, Mathf.Sin(a1) * radius);
                int k = v.Count;
                v.Add(tip); v.Add(p1); v.Add(p0);
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
            }
            var m = new Mesh { name = "Stalactite" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
