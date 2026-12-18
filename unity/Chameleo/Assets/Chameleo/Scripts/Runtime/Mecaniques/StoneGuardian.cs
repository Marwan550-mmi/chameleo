using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Gardien de pierre : tant qu'un caméléon est dans sa zone de garde, il tire des salves de graines de pierre vers l'équipe.
    /// Chaque salve est annoncée à tous (yeux qui s'allument, son de charge, repères rouges au sol pendant la charge) : aucun tir
    /// n'est une surprise. La Vigilance de Caléa montre davantage : les trajectoires en bleu et les points d'impact de la prochaine
    /// salve dès la fin de la précédente, ce qui laisse le temps de se placer. Le dôme de Caléon bloque les graines.
    /// </summary>
    public class StoneGuardian : MonoBehaviour, IDanger
    {
        public enum Phase { Sleeping, Waiting, Charging }

        [Header("Tir")]
        public Transform muzzle;
        public int volley = 2;
        public float interval = 3.4f, chargeTime = 1.1f, shotSpeed = 9f, arcHeight = 1.6f, spread = 1.5f;
        [Tooltip("Délai entre l'entrée d'un caméléon dans la zone et le début de la première charge (s)")] public float wakeDelay = 1.7f;
        public bool sendToCheckpoint = true;
        [Tooltip("Diamètre des graines (m) : de gros rochers pour le géant du palier 7")] public float shotSize = 0.38f;
        [Tooltip("Nom du danger montré par Caléa")] public string label = "Gardien de pierre";
        [Header("Zone de garde (monde, alignée sur les axes)")]
        public Vector3 watchCenter;
        public Vector3 watchSize = new Vector3(10f, 6f, 14f);
        [Header("Apparence")]
        public Renderer[] eyes;
        public Color glow = new Color(1f, 0.45f, 0.15f);
        [Tooltip("Corps teinté pendant la charge (facultatif) : la couleur du caméléon qui protège l'équipe")] public Renderer[] body = new Renderer[0];
        [Tooltip("Alpha 0 : pas de teinte du corps")] public Color threatColor = Color.clear;

        static readonly Color Foresight = new Color(0.3f, 0.65f, 1f);
        const int ArcPoints = 14;

        public Phase State { get; private set; } = Phase.Sleeping;
        public int Volleys { get; private set; }
        public float AnticipatedUntil { get; private set; }
        public bool IsAnticipated => Time.time < AnticipatedUntil;
        public bool Silenced { get; set; }
        /// <summary>Graines arrêtées par un dôme de Caléon depuis le début.</summary>
        public int Blocked { get; private set; }
        /// <summary>Une salve vient de partir (le géant du palier 7 lance son bras à ce moment).</summary>
        public event System.Action Fired;
        internal void CountBlocked() => Blocked++;
        /// <summary>Secondes avant le prochain tir (charge comprise).</summary>
        public float TimeToShot => State == Phase.Charging ? chargeTime - phaseTime : State == Phase.Waiting ? interval - phaseTime + chargeTime : 99f;
        public IReadOnlyList<Vector3> Planned => planned;

        float phaseTime;
        readonly List<Vector3> planned = new List<Vector3>();
        readonly List<LineRenderer> arcs = new List<LineRenderer>();
        readonly List<Transform> marks = new List<Transform>();

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() { Registry<IDanger>.Remove(this); ShowPlan(false, false); }

        Vector3 Muzzle => muzzle ? muzzle.position : transform.position + Vector3.up * 2f;

        public bool Watches(Vector3 p)
        {
            Vector3 d = p - watchCenter;
            return Mathf.Abs(d.x) <= watchSize.x * 0.5f && Mathf.Abs(d.y) <= watchSize.y * 0.5f && Mathf.Abs(d.z) <= watchSize.z * 0.5f;
        }

        List<ChameleonCharacter> Intruders()
        {
            var list = new List<ChameleonCharacter>();
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning && Watches(c.Feet)) list.Add(c);
            return list;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var intruders = Silenced ? new List<ChameleonCharacter>() : Intruders();
            if (intruders.Count == 0)
            {
                if (State != Phase.Sleeping) { State = Phase.Sleeping; phaseTime = 0f; }
                Eyes(Time.time < glareUntil ? 2.2f + 0.8f * Mathf.Sin(Time.time * 20f) : Silenced ? 0f : 0.15f);
                Body(0f);
                ShowPlan(false, false);
                return;
            }
            if (State == Phase.Sleeping) { State = Phase.Waiting; phaseTime = Mathf.Max(0f, interval - wakeDelay); }   // réveil
            phaseTime += dt;
            if (State == Phase.Waiting)
            {
                Plan(intruders);                                                  // la visée suit l'équipe jusqu'à la charge
                Eyes(0.25f + 0.1f * Mathf.Sin(Time.time * 3f));
                Body(0.12f);
                if (phaseTime < interval) { ShowPlan(IsAnticipated, false); return; }
                State = Phase.Charging;
                phaseTime = 0f;
                Plan(intruders);                                                  // visée figée : ce qui est montré sera tiré
                AudioManager.Play(Sfx.Charge, transform.position);
            }
            float k = Mathf.Clamp01(phaseTime / chargeTime);
            Eyes(0.4f + 2.6f * k * (0.8f + 0.2f * Mathf.Sin(Time.time * 30f)));
            Body(0.25f + 0.75f * k);
            ShowPlan(true, !IsAnticipated);
            if (phaseTime < chargeTime) return;
            Fire();
            Volleys++;
            State = Phase.Waiting;
            phaseTime = 0f;
        }

        /// <summary>
        /// Visée : chaque graine vise un caméléon (à tour de rôle d'une salve à l'autre), avec un peu d'avance sur sa marche.
        /// Si la salve compte plus de graines que de cibles, les graines en trop encadrent la cible pour couper la fuite de côté.
        /// </summary>
        void Plan(List<ChameleonCharacter> intruders)
        {
            planned.Clear();
            float wait = State == Phase.Charging ? chargeTime - phaseTime : 0f;
            for (int i = 0; i < volley; i++)
            {
                var c = intruders[(Volleys + i) % intruders.Count];
                float flight = Vector3.Distance(Muzzle, c.Feet) / shotSpeed;
                Vector3 aim = c.Feet + Vector3.ClampMagnitude(c.Motor.HorizontalVelocity * (flight + wait), 2.5f);
                int round = i / intruders.Count;
                if (round > 0)
                {
                    Vector3 dir = aim - Muzzle;
                    dir.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward);
                    aim += side * spread * (round % 2 == 1 ? 1f : -1f) * ((round + 1) / 2);
                }
                planned.Add(aim + Vector3.up * 0.3f);
            }
        }

        void Fire()
        {
            foreach (var target in planned) GuardianShot.Launch(this, Muzzle, target, shotSpeed, arcHeight, glow);
            FxFactory.Burst(FxKind.Dust, Muzzle, new Color(0.7f, 0.6f, 0.5f), 0.8f);
            GroupCamera.Shake(0.05f, 0.12f);
            Fired?.Invoke();
        }

        /// <summary>Le corps s'allume à la couleur de la menace pendant la charge : on voit qu'il attaque, et qui doit protéger.</summary>
        void Body(float k)
        {
            if (threatColor.a <= 0f || body == null) return;
            float pulse = k > 0.2f ? 0.8f + 0.2f * Mathf.Sin(Time.time * 18f) : 1f;
            foreach (var r in body) if (r) MaterialLibrary.SetEmission(r, threatColor * (1.4f * k * pulse));
        }

        void Eyes(float intensity)
        {
            if (eyes == null) return;
            foreach (var e in eyes) if (e) MaterialLibrary.SetEmission(e, glow * intensity);
        }

        // ------------------------------------------------------------------ trajectoires (Caléa) et repères d'impact (tous)

        /// <summary>
        /// <paramref name="on"/> : plan visible ; <paramref name="warningOnly"/> : pendant la charge sans Vigilance, seuls des repères
        /// rouges au sol annoncent les impacts (équitable pour tous, mais tardif). Avec la Vigilance : trajectoires bleues dès l'attente.
        /// </summary>
        void ShowPlan(bool on, bool warningOnly)
        {
            while (arcs.Count < planned.Count) { arcs.Add(NewArc()); marks.Add(NewMark()); }
            for (int i = 0; i < arcs.Count; i++)
            {
                bool visible = on && i < planned.Count;
                arcs[i].enabled = visible && !warningOnly;
                marks[i].gameObject.SetActive(visible);
                if (!visible) continue;
                Color c = warningOnly ? new Color(1f, 0.3f, 0.2f) : Foresight;
                float pulse = State == Phase.Charging ? 0.6f + 0.4f * Mathf.Sin(Time.time * 18f) : 0.7f;
                if (!warningOnly)
                {
                    for (int j = 0; j < ArcPoints; j++) arcs[i].SetPosition(j, GuardianShot.Along(Muzzle, planned[i], arcHeight, j / (ArcPoints - 1f)));
                    arcs[i].startColor = new Color(c.r, c.g, c.b, 0.15f);
                    arcs[i].endColor = new Color(c.r, c.g, c.b, 0.85f * pulse);
                }
                marks[i].position = new Vector3(planned[i].x, planned[i].y - 0.25f, planned[i].z);
                float shrink = State == Phase.Charging ? Mathf.Lerp(1.4f, 0.8f, phaseTime / chargeTime) : 1.1f;
                marks[i].localScale = Vector3.one * shrink;
                marks[i].GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.75f * pulse));
            }
        }

        LineRenderer NewArc()
        {
            var go = new GameObject("Trajectoire_Prevue");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = ArcPoints;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.09f;
            line.sharedMaterial = MaterialLibrary.Particle(true);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        Transform NewMark()
        {
            var go = new GameObject("Impact_Prevu");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.55f, 0.75f, 40);
            var r = go.AddComponent<MeshRenderer>();
            r.material = new Material(MaterialLibrary.Unlit(new Color(1f, 0.3f, 0.2f, 0.7f)));
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        // ------------------------------------------------------------------ IDanger (Caléa)

        /// <summary>Le danger est là où les graines tombent : les impacts prévus quand il vise, sinon le cœur de sa zone de garde.</summary>
        public Vector3 DangerPosition
        {
            get
            {
                if (State == Phase.Sleeping || planned.Count == 0) return watchCenter + Vector3.up;
                Vector3 sum = Vector3.zero;
                foreach (var p in planned) sum += p;
                return sum / planned.Count;
            }
        }

        float glareUntil;

        /// <summary>Regard menaçant (teaser) : les yeux flamboient quelques secondes sans tirer.</summary>
        public void Glare(float seconds) => glareUntil = Time.time + seconds;
        public bool IsDangerActive => isActiveAndEnabled && !Silenced;
        public string DangerLabel => label;

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            AnticipatedUntil = Time.time + duration * 1.6f;                       // la trajectoire reste visible sur deux salves
            WorldBubble.ShowAlert(transform, duration, 3.4f);
        }

        public bool Threatens(Vector3 position, float horizon)
        {
            if (State == Phase.Sleeping || TimeToShot > horizon) return false;
            foreach (var p in planned) if (Vector3.Distance(new Vector3(p.x, position.y, p.z), position) < 1.6f) return true;
            return false;
        }
    }
}
