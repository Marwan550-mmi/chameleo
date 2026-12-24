using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.AR
{
    public enum Slot { Tongue, Shield, Scan, Camo, Power }

    /// <summary>
    /// Mes actions (demande au serveur, recharge affichée sans attendre) et les pouvoirs posés dans l'arène : dômes, ondes, murs végétaux.
    /// La décision finale vient toujours du serveur : un refus annule l'affichage anticipé.
    /// </summary>
    public class AbilityManager : MonoBehaviour
    {
        class Area { public GameObject go; public Material mat; public AreaState s; public float born; public bool alive; public List<(Transform t, Vector3 size)> leaves; public List<Color> greens; }
        static readonly Color Thorn = new Color(0.35f, 0.5f, 1f);            // ronces : le mur prend la couleur de l'onde de Caléa

        readonly Dictionary<int, Area> areas = new Dictionary<int, Area>();
        readonly float[] left = new float[5], max = { 1f, 1f, 1f, 1f, 1f };
        readonly float[] pendingUntil = new float[5];
        ARCombatManager combat;

        public float Left(Slot s) => left[(int)s];
        public float Ratio(Slot s) => max[(int)s] > 0f ? Mathf.Clamp01(left[(int)s] / max[(int)s]) : 0f;

        public void Build(ARCombatManager c) => combat = c;

        /// <summary>Demande une action. grab : langue-grappin (appui prolongé). Faux si elle est déjà impossible ici.</summary>
        public bool Use(Slot slot, bool grab = false)
        {
            var s = combat.Last;
            if (s == null || s.phase != "live" || s.paused || !s.alive || !string.IsNullOrEmpty(s.warn)) return false;
            int i = (int)slot;
            if (left[i] > 0.05f || Time.time < pendingUntil[i]) return false;
            if (s.held > 0.05f && slot != Slot.Tongue) { combat.Notice("Entravé !"); return false; }
            if (combat.Lobby.State.off != null && System.Array.IndexOf(combat.Lobby.State.off, grab ? "grab" : Name(slot)) >= 0) { combat.Notice("Désactivé dans cette partie"); return false; }
            combat.Player.SendPose();                                       // la visée exacte de l'appui part juste avant l'action
            combat.Net.Send(new ActOut { a = grab ? "grab" : Name(slot) });
            pendingUntil[i] = Time.time + 0.35f;
            if (slot == Slot.Tongue) combat.Projectiles.Launch(combat.MyId, grab, combat.Ar.Camera.transform.forward);
            return true;
        }

        static string Name(Slot s) => s == Slot.Tongue ? "tongue" : s == Slot.Shield ? "shield" : s == Slot.Scan ? "scan" : s == Slot.Camo ? "camo" : "power";

        public void Refused(string action)
        {
            int i = action == "grab" || action == "tongue" ? 0 : action == "shield" ? 1 : action == "scan" ? 2 : action == "camo" ? 3 : 4;
            pendingUntil[i] = 0f;
            if (i == 0) combat.Projectiles.Stop(combat.MyId, Vector3.zero, false);
        }

        public void Apply(Snapshot s)
        {
            for (int i = 0; i < 5 && i < s.cd.Length; i++) { left[i] = s.cd[i].left; max[i] = s.cd[i].max; }
            foreach (var a in areas.Values) a.alive = false;
            foreach (var st in s.areas)
            {
                if (!areas.TryGetValue(st.id, out var a)) areas[st.id] = a = Create(st);
                a.s = st;
                a.alive = true;
            }
            var gone = new List<int>();
            foreach (var kv in areas) if (!kv.Value.alive) gone.Add(kv.Key);
            foreach (int id in gone) Remove(id);
        }

        void Remove(int id)
        {
            var a = areas[id];
            var c = Cast.Colors[a.s.k == "dome" ? 0 : a.s.k == "slow" ? 1 : 2];
            ArFx.Burst(a.go.transform.position + Vector3.up * (a.s.h * 0.4f), c, 22, 1.6f);
            if (a.mat) Destroy(a.mat);
            Destroy(a.go);
            areas.Remove(id);
        }

        public void Clear() { foreach (int id in new List<int>(areas.Keys)) Remove(id); }

        Area Create(AreaState s)
        {
            var a = new Area { s = s, born = Time.time };
            a.go = new GameObject(s.k);
            a.go.transform.SetParent(combat.Shared, false);
            switch (s.k)
            {
                case "dome":
                    a.mat = ArFx.Glow(Color.white, 1f);
                    ArFx.Shape("Dôme", ArFx.Sphere, a.mat, a.go.transform).transform.localScale = Vector3.one * 2f;
                    ArFx.Shape("Bord", ArFx.Ring(0.95f), a.mat, a.go.transform).transform.localPosition = Vector3.up * 0.01f;
                    AudioManager.Play(Sfx.ShieldUp, a.go.transform.position);
                    break;
                case "slow":
                    a.mat = ArFx.Glow(Color.white);
                    ArFx.Shape("Zone", ArFx.Ring(0f), a.mat, a.go.transform).transform.localPosition = Vector3.up * 0.02f;
                    for (int i = 1; i <= 3; i++) ArFx.Shape("Vague", ArFx.Ring(0.93f), a.mat, a.go.transform);
                    AudioManager.Play(Sfx.Anticipate, a.go.transform.position);
                    break;
                default:
                    a.leaves = BuildPlant(a.go.transform, s);
                    a.greens = a.leaves.ConvertAll(l => l.t.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor"));
                    AudioManager.Play(Sfx.Rumble, a.go.transform.position, 0.7f);
                    break;
            }
            return a;
        }

        /// <summary>Mur végétal : grandes feuilles qui poussent du sol réel, sur la largeur exacte bloquée par le serveur.</summary>
        static List<(Transform t, Vector3 size)> BuildPlant(Transform root, AreaState s)
        {
            var list = new List<(Transform t, Vector3 size)>();
            var leaf = Leaf();
            var rnd = new System.Random(s.id * 7919);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            for (int i = 0; i < 26; i++)
            {
                var m = new Material(ARAssets.Get.lit);
                m.SetColor("_BaseColor", Color.HSVToRGB(R(0.27f, 0.38f), R(0.6f, 0.8f), R(0.45f, 0.85f)));
                var g = ArFx.Shape("Feuille", leaf, m, root, true);
                g.GetComponent<Renderer>().receiveShadows = true;
                g.transform.localPosition = new Vector3(Mathf.Lerp(-s.r, s.r, (i % 13 + 0.5f) / 13f), 0f, R(-0.1f, 0.1f));
                g.transform.localRotation = Quaternion.Euler(R(-14f, 14f), R(-35f, 35f), R(-13f, 13f));
                g.transform.localScale = new Vector3(R(0.8f, 1.25f), s.h * R(i < 13 ? 0.8f : 0.5f, i < 13 ? 1.05f : 0.8f), 1f);
                list.Add((g.transform, g.transform.localScale));
            }
            return list;
        }

        static Mesh leafMesh;
        static Mesh Leaf()
        {
            if (leafMesh) return leafMesh;
            const int n = 9;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int side = 0; side < 2; side++)
                for (int i = 0; i <= n; i++)
                {
                    float u = i / (float)n, w = 0.11f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.75f))), 0.8f) + 0.012f * (1f - u), z = 0.16f * u * u;
                    v.Add(new Vector3(-w, u, z)); v.Add(new Vector3(0f, u, z - 0.035f)); v.Add(new Vector3(w, u, z));
                }
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < n; i++)
                    for (int c = 0; c < 2; c++)
                    {
                        int a = side * (n + 1) * 3 + i * 3 + c, b = a + 1, d = a + 3, e = a + 4;
                        t.AddRange(side == 0 ? new[] { a, d, b, b, d, e } : new[] { a, b, d, b, e, d });
                    }
            leafMesh = new Mesh { name = "Feuille" };
            leafMesh.SetVertices(v);
            leafMesh.SetTriangles(t, 0);
            leafMesh.RecalculateNormals();
            return leafMesh;
        }

        void Update()
        {
            for (int i = 0; i < 5; i++) left[i] = Mathf.Max(0f, left[i] - Time.deltaTime * (combat.Last?.slow ?? 1f));
            foreach (var a in areas.Values)
            {
                var s = a.s;
                float age = Time.time - a.born, grow = Mathf.Clamp01(age / 0.35f), end = Mathf.Clamp01(s.left / 0.6f);
                bool mine = s.team == combat.MyTeam;
                a.go.transform.localPosition = Vector3.Lerp(a.go.transform.localPosition, s.p, age < 0.05f ? 1f : 0.3f);
                a.go.transform.localRotation = Quaternion.Euler(0f, s.y * Mathf.Rad2Deg, 0f);
                if (s.k == "plant")
                {
                    for (int i = 0; i < a.leaves.Count; i++)
                    {
                        float g = Mathf.Clamp01(age * 2.6f - i % 13 * 0.05f), over = 1f + 0.18f * Mathf.Sin(g * Mathf.PI);
                        var (leaf, size) = a.leaves[i];
                        leaf.gameObject.SetActive(i % 3 < s.hits && g > 0f);              // le mur s'éclaircit à chaque coup encaissé
                        if (i % 13 % 3 == 0) leaf.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", s.thorns ? Thorn : a.greens[i]);
                        leaf.localScale = new Vector3(size.x, Mathf.Max(0.01f, size.y * g * over * end), size.z);
                    }
                    continue;
                }
                Color c = Color.Lerp(Cast.Colors[s.k == "dome" ? 0 : 1], mine ? Color.white : Cast.Enemy, mine ? 0.12f : 0.3f);
                a.go.transform.localScale = Vector3.one * (s.r * (1f - Mathf.Pow(1f - grow, 3f)));
                if (s.k == "dome") { c.a = end * (0.35f + 0.13f * s.hits); }
                else
                {
                    c.a = 0.42f * end;
                    for (int i = 1; i <= 3; i++) { float u = Mathf.Repeat(Time.time * 0.45f + i / 3f, 1f); var w = a.go.transform.GetChild(i); w.localScale = Vector3.one * Mathf.Max(0.02f, 1f - u); w.localPosition = Vector3.up * (0.03f + 0.18f * u); }
                }
                a.mat.SetColor("_BaseColor", c);
            }
        }
    }
}
