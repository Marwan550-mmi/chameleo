using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Corps de Venon. Le jeu ne pilote que sa tête, l'endroit du rebord où son cou se dresse et sa queue ; le reste du corps suit une
    /// courbe continue : le cou en S, puis l'anneau enroulé autour de l'arène. Quand la tête frappe, tout le corps glisse derrière elle.
    /// Os modelés dans Blender (venon.py) : « Corps_00…47 » le long du dos, « Tete », « Machoire », « Collerette_G/D », « Langue_1…3 ».
    /// </summary>
    public class Venon : MonoBehaviour
    {
        const int NeckSteps = 30;
        const float RingStep = 1.1f, Sunk = 17f, TailHang = 7f, JawOpen = 46f, Folded = 34f, Spread = -8f, Follow = 9f;
        const float FlashPeak = 0.6f;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), TintId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Centre de l'arène (au sol)")] public Transform arena;
        [Tooltip("Rayon de l'anneau que forme son corps (m)")] public float ringRadius = 19.5f;
        public float ringHeight = 0.9f;
        [Tooltip("Sens où traîne le corps depuis le cou (+1 : angles croissants)")] public float side = 1f;
        [Tooltip("Longueur de queue qui peut balayer l'arène (m)")] public float tailLength = 15f;

        /// <summary>Pose voulue ; la pose réelle la rejoint en douceur, sauf avec <see cref="Snap"/>.</summary>
        public Vector3 HeadGoal { get; set; }
        public Quaternion LookGoal { get; set; } = Quaternion.identity;
        public float BaseAngle { get; set; } = 90f;
        public float Jaw { get; set; }
        public float Flare { get; set; }
        /// <summary>0 : sous le rebord, 1 : enroulé autour de l'arène.</summary>
        public float Rise { get; set; }
        /// <summary>0 : la queue pend derrière le rebord, 1 : couchée en travers de l'arène.</summary>
        public float Tail { get; set; }
        public float TailSwing { get; set; }
        /// <summary>Vivacité de la tête (une frappe la rend bien plus raide que la garde).</summary>
        public float Stiffness { get; set; } = Follow;
        public Vector3 Head { get; private set; }
        public Quaternion Look { get; private set; } = Quaternion.identity;
        public Vector3 Mouth => Head + Look * new Vector3(0f, 0.1f, 3.4f) * size;
        public Vector3 Brow => Head + Look * new Vector3(0f, 1.2f, 1.6f) * size;
        public bool Shown { get; private set; }
        public float Size => size;

        struct Bone { public Transform t; public float s; public Quaternion local; }

        readonly List<Bone> spine = new List<Bone>();
        readonly List<Vector3> path = new List<Vector3>();
        readonly List<float> along = new List<float>();
        Transform head, jaw;
        readonly Transform[] collar = new Transform[2];
        readonly Quaternion[] collarLocal = new Quaternion[2];
        readonly float[] collarSide = new float[2];
        Transform[] tongue;
        Quaternion headLocal, jawLocal;
        Vector3[] tongueRest;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        float size = 1f, length, flash, jawNow, flareNow, nextFlick, flick;
        Color flashColor, tint = Color.white, glow = Color.black;
        bool ready;

        void Awake() => Prepare();

        void Prepare()
        {
            if (ready) return;
            ready = true;
            block = new MaterialPropertyBlock();
            renderers = GetComponentsInChildren<Renderer>(true);
            size = transform.lossyScale.x;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            head = bones["Tete"];
            jaw = bones["Machoire"];
            tongue = new[] { bones["Langue_1"], bones["Langue_2"], bones["Langue_3"] };
            var list = new List<Transform>();
            for (int i = 0; bones.TryGetValue($"Corps_{i:00}", out var b); i++) list.Add(b);
            Vector3 back = (list[list.Count - 1].position - list[0].position).normalized;
            Quaternion rest = Quaternion.LookRotation(-back, Vector3.up), toRest = Quaternion.Inverse(rest);
            foreach (var b in list) spine.Add(new Bone { t = b, s = Vector3.Dot(b.position - head.position, back), local = toRest * b.rotation });
            length = spine[spine.Count - 1].s + 1f;
            headLocal = toRest * head.rotation;
            jawLocal = toRest * jaw.rotation;
            for (int i = 0; i < 2; i++)
            {
                collar[i] = bones[i == 0 ? "Collerette_G" : "Collerette_D"];
                collarLocal[i] = toRest * collar[i].rotation;
                collarSide[i] = Mathf.Sign(Vector3.Dot(collar[i].position - head.position, rest * Vector3.right));
            }
            tongueRest = System.Array.ConvertAll(tongue, t => t.localScale);
            foreach (var r in renderers) if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;     // les os quittent la boîte d'origine
            Show(false);
        }

        public void Show(bool on)
        {
            Prepare();
            Shown = on;
            foreach (var r in renderers) r.enabled = on;
        }

        public static Vector3 Dir(float degrees) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0f, Mathf.Sin(degrees * Mathf.Deg2Rad));

        /// <summary>Garde haute, face à un point : la pose de menace du cobra.</summary>
        public void Guard(Vector3 at, float reach, float height)
        {
            HeadGoal = arena.position + Dir(BaseAngle) * reach + Vector3.up * height;
            Aim(at);
        }

        public void Aim(Vector3 at)
        {
            Vector3 d = at - HeadGoal;
            if (d.sqrMagnitude > 0.01f) LookGoal = Quaternion.LookRotation(d);
        }

        public void Snap()
        {
            Head = HeadGoal;
            Look = LookGoal;
        }

        public void Calm() => Stiffness = Follow;

        /// <summary>Éclat d'un coup : assez pour le sentir, jamais au point de blanchir l'écran (le halo de l'image amplifie déjà).</summary>
        public void Flash(Color c)
        {
            float peak = c.maxColorComponent;
            flashColor = peak > FlashPeak ? c * (FlashPeak / peak) : c;
            flash = 1f;
        }

        public void Tint(Color multiply, Color emission)
        {
            tint = multiply;
            glow = emission;
        }

        void LateUpdate()
        {
            if (!Shown) return;
            float dt = Time.deltaTime, k = 1f - Mathf.Exp(-Stiffness * dt);
            Vector3 breath = Vector3.up * (0.22f * Mathf.Sin(Time.time * 1.7f)) + Dir(BaseAngle + 90f) * (0.4f * Mathf.Sin(Time.time * 0.9f));
            Head = Vector3.Lerp(Head, HeadGoal + (Stiffness > Follow ? Vector3.zero : breath), k);
            Look = Quaternion.Slerp(Look, LookGoal, k);
            jawNow = Mathf.Lerp(jawNow, Jaw, 1f - Mathf.Exp(-14f * dt));
            flareNow = Mathf.Lerp(flareNow, Flare, 1f - Mathf.Exp(-8f * dt));
            BuildPath();
            PlaceSpine();
            PlaceHead(dt);
            flash = Mathf.MoveTowards(flash, 0f, dt * 2.2f);
            foreach (var r in renderers)
            {
                r.GetPropertyBlock(block);
                block.SetColor(TintId, tint);
                block.SetColor(EmissionId, glow + flashColor * (flash * flash));
                r.SetPropertyBlock(block);
            }
        }

        // ------------------------------------------------------------------ courbe du corps, de la tête vers la queue

        void Add(Vector3 p)
        {
            along.Add(path.Count == 0 ? 0f : along[along.Count - 1] + Vector3.Distance(path[path.Count - 1], p));
            path.Add(p);
        }

        void BuildPath()
        {
            path.Clear();
            along.Clear();
            Vector3 foot = Ring(0f), back = (Ring(RingStep) - foot).normalized;
            float reach = Vector3.Distance(Head, foot);
            Vector3 c1 = Head - Look * Vector3.forward * Mathf.Clamp(reach * 0.42f, 3f, 9f) + Vector3.up * 0.6f;
            Vector3 c2 = foot - back * Mathf.Clamp(reach * 0.35f, 3f, 7f) + Vector3.up * Mathf.Clamp(reach * 0.3f, 2f, 6f);
            for (int i = 0; i < NeckSteps; i++)
            {
                float t = i / (float)NeckSteps, u = 1f - t;
                Add(u * u * u * Head + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * foot);
            }
            float ring = Mathf.Max(RingStep, length - along[along.Count - 1]);
            for (float d = 0f; d <= ring + RingStep; d += RingStep) Add(OnRing(d, ring));
        }

        /// <summary>Point de l'anneau à une distance donnée du pied du cou ; il ondule et respire.</summary>
        Vector3 Ring(float d)
        {
            float a = BaseAngle + side * d / ringRadius * Mathf.Rad2Deg;
            float r = ringRadius + 0.45f * Mathf.Sin(d * 0.33f - Time.time * 0.9f);
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Rise * 1.7f - 0.7f * Mathf.Clamp01(d / 40f)));
            float y = Mathf.Lerp(-Sunk, ringHeight, up) + 0.18f * Mathf.Sin(d * 0.5f - Time.time * 1.3f);
            return arena.position + Dir(a) * r + Vector3.up * y;
        }

        Vector3 OnRing(float d, float ring)
        {
            Vector3 p = Ring(d);
            float left = ring - d;                                        // distance jusqu'au bout de la queue
            if (left > tailLength) return p;
            float e = 1f - left / tailLength;
            Vector3 rest = p + Vector3.down * (TailHang * e * e);
            if (Tail < 0.001f) return rest;
            Vector3 root = Ring(ring - tailLength), inward = arena.position - root;
            inward.y = 0f;
            Vector3 lie = root + Quaternion.Euler(0f, TailSwing + 14f * Mathf.Sin(e * 3f) * (1f - e), 0f) * inward.normalized * (e * tailLength);
            float arch = Mathf.Sin(Mathf.Clamp01(Tail) * Mathf.PI) * 5f * e;      // elle passe par-dessus le rebord
            lie.y = Mathf.Lerp(root.y, arena.position.y + 0.5f, Mathf.Clamp01(e * 3f)) + arch;
            return Vector3.Lerp(rest, lie, Mathf.SmoothStep(0f, 1f, Tail));
        }

        /// <summary>Attache de la queue sur le rebord, et direction du centre vue de là : pour annoncer le balayage.</summary>
        public Vector3 TailRoot
        {
            get
            {
                float neck = along.Count > NeckSteps ? along[NeckSteps - 1] : 16f;
                return Ring(Mathf.Max(0f, length - neck - tailLength));
            }
        }

        Vector3 At(float s)
        {
            int lo = 0, hi = along.Count - 1;
            if (s >= along[hi]) return path[hi];
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (along[mid] <= s) lo = mid; else hi = mid;
            }
            return Vector3.Lerp(path[lo], path[hi], Mathf.InverseLerp(along[lo], along[hi], s));
        }

        /// <summary>Le dos reste vers le haut sur l'anneau et suit la tête le long du cou, sans vrille brusque.</summary>
        void PlaceSpine()
        {
            const float Span = 0.7f, NeckShare = 12f;
            Vector3 up = Vector3.up;
            for (int i = spine.Count - 1; i >= 0; i--)
            {
                var b = spine[i];
                Vector3 t = At(Mathf.Max(0f, b.s - Span)) - At(b.s + Span);
                t = t.sqrMagnitude > 1e-4f ? t.normalized : Look * Vector3.forward;
                up = Vector3.ProjectOnPlane(up, t).normalized;
                float near = Mathf.Clamp01(1f - b.s / NeckShare);
                Vector3 want = Vector3.ProjectOnPlane(near > 0f ? Look * Vector3.up : Vector3.up, t);
                float pull = 0.5f * (near > 0f ? near : Mathf.Clamp01(want.magnitude));
                if (want.sqrMagnitude > 0.01f) up = Vector3.Slerp(up, want.normalized, pull).normalized;
                b.t.SetPositionAndRotation(At(b.s), Quaternion.LookRotation(t, up) * b.local);
            }
        }

        void PlaceHead(float dt)
        {
            head.SetPositionAndRotation(Head, Look * headLocal);
            jaw.rotation = Quaternion.AngleAxis(JawOpen * jawNow, Look * Vector3.right) * Look * jawLocal;
            float fold = Mathf.Lerp(Folded, Spread, flareNow) + 3f * Mathf.Sin(Time.time * 2.1f);
            for (int i = 0; i < 2; i++) collar[i].rotation = Quaternion.AngleAxis(fold * collarSide[i], Look * Vector3.up) * Look * collarLocal[i];
            if (Time.time > nextFlick) { nextFlick = Time.time + Random.Range(1.2f, 3f); flick = 1f; }
            flick = Mathf.MoveTowards(flick, 0f, dt * 1.6f);
            float outward = Mathf.Max(Mathf.Sin(flick * Mathf.PI), jawNow * 0.8f);
            tongue[0].localScale = tongueRest[0] * Mathf.Lerp(0.15f, 1f, outward);
        }
    }
}
