using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>
    /// Luciole de l'arène : l'objectif commun que l'on attrape avec la langue. Position, durée et prise viennent du serveur ; ici, seulement
    /// la lumière, les ailes et le son. Les obstacles réels la cachent comme ils cachent un adversaire.
    /// </summary>
    public class FireflyView : MonoBehaviour
    {
        const float Body = 0.13f, Halo = 0.42f, Wing = 0.16f, Follow = 12f;
        ARCombatManager combat;
        GameObject go;
        Transform halo, left, right;
        Material core, glow, wings;
        FlyState state;
        float born;

        public bool Shown => go && state != null && state.id != 0;
        public Vector3 Position => go ? go.transform.position : Vector3.zero;

        /// <summary>Au centre du viseur et à portée de langue.</summary>
        public bool Aimed
        {
            get
            {
                if (!Shown) return false;
                var cam = combat.Ar.Camera.transform;
                Vector3 d = Position - cam.position;
                float along = Vector3.Dot(d, cam.forward);
                return along > 0.2f && along < combat.Rules.tongue.range && (d - cam.forward * along).magnitude < combat.Rules.firefly.radius;
            }
        }

        public void Build(ARCombatManager c) => combat = c;

        public void Apply(Snapshot s)
        {
            if (s.fly == null || s.fly.id == 0) { Clear(); return; }
            bool fresh = !go || state == null || state.id != s.fly.id;
            state = s.fly;
            if (!fresh) return;
            if (!go) Make();
            born = Time.time;
            go.transform.localPosition = state.p;
        }

        public void Play(EventMsg e, Vector3 at)
        {
            if (e.s == "in") { AudioManager.Play(Sfx.UiObjective, at); return; }
            if (e.s != "caught") return;
            var c = combat.Avatar(e.a);
            ArFx.Burst(at, Ui.Sun, 36, 3f, 0.05f);
            AudioManager.Play(Sfx.Success, at, e.a == combat.MyId ? 0.9f : 0.5f);
            if (c) c.OneShot("Magic", 0.6f);
            if (e.a == combat.MyId) combat.Notice($"Luciole ! +{e.n} PV");
        }

        void Make()
        {
            go = new GameObject("Luciole");
            go.transform.SetParent(combat.Shared, false);
            core = ArFx.Glow(new Color(1f, 0.97f, 0.7f));
            glow = ArFx.Glow(Ui.A(Ui.Sun, 0.2f));
            wings = ArFx.Glow(new Color(0.85f, 1f, 0.95f, 0.55f));
            ArFx.Shape("Corps", ArFx.Sphere, core, go.transform).transform.localScale = Vector3.one * Body;
            halo = ArFx.Shape("Halo", ArFx.Sphere, glow, go.transform).transform;
            left = WingShape(-1f);
            right = WingShape(1f);
        }

        Transform WingShape(float side)
        {
            var hinge = new GameObject("Aile").transform;
            hinge.SetParent(go.transform, false);
            var w = ArFx.Shape("Voile", ArFx.Sphere, wings, hinge).transform;
            w.localScale = new Vector3(Wing, 0.008f, Wing * 0.55f);
            w.localPosition = new Vector3(side * Wing * 0.55f, 0.04f, 0f);
            return hinge;
        }

        public void Clear()
        {
            state = null;
            if (!go) return;
            Destroy(go);
            Destroy(core);
            Destroy(glow);
            Destroy(wings);
            go = null;
        }

        void Update()
        {
            if (!Shown) return;
            float t = Time.time - born;
            go.transform.localPosition = Vector3.Lerp(go.transform.localPosition, state.p, 1f - Mathf.Exp(-Follow * Time.deltaTime));
            go.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.9f) * 70f, 0f);
            // elle grandit à l'arrivée et clignote avant de partir : on lit le temps restant sans chiffre
            float size = Mathf.SmoothStep(0f, 1f, t / 0.4f) * (state.left < 3f ? 0.8f + 0.2f * Mathf.Sin(t * 14f) : 1f);
            go.transform.localScale = Vector3.one * Mathf.Max(0.01f, size);
            halo.localScale = Vector3.one * (Halo * (1f + 0.12f * Mathf.Sin(t * 4f)));
            float flap = Mathf.Sin(t * 38f) * 42f;
            left.localRotation = Quaternion.Euler(0f, 0f, -flap);
            right.localRotation = Quaternion.Euler(0f, 0f, flap);
        }
    }
}
