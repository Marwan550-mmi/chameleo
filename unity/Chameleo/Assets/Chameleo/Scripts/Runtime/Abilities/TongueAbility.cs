using System.Collections.Generic;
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
        float ropeLength, ropeTarget, chainUntil;
        bool chained;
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
            bool aimed = aim.sqrMagnitude > 0.04f;
            Vector3 aimDir = aimed ? CharacterMotor.InputToWorld(aim).normalized : owner.transform.forward;
            ITongueTarget best = null, behind = null;
            float bestScore = float.MaxValue;
            foreach (var t in Registry<ITongueTarget>.All)
            {
                if (t == null || ReferenceEquals(t, owner) || ReferenceEquals(t, exclude) || !t.CanBeTargetedBy(owner)) continue;
                if (!InRange(t)) continue;
                Vector3 to = t.AttachPoint - owner.Mouth;
                Vector3 flat = new Vector3(to.x, 0f, to.z);
                float angle = flat.sqrMagnitude > 0.04f ? Vector3.Angle(aimDir, flat) : 0f;
                // l'écran lui dit « Utiliser la langue » sur cette accroche : sans direction donnée, elle compte comme droit devant, même de dos
                bool asked = owner.IsHuman && t is TongueAnchor && TonguePrompt.NeededToPass(owner, t.AttachPoint);
                if (asked && !aimed) angle = 0f;
                if (angle > 110f && !asked) continue;
                if (!HasLineOfSight(t)) continue;
                if (angle > 110f) { behind = t; continue; }
                // un camarade dans l'eau passe avant tout ; un camarade seulement isolé passe après les anneaux et leviers (pas de tir involontaire)
                var ally = t as ChameleonCharacter;
                float bias = ally == null ? 0f : ally.State == CharacterState.Normal ? 1.5f : -3f;
                float score = to.magnitude + angle / 25f + bias;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best ?? behind;
        }

        public bool InRange(ITongueTarget t) => Reaches(t, Range);

        bool Reaches(ITongueTarget t, float reach) => t != null && Vector3.Distance(owner.Mouth, t.AttachPoint) <= reach;

        public bool HasLineOfSight(ITongueTarget t)
        {
            Vector3 from = owner.Mouth, to = t.AttachPoint;
            if (Sees(t, from, to)) return true;
            // collé au pied de la paroi, le rebord cache l'anneau : la langue passe par-dessus, comme le caméléon qui se hisse
            if (!(t is TongueAnchor) || t.TargetKind != TongueTargetKind.Grapple || to.y <= from.y) return false;
            Vector3 over = new Vector3(from.x, to.y, from.z);
            return !Physics.Linecast(from, over, Layers.SolidMask, QueryTriggerInteraction.Ignore) && Sees(t, over, to);
        }

        static bool Sees(ITongueTarget t, Vector3 from, Vector3 to)
        {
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
            chained = false;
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
                        if (target != null && target.CanBeTargetedBy(owner) && (InRange(target) || chained && Reaches(target, Range + ChainSlack))) Attach();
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
                    chainUntil = 0f;
                    ropeLength = Mathf.Clamp(Vector3.Distance(owner.Center, target.AttachPoint), 1.8f, chained ? Range + ChainSlack : Range);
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
                    pullDistance = Mathf.Max(0.5f, Vector3.Distance(pullStart, RescueLanding()));   // même durée qu'avant
                    PlanRescue();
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
                        if (NextRing() == null || AimsBack(input.move)) { ReleaseSwing(false); return; }
                        chainUntil = Time.time + ChainMemory;
                    }
                    if (Time.time < chainUntil)
                    {
                        var ring = NextRing();
                        if (ring != null && InRange(ring) && HasLineOfSight(ring)) { ChainTo(ring); return; }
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
                    pulledAlly.MoveExternal(BodyPath.Along(rescuePath, k * rescueLength), false);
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
        const float HoistClearance = 0.4f;                                 // au-dessus du rebord avant de passer par-dessus
        const float HoistMaxRise = 2.5f, HoistRiseStep = 0.3f;             // monter plus haut si un poteau ou une paroi dépasse
        static readonly float[] HangOffsets = { 0f, 0.35f, 0.7f };          // suspendu un peu à l'écart d'un poteau ou d'une paroi
        List<Vector3> grapplePath = new List<Vector3>();
        float grappleLength;

        /// <summary>
        /// Traction : si l'accroche est au-dessus du départ et de l'arrivée, le caméléon monte d'abord sous l'accroche puis passe
        /// par-dessus le rebord (hissage) ; sinon trajet direct légèrement bombé. Le trajet retenu ne traverse ni le rebord, ni le
        /// poteau de l'anneau, ni le décor (sinon : suspendu à l'écart, monté plus haut que le rebord, bond plus haut).
        /// </summary>
        void PlanGrapple()
        {
            Vector3 landing = GrappleLanding();
            Vector3 via = target.AttachPoint + Vector3.down * HangBelowAnchor;
            bool hoist = via.y > Mathf.Min(pullStart.y, landing.y) + 0.5f;
            var cc = owner.Motor.Controller;
            grapplePath = hoist ? HoistPath(cc, via, landing) : BodyPath.ClearArc(cc, pullStart, landing, 0.8f, 2.8f) ?? BodyPath.Arc(pullStart, landing, 0.8f);
            grappleLength = BodyPath.Length(grapplePath);
            pullDistance = Mathf.Max(0.5f, grappleLength);
        }

        List<Vector3> HoistPath(CharacterController cc, Vector3 via, Vector3 landing)
        {
            var direct = new List<Vector3> { pullStart, via, landing };
            if (BodyPath.Clear(cc, direct)) return direct;
            Vector3 away = via - landing;
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : -owner.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            foreach (var dir in new[] { away, side, -side })
                foreach (float offset in HangOffsets)
                {
                    if (offset == 0f && dir != away) continue;
                    Vector3 hang = via + dir * offset;
                    for (float top = Mathf.Max(landing.y + HoistClearance, hang.y); top <= via.y + HoistMaxRise; top += HoistRiseStep)
                    {
                        var over = new List<Vector3> { pullStart, hang, new Vector3(hang.x, top, hang.z), new Vector3(landing.x, top, landing.z), landing };
                        if (BodyPath.Clear(cc, over)) return over;
                    }
                }
            return direct;                                                     // aucun trajet libre trouvé : comportement d'origine
        }

        Vector3 GrapplePoint(float g) => BodyPath.Along(grapplePath, g * grappleLength);

        Vector3 rescueLanding;

        Vector3 RescueLanding() => rescueLanding;

        const float RescueArc = 1.4f, RescueArcMax = 3.4f;
        List<Vector3> rescuePath = new List<Vector3>();
        float rescueLength;

        /// <summary>Le frère tiré passe en arc au-dessus d'une rambarde, d'un rocher ou d'une souche (plus haut si besoin) au lieu de les traverser.</summary>
        void PlanRescue()
        {
            var cc = pulledAlly.Motor.Controller;
            rescuePath = BodyPath.ClearArc(cc, pullStart, rescueLanding, RescueArc, RescueArcMax) ?? BodyPath.Arc(pullStart, rescueLanding, RescueArc);
            rescueLength = BodyPath.Length(rescuePath);
        }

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

        const float ChainMemory = 1.6f, ChainReach = 1.5f, ChainAlign = 0.5f, AimBack = -0.3f;
        const float ChainSlack = 1.2f;                                     // entre deux anneaux il tombe un peu pendant que la langue part : elle accroche quand même

        /// <summary>
        /// Anneau suivant dans le sens du passage. Appuyer pendant le retour du balancement lâchait tout (chute dans la rivière) :
        /// la demande est gardée un court instant et la langue part dès que l'anneau suivant est à portée.
        /// </summary>
        ITongueTarget NextRing()
        {
            var from = target as TongueAnchor;
            if (!from) return null;
            ITongueTarget best = null;
            float nearest = Range * ChainReach;
            foreach (var a in TongueAnchor.All)
            {
                if (!a || a == from || a.kind != TongueTargetKind.Swing || !a.CanBeTargetedBy(owner)) continue;
                Vector3 to = a.AttachPoint - from.AttachPoint;
                to.y = 0f;
                float d = to.magnitude;
                if (d >= nearest || Vector3.Dot(to, from.SwingDirection) < d * ChainAlign) continue;
                nearest = d;
                best = a;
            }
            return best;
        }

        bool AimsBack(Vector2 aim) =>
            aim.sqrMagnitude > 0.04f && target is TongueAnchor a && Vector3.Dot(CharacterMotor.InputToWorld(aim).normalized, a.SwingDirection) < AimBack;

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
            chained = true;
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
