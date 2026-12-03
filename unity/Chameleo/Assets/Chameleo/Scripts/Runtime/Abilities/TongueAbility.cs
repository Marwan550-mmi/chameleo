using System;
using UnityEngine;

namespace Chameleo
{
    public enum TongueTargetKind { Swing, Grapple, Ally, Lever, Object, Ring }

    /// <summary>Tout ce que la langue peut attraper (portée maximale commune : 6 m).</summary>
    public interface ITongueTarget
    {
        Transform TargetTransform { get; }
        Vector3 AttachPoint { get; }
        TongueTargetKind TargetKind { get; }
        bool CanBeTargetedBy(ChameleonCharacter character);
    }

    /// <summary>Cible qui réagit à l'accroche (levier, objet, anneau de tyrolienne).</summary>
    public interface ITongueReactive
    {
        void OnTongueAttached(TongueAbility tongue);
        void OnTongueReleased(TongueAbility tongue);
        /// <summary>Retourne vrai si la langue peut être relâchée maintenant.</summary>
        bool RequestRelease(TongueAbility tongue);
    }

    /// <summary>
    /// Langue commune aux quatre caméléons : visée, lancer visible, accroche et action selon la cible
    /// (balancement, traction, sauvetage d'un frère ou d'une sœur, levier, objet, anneau).
    /// </summary>
    public class TongueAbility : MonoBehaviour, IStateOwner
    {
        enum Phase { Idle, Extending, Attached, Retracting }

        static readonly Color TongueColor = new Color(1f, 0.42f, 0.58f);

        ChameleonCharacter owner;
        CharacterStats stats;
        Phase phase;
        ITongueTarget target;
        Vector3 tip, missPoint;
        float cooldownUntil;
        LineRenderer line;
        Transform tipBall;

        Vector3 swingVelocity;
        float ropeLength, ropeTarget;
        ChameleonCharacter pulledAlly;
        Vector3 pullStart;
        float pullProgress, pullDistance;
        Transform carried;

        public bool IsBusy => phase != Phase.Idle;
        public bool IsAttached => phase == Phase.Attached;
        public bool IsExtending => phase == Phase.Extending;
        public ITongueTarget Target => target;
        public float Range => stats.tongueRange;
        public ChameleonCharacter Owner => owner;
        public Vector3 TipPosition => tip;
        public Vector3 SwingVelocity => swingVelocity;

        public event Action<ITongueTarget> Attached;
        public event Action Released;

        public void Init(ChameleonCharacter character)
        {
            owner = character;
            stats = character.Stats;
            var go = new GameObject("Langue");
            go.transform.SetParent(transform, false);
            line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = MaterialLibrary.Unlit(TongueColor);
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(1f, 0.05f));
            line.positionCount = 2;
            line.numCapVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            tipBall = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            Destroy(tipBall.GetComponent<Collider>());
            tipBall.SetParent(go.transform, false);
            tipBall.localScale = Vector3.one * 0.16f;
            tipBall.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Lit(TongueColor, 0.8f);
            tipBall.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ visée

        bool CanFire => Time.time >= cooldownUntil && (owner.State == CharacterState.Normal || owner.State == CharacterState.Swinging);

        /// <summary>Cible la plus pertinente devant le personnage (ou dans la direction du joystick).</summary>
        public ITongueTarget FindTarget(Vector2 aim, ITongueTarget exclude = null)
        {
            Vector3 aimDir = aim.sqrMagnitude > 0.04f ? CharacterMotor.InputToWorld(aim).normalized : owner.transform.forward;
            ITongueTarget best = null;
            float bestScore = float.MaxValue;
            foreach (var t in Registry<ITongueTarget>.All)
            {
                if (t == null || ReferenceEquals(t, owner) || ReferenceEquals(t, exclude) || !t.CanBeTargetedBy(owner)) continue;
                if (!InRange(t)) continue;
                Vector3 to = t.AttachPoint - owner.Mouth;
                Vector3 flat = new Vector3(to.x, 0f, to.z);
                float angle = flat.sqrMagnitude > 0.04f ? Vector3.Angle(aimDir, flat) : 0f;
                if (angle > 110f) continue;
                if (!HasLineOfSight(t)) continue;
                // un camarade dans l'eau passe avant tout ; un camarade seulement isolé passe après les anneaux et leviers (pas de tir involontaire)
                var ally = t as ChameleonCharacter;
                float bias = ally == null ? 0f : ally.State == CharacterState.Normal ? 1.5f : -3f;
                float score = to.magnitude + angle / 25f + bias;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        public bool InRange(ITongueTarget t) => t != null && Vector3.Distance(owner.Mouth, t.AttachPoint) <= Range;

        public bool HasLineOfSight(ITongueTarget t)
        {
            Vector3 from = owner.Mouth, to = t.AttachPoint;
            if (!Physics.Linecast(from, to, out var hit, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return true;
            return (t.TargetTransform && hit.transform.IsChildOf(t.TargetTransform)) || (to - hit.point).sqrMagnitude < 0.36f;
        }

        /// <summary>Lance la langue vers une cible précise (bots). Faux si hors de portée ou masquée.</summary>
        public bool FireAt(ITongueTarget t)
        {
            if (!CanFire || t == null || !t.CanBeTargetedBy(owner) || !InRange(t) || !HasLineOfSight(t)) return false;
            if (owner.State == CharacterState.Swinging) DetachFromSwing();
            Fire(t);
            return true;
        }

        void Fire(ITongueTarget t)
        {
            target = t;
            phase = Phase.Extending;
            tip = owner.Mouth;
            missPoint = owner.Mouth + owner.transform.forward * Range;
            cooldownUntil = Time.time + stats.tongueCooldown;
            if (t != null && owner.State == CharacterState.Normal) owner.FaceTowards(t.AttachPoint);
            owner.Visual.PlayOneShot("Tongue", 0.5f);
            AudioManager.Play(Sfx.TongueOut, owner.Mouth, 0.7f);
        }

        // ------------------------------------------------------------------ boucle

        public void Tick(CharacterInputFrame input, float dt)
        {
            switch (phase)
            {
                case Phase.Idle:
                    if (input.tonguePressed && CanFire && owner.State == CharacterState.Normal) Fire(FindTarget(input.move));
                    break;
                case Phase.Extending:
                    Vector3 goal = target != null ? target.AttachPoint : missPoint;
                    tip = Vector3.MoveTowards(tip, goal, stats.tongueLaunchSpeed * dt);
                    if ((tip - goal).sqrMagnitude < 0.0025f)
                    {
                        if (target != null && target.CanBeTargetedBy(owner) && InRange(target)) Attach();
                        else { target = null; phase = Phase.Retracting; }
                    }
                    break;
                case Phase.Attached:
                    UpdateAttached(input, dt);
                    break;
                case Phase.Retracting:
                    tip = Vector3.MoveTowards(tip, owner.Mouth, stats.tongueLaunchSpeed * 1.4f * dt);
                    if ((tip - owner.Mouth).sqrMagnitude < 0.01f) phase = Phase.Idle;
                    break;
            }
            UpdateLine();
        }

        void Attach()
        {
            phase = Phase.Attached;
            AudioManager.Play(Sfx.TongueHit, tip, 0.8f);
            switch (target.TargetKind)
            {
                case TongueTargetKind.Swing:
                    if (!owner.TrySetState(CharacterState.Swinging, this)) { Detach(); return; }
                    swingVelocity = owner.Motor.Velocity;
                    ropeLength = Mathf.Clamp(Vector3.Distance(owner.Center, target.AttachPoint), 1.8f, Range);
                    ropeTarget = Mathf.Max(1.8f, ropeLength * 0.82f);
                    break;
                case TongueTargetKind.Grapple:
                    if (!owner.TrySetState(CharacterState.BeingPulled, this)) { Detach(); return; }
                    pullStart = owner.Feet;
                    pullProgress = 0f;
                    PlanGrapple();
                    break;
                case TongueTargetKind.Ally:
                    pulledAlly = target as ChameleonCharacter;
                    if (pulledAlly == null || !pulledAlly.TrySetState(CharacterState.BeingPulled, this)) { pulledAlly = null; Detach(); return; }
                    owner.TrySetState(CharacterState.Rooted, this);
                    pullStart = pulledAlly.Feet;
                    rescueLanding = ComputeRescueLanding(pullStart);
                    pullProgress = 0f;
                    pullDistance = Mathf.Max(0.5f, Vector3.Distance(pullStart, RescueLanding()));
                    break;
                case TongueTargetKind.Ring:
                    owner.TrySetState(CharacterState.Rooted, this);
                    break;
                case TongueTargetKind.Object:
                    carried = target.TargetTransform;
                    break;
            }
            (target as ITongueReactive)?.OnTongueAttached(this);
            Attached?.Invoke(target);
            if (target != null && target.TargetKind == TongueTargetKind.Lever) Detach();
        }

        void UpdateAttached(CharacterInputFrame input, float dt)
        {
            if (target == null) { Detach(); return; }
            tip = target.AttachPoint;
            switch (target.TargetKind)
            {
                case TongueTargetKind.Swing:
                    if (input.jumpPressed) { ReleaseSwing(true); return; }
                    if (input.tonguePressed)
                    {
                        var next = FindTarget(input.move, target);
                        if (next != null && next.TargetKind == TongueTargetKind.Swing) { ChainTo(next); return; }
                        ReleaseSwing(false);
                        return;
                    }
                    SwingTick(input, dt);
                    break;
                case TongueTargetKind.Grapple:
                    pullProgress += stats.tonguePullSpeed * dt / pullDistance;
                    owner.MoveExternal(GrapplePoint(Mathf.Clamp01(pullProgress)), false);
                    if (pullProgress >= 1f) { owner.ReleaseState(this); owner.Motor.ResetMotion(owner.Feet); Detach(); }
                    break;
                case TongueTargetKind.Ally:
                    if (pulledAlly == null) { Detach(); return; }
                    pullProgress += stats.tonguePullSpeed * dt / pullDistance;
                    float k = Mathf.Clamp01(pullProgress);
                    Vector3 q = Vector3.Lerp(pullStart, RescueLanding(), k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.4f;
                    pulledAlly.MoveExternal(q, false);
                    pulledAlly.FaceTowards(owner.Feet);
                    if (k >= 1f) FinishRescue();
                    break;
                case TongueTargetKind.Ring:
                    if (input.tonguePressed && (target as ITongueReactive)?.RequestRelease(this) != false) Detach();
                    break;
                case TongueTargetKind.Object:
                    if (carried) carried.position = Vector3.Lerp(carried.position, owner.Mouth + owner.transform.forward * 0.6f, dt * 10f);
                    if (input.tonguePressed) Detach();
                    break;
            }
        }

        Vector3 GrappleLanding()
        {
            var anchor = target as TongueAnchor;
            return anchor && anchor.landingPoint ? anchor.landingPoint.position : target.AttachPoint + Vector3.down * 1.2f;
        }

        const float HangBelowAnchor = 1.3f;
        Vector3 grappleVia;
        float grappleFirstLeg;
        bool grappleHoist;

        /// <summary>Traction : si l'accroche est au-dessus du départ et de l'arrivée, le caméléon monte d'abord sous l'accroche puis
        /// passe par-dessus le rebord (hissage) ; sinon trajet direct légèrement bombé.</summary>
        void PlanGrapple()
        {
            Vector3 landing = GrappleLanding();
            grappleVia = target.AttachPoint + Vector3.down * HangBelowAnchor;
            grappleHoist = grappleVia.y > Mathf.Min(pullStart.y, landing.y) + 0.5f;
            grappleFirstLeg = grappleHoist ? Vector3.Distance(pullStart, grappleVia) : 0f;
            float total = grappleHoist ? grappleFirstLeg + Vector3.Distance(grappleVia, landing) : Vector3.Distance(pullStart, landing);
            pullDistance = Mathf.Max(0.5f, total);
        }

        Vector3 GrapplePoint(float g)
        {
            Vector3 landing = GrappleLanding();
            if (!grappleHoist) return Vector3.Lerp(pullStart, landing, g) + Vector3.up * Mathf.Sin(g * Mathf.PI) * 0.8f;
            float s = g * pullDistance;
            if (s <= grappleFirstLeg) return Vector3.Lerp(pullStart, grappleVia, s / Mathf.Max(0.01f, grappleFirstLeg));
            return Vector3.Lerp(grappleVia, landing, (s - grappleFirstLeg) / Mathf.Max(0.01f, pullDistance - grappleFirstLeg));
        }

        Vector3 rescueLanding;

        Vector3 RescueLanding() => rescueLanding;

        /// <summary>Point d'arrivée du frère sauvé : sur la terre ferme, derrière ou à côté du sauveteur (jamais côté eau).</summary>
        Vector3 ComputeRescueLanding(Vector3 from)
        {
            Vector3 toWater = from - owner.Feet;
            toWater.y = 0f;
            toWater = toWater.sqrMagnitude > 0.01f ? toWater.normalized : owner.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, toWater);
            foreach (var offset in new[] { -toWater * 1.0f, side * 1.0f, -side * 1.0f, -toWater * 0.6f + side * 0.6f })
            {
                Vector3 p = owner.Feet + offset;
                if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 2.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.point.y - owner.Feet.y) > 0.45f || IsWater(hit.point)) continue;
                // le sauvé doit pouvoir repartir à pied : point relié au NavMesh (pas un rebord isolé au milieu de la rivière)
                if (!UnityEngine.AI.NavMesh.SamplePosition(hit.point, out _, 0.45f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                return hit.point + Vector3.up * 0.05f;
            }
            return owner.Feet + Vector3.up * 0.05f;                      // à défaut : aux pieds du sauveteur, d'où il est venu
        }

        static bool IsWater(Vector3 p)
        {
            foreach (var w in Registry<WaterVolume>.All)
                if (w && w.Contains(p) && p.y < w.surfaceY) return true;
            return false;
        }

        void FinishRescue()
        {
            var ally = pulledAlly;
            pulledAlly = null;
            ally.ReleaseState(this);
            ally.Motor.ResetMotion(ally.Feet);
            owner.ReleaseState(this);
            GameEvents.RaiseRescued(ally, owner);
            AffectionGauge.Add(8f, owner);
            FxFactory.Burst(FxKind.Sparkle, ally.Center, owner.Definition.color);
            AudioManager.Play(Sfx.Success, ally.Center, 0.6f);
            ally.Visual.PlayOneShot("Happy", 1.1f);                         // joie partagée : le sauvé et son sauveteur
            owner.Visual.PlayOneShot("Happy", 1.1f);
            FxFactory.Pulse(ally.Feet + Vector3.up * 0.05f, 2.2f, owner.Definition.color);
            Detach();
        }

        // ------------------------------------------------------------------ balancement

        void SwingTick(CharacterInputFrame input, float dt)
        {
            Vector3 a = target.AttachPoint;
            Vector3 p = owner.Center;
            swingVelocity += Vector3.down * stats.swingGravity * dt;
            var anchor = target as TongueAnchor;
            Vector3 preferred = anchor ? anchor.SwingDirection : Vector3.ProjectOnPlane(a - p, Vector3.up).normalized;
            Vector3 push = CharacterMotor.InputToWorld(input.move);
            if (push.sqrMagnitude < 0.01f) push = preferred * 0.7f;                 // aide automatique vers la sortie
            Vector3 radial = (p - a).normalized;
            swingVelocity += Vector3.ProjectOnPlane(push, radial) * stats.swingAssist * dt;
            swingVelocity *= 1f - 0.06f * dt;
            ropeLength = Mathf.MoveTowards(ropeLength, ropeTarget, dt * 1.6f);
            Vector3 next = p + swingVelocity * dt;
            Vector3 off = next - a;
            if (off.magnitude > ropeLength)
            {
                next = a + off.normalized * ropeLength;
                swingVelocity = Vector3.ProjectOnPlane(swingVelocity, off.normalized);
            }
            owner.MoveExternal(next - Vector3.up * 0.5f, true);
            Vector3 flat = new Vector3(swingVelocity.x, 0f, swingVelocity.z);
            if (flat.sqrMagnitude > 0.2f) owner.transform.rotation = Quaternion.LookRotation(flat);
            if (owner.Motor.Controller.isGrounded && swingVelocity.y < 0f) ReleaseSwing(false);
        }

        void ReleaseSwing(bool hop)
        {
            Vector3 v = swingVelocity + (hop ? Vector3.up * 2.5f : Vector3.zero);
            owner.ReleaseState(this);
            owner.Motor.Velocity = v;
            Detach();
        }

        void DetachFromSwing()
        {
            Vector3 v = swingVelocity;
            owner.ReleaseState(this);
            owner.Motor.Velocity = v;
            (target as ITongueReactive)?.OnTongueReleased(this);
            target = null;
            phase = Phase.Idle;
        }

        void ChainTo(ITongueTarget next)
        {
            DetachFromSwing();
            cooldownUntil = 0f;
            Fire(next);
        }

        // ------------------------------------------------------------------ fin

        /// <summary>Relâche la cible et rentre la langue.</summary>
        public void Detach()
        {
            var t = target;
            target = null;
            if (owner.StateOwner == (object)this) owner.ReleaseState(this);
            if (pulledAlly != null) { pulledAlly.ReleaseState(this); pulledAlly = null; }
            carried = null;
            phase = Phase.Retracting;
            (t as ITongueReactive)?.OnTongueReleased(this);
            Released?.Invoke();
        }

        /// <summary>Arrêt immédiat (réapparition, cinématique).</summary>
        public void Cancel()
        {
            if (phase == Phase.Idle) return;
            Detach();
            phase = Phase.Idle;
            UpdateLine();
        }

        public void OnStateInterrupted(ChameleonCharacter character)
        {
            if (character == pulledAlly) pulledAlly = null;
            if (phase == Phase.Attached || phase == Phase.Extending) Detach();
        }

        void UpdateLine()
        {
            bool show = phase != Phase.Idle;
            line.enabled = show;
            tipBall.gameObject.SetActive(show);
            if (!show) return;
            line.SetPosition(0, owner.Mouth);
            line.SetPosition(1, tip);
            tipBall.position = tip;
        }
    }
}
