using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Graine de pierre lancée par le gardien : vole en cloche vers un point visé. Elle s'écrase sur le dôme de Caléon (qui encaisse
    /// le coup), sur un caméléon (renvoyé au point de contrôle du palier, sans dégât durable) ou sur le décor (poussière).
    /// </summary>
    public class GuardianShot : MonoBehaviour
    {
        const float HitRadius = 0.6f, Size = 0.38f;

        Vector3 from, to;
        float duration, arc, t;
        Vector3 last;
        StoneGuardian owner;
        int obstacles;

        public static int Launched { get; private set; }
        public static int OnShield { get; private set; }
        public static int OnCharacter { get; private set; }
        public static void ResetCounters() => Launched = OnShield = OnCharacter = 0;

        public static GuardianShot Launch(StoneGuardian owner, Vector3 from, Vector3 to, float speed, float arc, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Graine_Du_Gardien";
            go.transform.position = from;
            float size = owner ? owner.shotSize : Size;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = MaterialLibrary.Lit(new Color(0.35f, 0.25f, 0.2f), 0.2f);
            MaterialLibrary.SetEmission(r, color * 1.4f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.35f;
            trail.widthMultiplier = size * 0.8f;
            trail.sharedMaterial = MaterialLibrary.Particle(true);
            trail.startColor = new Color(color.r, color.g, color.b, 0.8f);
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            var shot = go.AddComponent<GuardianShot>();
            shot.owner = owner;
            shot.from = from;
            shot.to = to;
            shot.arc = arc;
            shot.duration = Mathf.Max(0.25f, Vector3.Distance(from, to) / Mathf.Max(1f, speed));
            shot.last = from;
            shot.obstacles = (1 << Layers.Ground) | (1 << Layers.Gameplay) | 1;
            Launched++;
            AudioManager.Play(Sfx.Launch, from);
            return shot;
        }

        /// <summary>Point de la trajectoire à l'instant k (0 = départ, 1 = arrivée) : cloche au-dessus de la ligne droite.</summary>
        public static Vector3 Along(Vector3 from, Vector3 to, float arc, float k) => Vector3.Lerp(from, to, k) + Vector3.up * (4f * arc * k * (1f - k));

        void Update()
        {
            t += Time.deltaTime / duration;
            Vector3 p = Along(from, to, arc, Mathf.Min(t, 1f));
            transform.position = p;
            foreach (var pool in ShieldPool.Live.ToArray())
                if (pool != null && pool.Covers(p) && !pool.Covers(last))
                {
                    OnShield++;
                    if (owner) owner.CountBlocked();
                    AudioManager.Play(Sfx.ShieldBlock, p);
                    pool.Absorb(p);
                    Burst(p, false);
                    return;
                }
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || Vector3.Distance(c.Center, p) > HitRadius) continue;
                if (c.ReceiveHit(new HitInfo { origin = from, source = "graine du gardien", sendToCheckpoint = owner && owner.sendToCheckpoint, knockback = 6f }))
                    OnCharacter++;
                Burst(p, true);
                return;
            }
            if (t > 0.15f && Physics.Linecast(last, p, out var hit, obstacles, QueryTriggerInteraction.Ignore)) { Burst(hit.point, true); return; }
            last = p;
            if (t >= 1f) Burst(p, true);
        }

        void Burst(Vector3 p, bool ground)
        {
            if (ground)
            {
                FxFactory.Burst(FxKind.Dust, p, new Color(0.65f, 0.55f, 0.45f), 1.1f);
                AudioManager.Play(Sfx.Thud, p);
            }
            FxFactory.Burst(FxKind.Sparkle, p, owner ? owner.glow : Color.white, 0.7f);
            Destroy(gameObject);
        }
    }
}
