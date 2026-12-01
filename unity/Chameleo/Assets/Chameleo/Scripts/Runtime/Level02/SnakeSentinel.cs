using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>Serpent gardien : cône de vision, détection des caméléons non camouflés, attaque puis retour.</summary>
    public class SnakeSentinel : MonoBehaviour, IDanger
    {
        enum Mode { Watching, Alerted, Striking, Returning, Stunned }

        public float viewDistance = 7f, viewAngle = 70f, sweepAngle = 70f, sweepPeriod = 4f;
        public float detectTime = 0.35f, chaseSpeed = 5f, chaseDuration = 2.4f, leash = 7f;
        [Tooltip("Invisible tant que Caléa ne l'a pas anticipé (ou tant qu'il n'attaque pas)")] public bool hidden;
        public Transform head;
        public MeshRenderer cone;
        public Renderer[] body = new Renderer[0];
        public Transform[] segments = new Transform[0];
        [Tooltip("Racine du cou du modèle (balancement, buste dressé en alerte)")] public Transform neck;
        Quaternion neckRest;
        bool neckReady;

        Mode mode = Mode.Watching;
        float modeTime, baseYaw, anticipatedUntil;
        Vector3 home;
        ChameleonCharacter target;
        readonly Dictionary<ChameleonCharacter, float> seen = new Dictionary<ChameleonCharacter, float>();
        public int Detections { get; private set; }
        public int Hits { get; private set; }
        public bool IsAlert => mode == Mode.Alerted || mode == Mode.Striking;
        public bool IsVisible => !hidden || Time.time < anticipatedUntil || IsAlert;

        public Vector3 DangerPosition => transform.position + Vector3.up * 0.4f;
        public bool IsDangerActive => isActiveAndEnabled;
        public string DangerLabel => hidden ? "Serpent caché" : "Serpent";

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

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
                    if (modeTime > 2f) SetMode(Mode.Returning);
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
                if (t >= detectTime) { Detect(c); return; }
            }
        }

        public bool CanSee(ChameleonCharacter c)
        {
            if (c.IsRespawning || c.IsCamouflaged || c.State == CharacterState.InWater) return false;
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
                cone.enabled = (visible && mode == Mode.Watching) || IsAlert;
                cone.material.SetColor("_BaseColor", IsAlert ? new Color(1f, 0.3f, 0.25f, 0.9f) : new Color(1f, 0.95f, 0.5f, 0.7f));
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
