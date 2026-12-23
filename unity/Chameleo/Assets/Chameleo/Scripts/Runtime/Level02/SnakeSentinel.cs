using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Serpent gardien : cône de vision, détection des caméléons non camouflés, attaque puis retour.
    /// En option (salle témoin et suite) : il patrouille entre des points, et il entend les bruits (souche creuse frappée par Caléo) :
    /// il va voir d'où ils viennent, ce qui ouvre une fenêtre pour traverser dans son dos.
    /// </summary>
    /// Rôles de toute la famille : Caléa le repère (révélé, cône de vision visible, plus lent à remarquer l'équipe), Caléane révèle un serpent
    /// camouflé, Caléo l'assomme d'un coup de force (4 s), le dôme de Caléon repousse son attaque.
    public class SnakeSentinel : MonoBehaviour, IDanger, INoiseListener, IRevealable, IForceInteractable, IMustBeSeen
    {
        const float BounceStun = 2f, RevealHint = 2.5f;
        enum Mode { Watching, Alerted, Striking, Returning, Stunned, Investigating }

        public float viewDistance = 7f, viewAngle = 70f, sweepAngle = 70f, sweepPeriod = 4f;
        public float detectTime = 0.35f, chaseSpeed = 5f, chaseDuration = 2.4f, leash = 7f;
        [Tooltip("Invisible tant que Caléa ne l'a pas anticipé (ou tant qu'il n'attaque pas)")] public bool hidden;
        [Tooltip("Points de patrouille (vide : il guette depuis sa place)")] public Transform[] patrol = new Transform[0];
        public float patrolSpeed = 1.5f, patrolPause = 1.6f;
        [Tooltip("Entend les bruits (souche creuse frappée par Caléo) et va voir d'où ils viennent")] public bool hearsNoise;
        public float investigateTime = 5.5f;
        [Tooltip("Durée de l'étourdissement après un coup de Force de Caléo (s)")] public float forceStun = 4f;
        [Tooltip("Son regard se lit toujours au sol tant qu'il est visible (sinon : seulement quand Caléa l'a repéré)")] public bool showGaze;
        public Transform head;
        public MeshRenderer cone;
        public Renderer[] body = new Renderer[0];
        public Transform[] segments = new Transform[0];
        [Tooltip("Racine du cou du modèle (balancement, buste dressé en alerte)")] public Transform neck;
        Quaternion neckRest;
        bool neckReady;

        Mode mode = Mode.Watching;
        float modeTime, baseYaw, anticipatedUntil, revealedUntil, stunFor = BounceStun;
        Vector3 home, noisePoint;
        int patrolIndex, patrolStep = 1;
        float pauseTime, arriveYaw;
        ChameleonCharacter target;
        readonly Dictionary<ChameleonCharacter, float> seen = new Dictionary<ChameleonCharacter, float>();
        public int Detections { get; private set; }
        public int Hits { get; private set; }
        public int Distractions { get; private set; }
        public bool IsInvestigating => mode == Mode.Investigating;
        public bool IsAlert => mode == Mode.Alerted || mode == Mode.Striking;
        public bool IsVisible => !hidden || Time.time < anticipatedUntil || Time.time < revealedUntil || IsAlert;
        /// <summary>Le décor qui le cache à la caméra s'efface (pas pour un serpent encore camouflé : il reste à découvrir).</summary>
        public bool ShouldBeSeen => isActiveAndEnabled && IsVisible;
        public bool IsStunned => mode == Mode.Stunned;
        public int Stuns { get; private set; }
        /// <summary>Repéré par Caléa : l'équipe sait où il regarde, il met plus longtemps à remarquer quelqu'un.</summary>
        public bool IsAnticipated => Time.time < anticipatedUntil;
        float DetectDelay => IsAnticipated ? detectTime * AnticipationPower.WarnedDetectFactor : detectTime;

        public Vector3 DangerPosition => transform.position + Vector3.up * 0.4f;
        public bool IsDangerActive => isActiveAndEnabled;
        public string DangerLabel => hidden ? "Serpent caché" : "Serpent";

        void OnEnable() { Registry<IDanger>.Add(this); Registry<INoiseListener>.Add(this); Registry<IRevealable>.Add(this); Registry<IForceInteractable>.Add(this); }
        void OnDisable() { Registry<IDanger>.Remove(this); Registry<INoiseListener>.Remove(this); Registry<IRevealable>.Remove(this); Registry<IForceInteractable>.Remove(this); }

        // Caléane : un serpent camouflé apparaît le temps de la révélation
        public Vector3 RevealPosition => transform.position + Vector3.up * 0.5f;
        public bool IsRevealRelevant => isActiveAndEnabled && hidden && !IsVisible;
        public int RevealPriority => 3;
        public void Reveal(float duration, ChameleonCharacter by)
        {
            revealedUntil = Time.time + duration;
            WorldBubble.Show(transform, "Un serpent caché !", BubbleKind.Failure, UITheme.Danger, Mathf.Min(duration, RevealHint), 1.4f);
        }

        // Caléo : un coup de force l'assomme (il oublie sa cible et rentre ensuite chez lui)
        public bool IsForceAvailable => isActiveAndEnabled && mode != Mode.Stunned;
        const float BodyRadius = 1f;
        /// <summary>Le bord de ses anneaux, pas son centre : son corps arrête Caléo avant.</summary>
        public Vector3 ClosestPoint(Vector3 from)
        {
            Vector3 body = transform.position + Vector3.up * 0.3f;
            return body + Vector3.ClampMagnitude(from - body, BodyRadius);
        }
        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            target = null;
            seen.Clear();
            stunFor = forceStun;
            Stuns++;
            SetMode(Mode.Stunned);
            WorldBubble.Show(transform, "Assommé !", BubbleKind.Success, UITheme.Success, 1.6f, 1.4f);
            return true;
        }

        void Start()
        {
            home = transform.position;
            baseYaw = transform.eulerAngles.y;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            modeTime += dt;
            switch (mode)
            {
                case Mode.Watching when patrol.Length > 0:
                    Patrol(dt);
                    Watch(dt);
                    break;
                case Mode.Investigating: Investigate(dt); break;
                case Mode.Watching:
                    float yaw = baseYaw + Mathf.Sin(Time.time * Mathf.PI * 2f / sweepPeriod) * sweepAngle * 0.5f;
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    Watch(dt);
                    break;
                case Mode.Alerted:
                    if (target) FaceFlat(target.Feet);
                    if (modeTime > 0.45f) SetMode(Mode.Striking);
                    break;
                case Mode.Striking: Strike(dt); break;
                case Mode.Returning:
                    MoveTowards(home, chaseSpeed * 0.6f, dt);
                    if (Flat(transform.position - home) < 0.2f) SetMode(Mode.Watching);
                    break;
                case Mode.Stunned:
                    if (modeTime > stunFor) { stunFor = BounceStun; SetMode(Mode.Returning); }
                    break;
            }
            Animate();
        }

        void Watch(float dt)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!CanSee(c)) { seen.Remove(c); continue; }
                seen.TryGetValue(c, out float t);
                t += dt;
                seen[c] = t;
                if (t >= DetectDelay) { Detect(c); return; }
            }
        }

        void Patrol(float dt)
        {
            var point = patrol[patrolIndex];
            Vector3 goal = point ? point.position : transform.position;
            home = goal;
            if (Flat(goal - transform.position) > 0.25f)
            {
                FaceFlat(goal);
                MoveTowards(goal, patrolSpeed, dt);
                pauseTime = 0f;
                return;
            }
            if (pauseTime == 0f) arriveYaw = transform.eulerAngles.y;
            pauseTime += dt;
            float yaw = arriveYaw + Mathf.Sin(pauseTime * Mathf.PI * 2f / sweepPeriod) * sweepAngle * 0.5f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (pauseTime < patrolPause) return;
            if (patrolIndex + patrolStep < 0 || patrolIndex + patrolStep >= patrol.Length) patrolStep = -patrolStep;
            patrolIndex = Mathf.Clamp(patrolIndex + patrolStep, 0, patrol.Length - 1);
            pauseTime = 0f;
        }

        /// <summary>Un bruit : il va voir, fouille du regard autour, puis reprend sa ronde. Il voit toujours ce qui est devant lui.</summary>
        public void Hear(Vector3 position, float radius, ChameleonCharacter by)
        {
            if (!hearsNoise || !isActiveAndEnabled || IsAlert || Flat(position - transform.position) > radius) return;
            noisePoint = position;
            Distractions++;
            SetMode(Mode.Investigating);
            WorldBubble.Show(transform, "?", BubbleKind.Alert, new Color(1f, 0.85f, 0.4f), 1.6f, 1.3f);
        }

        void Investigate(float dt)
        {
            Vector3 to = noisePoint - transform.position;
            if (Flat(to) > 1.8f && modeTime < investigateTime * 0.6f)
            {
                FaceFlat(noisePoint);
                MoveTowards(noisePoint, chaseSpeed * 0.55f, dt);
            }
            else
            {
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + Mathf.Sin(modeTime * 2.4f) * 35f;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, yaw, 0f), 0.1f);
            }
            Watch(dt);
            if (mode == Mode.Investigating && modeTime > investigateTime) SetMode(Mode.Returning);
        }

        /// <summary>Ce point est-il dans son champ de vision actuel, avec une marge (les bots guettent ainsi le bon moment) ?</summary>
        public bool Watches(Vector3 point, float extraAngle = 25f, float extraDistance = 1.5f)
        {
            if (IsAlert) return true;
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.magnitude > viewDistance + extraDistance) return false;
            return to.magnitude < 1.2f || Vector3.Angle(transform.forward, to) <= viewAngle * 0.5f + extraAngle;
        }

        public bool CanSee(ChameleonCharacter c)
        {
            if (c.IsRespawning || c.IsCamouflaged || c.State == CharacterState.InWater || TallGrass.Hides(c)) return false;
            Vector3 eye = head ? head.position : transform.position + Vector3.up * 0.5f;
            Vector3 to = c.Center - eye;
            if (to.magnitude > viewDistance) return false;
            if (Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(to, Vector3.up)) > viewAngle * 0.5f) return false;
            return !Physics.Linecast(eye, c.Center, Layers.SolidMask, QueryTriggerInteraction.Ignore);
        }

        void Detect(ChameleonCharacter c)
        {
            target = c;
            Detections++;
            seen.Clear();
            SetMode(Mode.Alerted);
            WorldBubble.ShowAlert(transform, 1.2f, 1.2f);
            WorldBubble.Show(c.transform, GameText.Spotted, BubbleKind.Failure, UITheme.Danger, 1.4f);
            AudioManager.Play(Sfx.Hiss, transform.position);
            GameEvents.RaiseDetected(c);
        }

        void Strike(float dt)
        {
            if (!target || target.IsRespawning || target.IsCamouflaged || modeTime > chaseDuration || Flat(transform.position - home) > leash)
            {
                SetMode(Mode.Returning);
                return;
            }
            FaceFlat(target.Feet);
            MoveTowards(target.Feet, chaseSpeed, dt);
            if (Vector3.Distance(transform.position, target.Feet) > 0.9f) return;
            bool hurt = target.ReceiveHit(new HitInfo { origin = transform.position, source = "serpent", sendToCheckpoint = true });
            Hits++;
            if (!hurt) WorldBubble.Show(transform, "Repoussé par le bouclier !", BubbleKind.Success, UITheme.Success, 1.5f);
            SetMode(hurt ? Mode.Returning : Mode.Stunned);
            target = null;
        }

        void SetMode(Mode m)
        {
            mode = m;
            modeTime = 0f;
        }

        void MoveTowards(Vector3 goal, float speed, float dt)
        {
            Vector3 p = Vector3.MoveTowards(transform.position, new Vector3(goal.x, transform.position.y, goal.z), speed * dt);
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            transform.position = p;
        }

        void FaceFlat(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 0.25f);
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        void Animate()
        {
            bool visible = IsVisible;
            foreach (var r in body) if (r) r.enabled = visible;
            if (cone)
            {
                // où il regarde exactement : c'est ce que montre la Vigilance de Caléa (sinon, seul son corps tourné l'indique)
                cone.enabled = IsAlert || (IsAnticipated || showGaze && visible) && (mode == Mode.Watching || mode == Mode.Investigating);
                // fouille après un bruit : cône orangé, il cherche (lisible : c'est le moment de passer dans son dos)
                cone.material.SetColor("_BaseColor", IsAlert ? new Color(1f, 0.3f, 0.25f, 0.9f)
                    : mode == Mode.Investigating ? new Color(1f, 0.7f, 0.3f, 0.75f) : showGaze ? new Color(1f, 0.82f, 0.35f, IsAnticipated ? 0.95f : 0.75f) : new Color(1f, 0.95f, 0.5f, 0.7f));
            }
            for (int i = 0; i < segments.Length; i++)
            {
                if (!segments[i]) continue;
                var lp = segments[i].localPosition;
                lp.x = Mathf.Sin(Time.time * (IsAlert ? 12f : 4f) - i * 0.9f) * 0.12f * (i + 1) / segments.Length;
                segments[i].localPosition = lp;
            }
            if (head) head.localPosition = new Vector3(0f, IsAlert ? 0.75f : 0.45f, 0.35f);
            if (!neck) return;
            if (!neckReady) { neckRest = Quaternion.Inverse(transform.rotation) * neck.rotation; neckReady = true; }
            float sway = Mathf.Sin(Time.time * (IsAlert ? 9f : 2.2f)) * (IsAlert ? 6f : 12f);
            float lean = mode == Mode.Striking ? 28f : IsAlert ? 10f : 0f;
            neck.rotation = transform.rotation * Quaternion.Euler(lean, sway, 0f) * neckRest;
        }

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            anticipatedUntil = Time.time + duration;
            WorldBubble.ShowAlert(transform, duration, 1.3f);
        }

        public bool Threatens(Vector3 position, float horizon) => IsAlert && target && Vector3.Distance(target.Center, position) < 1.5f;
    }
}
