using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>
    /// Langues à l'écran. La mienne part dès l'appui (aucune attente du réseau) ; toutes s'arrêtent là où le serveur l'a décidé.
    /// Aucune collision n'est calculée ici.
    /// </summary>
    public class ProjectileManager : MonoBehaviour
    {
        class Tongue
        {
            public int owner; public bool grab, back, seen; public Vector3 tip, dir; public float length, age;
            public LineRenderer line; public Transform ball; public GameObject root;
        }

        static readonly Color Pink = new Color(1f, 0.42f, 0.58f), Hot = new Color(1f, 0.26f, 0.36f);
        readonly Dictionary<int, Tongue> live = new Dictionary<int, Tongue>();           // une langue au plus par joueur
        readonly List<Tongue> all = new List<Tongue>();
        ARCombatManager combat;

        public void Build(ARCombatManager c) => combat = c;

        public Vector3 Origin(int owner)
        {
            if (owner == combat.MyId)
            {
                var cam = combat.Ar.Camera.transform;
                return cam.position + cam.forward * 0.12f - cam.up * 0.09f;                 // sort du bas de l'écran
            }
            var a = combat.Avatar(owner);
            return a ? a.Mouth : Vector3.zero;
        }

        public void Launch(int owner, bool grab, Vector3 worldDir)
        {
            if (live.TryGetValue(owner, out var old)) { if (owner == combat.MyId && old.age < 0.5f && !old.back) return; old.back = true; }
            if (owner != combat.MyId) { var a = combat.Avatar(owner); if (!a || !a.Visible) return; a.OneShot("Tongue", 0.5f); }
            var root = new GameObject("Langue");
            root.transform.SetParent(transform, false);
            var line = root.AddComponent<LineRenderer>();
            var mat = ArFx.Glow(Color.white);
            line.sharedMaterial = mat;
            line.numCapVertices = 6;
            line.positionCount = 8;
            line.startWidth = grab ? 0.05f : 0.035f;
            line.endWidth = grab ? 0.075f : 0.05f;
            line.startColor = grab ? Hot : Pink;
            line.endColor = Color.Lerp(grab ? Hot : Pink, Color.white, 0.15f);
            var ball = ArFx.Shape("Bout", ArFx.Sphere, ArFx.Glow(line.endColor), root.transform).transform;
            ball.localScale = Vector3.one * (grab ? 0.17f : 0.11f);
            var t = new Tongue { owner = owner, grab = grab, dir = worldDir.normalized, tip = Origin(owner), line = line, ball = ball, root = root };
            live[owner] = t;
            all.Add(t);
            AudioManager.Play(Sfx.TongueOut, t.tip, owner == combat.MyId ? 0.9f : 0.6f);
        }

        /// <summary>Le serveur corrige la pointe d'une langue adverse.</summary>
        public void Sync(TongueState s)
        {
            Vector3 dir = combat.Shared.TransformDirection(s.p - s.a);
            if (!live.TryGetValue(s.owner, out var t)) { if (dir.sqrMagnitude < 1e-4f) return; Launch(s.owner, s.grab, dir); if (!live.TryGetValue(s.owner, out t)) return; }
            if (dir.sqrMagnitude > 1e-4f) t.dir = dir.normalized;
            t.seen = true;
            if (s.owner != combat.MyId) t.tip = Vector3.Lerp(t.tip, combat.Shared.TransformPoint(s.p), 0.5f);
        }

        public void Stop(int owner, Vector3 worldPoint, bool contact)
        {
            if (!live.TryGetValue(owner, out var t)) return;
            if (contact) t.tip = worldPoint;
            t.back = true;
            live.Remove(owner);
        }

        void LateUpdate()
        {
            var r = combat.Rules;
            if (r == null) return;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var t = all[i];
                t.age += Time.deltaTime;
                Vector3 from = Origin(t.owner);
                float speed = t.grab ? r.tongue.grabSpeed : r.tongue.speed;
                if (!t.back)
                {
                    t.tip += t.dir * (speed * Time.deltaTime);
                    t.length += speed * Time.deltaTime;
                    if (t.length > r.tongue.range * 1.25f) { t.back = true; live.Remove(t.owner); }
                }
                else t.tip = Vector3.MoveTowards(t.tip, from, 26f * Time.deltaTime);
                if (t.back && (t.tip - from).sqrMagnitude < 0.02f || t.age > 3f)
                {
                    if (live.TryGetValue(t.owner, out var cur) && cur == t) live.Remove(t.owner);
                    Destroy(t.line.sharedMaterial);
                    Destroy(t.ball.GetComponent<Renderer>().sharedMaterial);
                    Destroy(t.root);
                    all.RemoveAt(i);
                    continue;
                }
                Vector3 side = Vector3.Cross(t.tip - from, Vector3.up).normalized;
                for (int k = 0; k < 8; k++)
                {
                    float u = k / 7f;
                    float wave = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(u * 9f - Time.time * 30f) * (t.back ? 0.05f : 0.02f);
                    t.line.SetPosition(k, Vector3.Lerp(from, t.tip, u) + side * wave);
                }
                t.ball.position = t.tip;
            }
        }

        public void Clear() { foreach (var t in all) Destroy(t.root); all.Clear(); live.Clear(); }
    }
}
