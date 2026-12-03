using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caméra de groupe pour la télévision (16:9) : plongée d'environ 55° (décalage validé dans Blender : 12 m en
    /// arrière, 17 m au-dessus), recul automatique pour garder le groupe dans une marge de 7 % de l'écran, et effacement
    /// des décors qui masqueraient un personnage (OcclusionFader).
    /// Polissage de décembre 2026 : centre pondéré (un joueur humain compte triple : on ne perd pas de vue son caméléon),
    /// caméléons éloignés de plus de <see cref="GameplayTuning.CameraLeash"/> m exclus du cadrage (une flèche les signale),
    /// recul plafonné (<see cref="GameplayTuning.CameraMaxZoom"/>) et à vitesse limitée, hauteur plafonnée pendant les sauts,
    /// catapultes et tyroliennes, petite secousse pour la Force de Caléo.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class GroupCamera : MonoBehaviour
    {
        public Vector3 offset = new Vector3(0f, 17f, -12f);
        public float minZoom = 1f, maxZoom = 2.2f;
        [Range(0f, 0.3f)] public float safeFrame = 0.07f;
        public float smoothTime = 0.45f;
        [Tooltip("Champ vertical équivalent à l'objectif de 35 mm du rendu Blender")] public float fieldOfView = 32.3f;
        public Transform fadeRoot;

        public static GroupCamera Main { get; private set; }
        public float Zoom => zoom;
        public Vector3 Focus => center;
        public int FadedCount => fader ? fader.FadedCount : 0;
        /// <summary>Caméléons trop loin du groupe, hors du cadrage (indiqués par une flèche au bord de l'écran).</summary>
        public readonly List<ChameleonCharacter> Stragglers = new List<ChameleonCharacter>();
        readonly Dictionary<ChameleonCharacter, float> farSince = new Dictionary<ChameleonCharacter, float>();
        readonly List<Vector3> framed = new List<Vector3>();
        float shakeAmount, shakeUntil;

        /// <summary>Depuis combien de secondes ce caméléon est éloigné du groupe (0 s'il ne l'est pas).</summary>
        public float FarFor(ChameleonCharacter c) => c && farSince.TryGetValue(c, out float t) ? Time.time - t : 0f;
        public float MaxZoomLimit => Mathf.Min(maxZoom, GameplayTuning.CameraMaxZoom);

        /// <summary>Petite secousse (Force de Caléo, impact absorbé) ; ignorée avec les animations réduites.</summary>
        public static void Shake(float amount, float duration)
        {
            if (!Main || UISettings.ReducedMotion) return;
            Main.shakeAmount = Mathf.Max(Main.shakeAmount, amount);
            Main.shakeUntil = Mathf.Max(Main.shakeUntil, Time.time + duration);
        }

        Camera cam;
        Vector3 center, centerVelocity, lastTarget, lead, leadVelocity;
        float zoom = 1f, zoomVelocity;
        OcclusionFader fader;
        bool snapped;

        void Awake()
        {
            Main = this;
            cam = GetComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.farClipPlane = 900f;
            CharacterMotor.ViewReference = transform;
            if (!TryGetComponent(out fader)) fader = gameObject.AddComponent<OcclusionFader>();   // pas de ?? : objets Unity
        }

        void Start() => CollectFadeables(fadeRoot);

        /// <summary>Décors estompés quand ils masquent l'action (voir <see cref="OcclusionFader"/>) ; toute la scène si la racine est nulle.</summary>
        public void CollectFadeables(Transform root) => fader.Collect(root);

        public void Snap()
        {
            if (!Gather(out var c)) return;
            center = c;
            lastTarget = c;
            lead = leadVelocity = Vector3.zero;
            zoom = RequiredZoom(c);
            Apply();
            snapped = true;
        }

        void LateUpdate()
        {
            if (!Gather(out var c)) return;
            if (!snapped) { Snap(); return; }
            // anticipation : le cadrage prend un peu d'avance dans le sens où va le groupe (lissée, plafonnée, à plat)
            float step = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 moving = (c - lastTarget) / step;
            lastTarget = c;
            moving.y = 0f;
            Vector3 wantLead = Vector3.ClampMagnitude(moving * GameplayTuning.CameraLookAhead, GameplayTuning.CameraLeadMax);
            lead = Vector3.SmoothDamp(lead, wantLead, ref leadVelocity, 0.6f);
            center = Vector3.SmoothDamp(center, c + lead, ref centerVelocity, smoothTime);
            float wanted = Mathf.SmoothDamp(zoom, RequiredZoom(center), ref zoomVelocity, smoothTime * 1.6f);
            float dt = Time.deltaTime;
            zoom = Mathf.Clamp(zoom + Mathf.Clamp(wanted - zoom, -GameplayTuning.CameraZoomInRate * dt, GameplayTuning.CameraZoomOutRate * dt), minZoom, MaxZoomLimit);
            Apply();
        }

        void Apply()
        {
            Vector3 jolt = Vector3.zero;
            if (Time.time < shakeUntil) jolt = Random.insideUnitSphere * shakeAmount * ((shakeUntil - Time.time) * 4f);
            else shakeAmount = 0f;
            transform.position = center + offset * zoom + jolt;
            transform.rotation = Quaternion.LookRotation(-offset.normalized, Vector3.up);
        }

        /// <summary>Centre du groupe et points à cadrer ; met à jour la liste des caméléons éloignés.</summary>
        bool Gather(out Vector3 c)
        {
            c = Vector3.zero;
            framed.Clear();
            Stragglers.Clear();
            var active = new List<ChameleonCharacter>();
            foreach (var ch in ChameleonCharacter.All) if (ch && !ch.IsRespawning) active.Add(ch);
            if (active.Count == 0) return false;
            // centre robuste : le caméléon le plus « central » (somme pondérée des distances aux autres ; un joueur humain compte triple),
            // puis ceux qui sont dans la laisse autour de lui, puis on recentre sur ce noyau. Une moyenne serait tirée par l'isolé.
            ChameleonCharacter pivot = active[0];
            float best = float.MaxValue;
            foreach (var a in active)
            {
                float cost = 0f;
                foreach (var b in active) if (b != a) cost += Flat(a.Feet - b.Feet) * (b.IsHuman ? 3f : 1f);
                if (cost < best) { best = cost; pivot = a; }
            }
            var core = active.FindAll(ch => Flat(ch.Feet - pivot.Feet) <= GameplayTuning.CameraLeash);
            Vector3 mid = Vector3.zero;
            foreach (var ch in core) mid += ch.Feet;
            mid /= core.Count;
            var refined = active.FindAll(ch => Flat(ch.Feet - mid) <= GameplayTuning.CameraLeash);
            if (refined.Count >= core.Count) core = refined;
            if (active.Exists(ch => ch.IsHuman) && !core.Exists(ch => ch.IsHuman))          // jamais tous les joueurs humains hors du cadre
                core = active.FindAll(ch => ch.IsHuman);
            foreach (var ch in active)
            {
                if (core.Contains(ch)) { farSince.Remove(ch); continue; }
                Stragglers.Add(ch);
                if (!farSince.ContainsKey(ch)) farSince[ch] = Time.time;
            }
            float ground = float.MaxValue;
            foreach (var ch in core) if (ch.Motor.IsGrounded) ground = Mathf.Min(ground, ch.Feet.y);
            if (ground == float.MaxValue) foreach (var ch in core) ground = Mathf.Min(ground, ch.Feet.y);
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            foreach (var ch in core)
            {
                Vector3 p = ch.Feet;
                p.y = Mathf.Min(p.y, ground + GameplayTuning.CameraMaxLift);     // en vol : on ne suit pas toute la hauteur
                framed.Add(p);
                lo = Vector3.Min(lo, p);
                hi = Vector3.Max(hi, p);
            }
            c = (lo + hi) * 0.5f;
            return true;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        float RequiredZoom(Vector3 c)
        {
            Vector3 savedPos = transform.position;
            Quaternion savedRot = transform.rotation;
            transform.rotation = Quaternion.LookRotation(-offset.normalized, Vector3.up);
            float k = minZoom, limit = MaxZoomLimit;
            for (; k < limit; k += 0.05f)
            {
                transform.position = c + offset * k;
                if (AllInside()) break;
            }
            transform.SetPositionAndRotation(savedPos, savedRot);
            return Mathf.Min(k, limit);
        }

        bool AllInside()
        {
            foreach (var p in framed)
                if (!Inside(p) || !Inside(p + Vector3.up * 1.2f)) return false;
            return true;
        }

        bool Inside(Vector3 p)
        {
            var v = cam.WorldToViewportPoint(p);
            return v.z > 0f && v.x >= safeFrame && v.x <= 1f - safeFrame && v.y >= safeFrame && v.y <= 1f - safeFrame;
        }
    }
}
