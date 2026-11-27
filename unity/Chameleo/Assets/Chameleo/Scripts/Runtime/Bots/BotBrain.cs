using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Intelligence d'un caméléon sans joueur humain. Elle écrit dans la même source de commandes qu'un humain.
    /// Réflexes communs (sauvetage à la langue, pouvoirs au bon moment), puis ordres du palier en cours
    /// (se placer, tenir une plaque, pousser, sauter, se balancer, se camoufler…). Navigation : NavMesh + évitement
    /// des bords et de l'eau.
    /// </summary>
    public class BotBrain : MonoBehaviour
    {
        ChameleonCharacter self;
        ProgrammableInputSource input;
        NavMeshPath path;
        Vector3[] corners = new Vector3[0];
        int corner;
        Vector3 pathGoal;
        float repathAt, lastProgressTime;
        Vector3 lastPosition;
        bool airborneJump;
        Vector3 jumpLanding;

        public BotOrder CurrentOrder { get; private set; }
        public string Status { get; private set; } = "";
        public bool Enabled = true;

        public void Init(ChameleonCharacter character)
        {
            self = character;
            input = character.BotInput;
            path = new NavMeshPath();
        }

        public void Think(float dt)
        {
            input.Clear();
            if (!Enabled || self.IsRespawning || self.InputLocked) return;
            switch (self.State)
            {
                case CharacterState.Swinging: SwingLogic(); return;
                case CharacterState.Normal: break;
                case CharacterState.Rooted:
                    var rooted = Zone ? Zone.GetOrder(self) : BotOrder.Idle();
                    if (rooted.action == BotAction.ReleaseTongue) input.Tongue = Pulse;
                    CurrentOrder = rooted;
                    Status = rooted.note ?? "tient";
                    return;
                default: return;
            }
            if (airborneJump && !self.Motor.IsGrounded) { input.Move = self.Motor.SteerTowards(jumpLanding); return; }
            airborneJump = false;
            if (TryRescue()) return;
            PowerReflexes();
            var order = Zone ? Zone.GetOrder(self) : BotOrder.Idle();
            CurrentOrder = order;
            Execute(order);
        }

        static PuzzleZone Zone => LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;

        // ------------------------------------------------------------------ ordres

        void Execute(BotOrder o)
        {
            Status = o.note ?? o.action.ToString();
            input.Camouflage = o.camouflage;
            switch (o.action)
            {
                case BotAction.MoveTo:
                    NavigateTo(o.point, o.tolerance, o.direct);
                    break;
                case BotAction.Stay:
                    if (NavigateTo(o.point, o.tolerance, o.direct) && o.lookAt != Vector3.zero) self.FaceTowards(o.lookAt);
                    break;
                case BotAction.Power:
                    if (NavigateTo(o.point, o.tolerance, true))
                    {
                        self.FaceTowards(o.lookAt);
                        input.Power = self.Power.IsReady && Pulse;      // appuis successifs, pas un bouton maintenu
                    }
                    break;
                case BotAction.Tongue:
                case BotAction.HoldTongue:
                    if (self.Tongue.IsBusy) break;
                    if (NavigateTo(o.point, o.tolerance, true) && o.tongueTarget != null)
                    {
                        self.FaceTowards(o.tongueTarget.AttachPoint);
                        self.Tongue.FireAt(o.tongueTarget);
                    }
                    break;
                case BotAction.Jump:
                    if (NavigateTo(o.point, o.tolerance, true) && self.Motor.IsGrounded) StartJump(o.landing);
                    break;
                case BotAction.Swing:
                    if (!self.Motor.IsGrounded) { input.Move = self.Motor.SteerTowards(o.landing); break; }
                    if (self.Tongue.IsBusy || o.anchors == null || o.anchors.Length == 0) break;
                    if (NavigateTo(o.point, o.tolerance, true))
                    {
                        self.FaceTowards(o.anchors[0].AttachPoint);
                        if (!self.Tongue.FireAt(o.anchors[0])) input.Move = MoveInput(o.anchors[0].AttachPoint, 0.4f);
                    }
                    break;
                case BotAction.Board:
                    if (!NavigateTo(o.point, o.tolerance, true)) break;
                    if (o.tongueTarget is IBoardable line && line.TryBoard(self)) break;
                    input.Jump = Pulse;
                    break;
                case BotAction.ReleaseTongue:
                    input.Tongue = Pulse;
                    break;
            }
        }

        /// <summary>Vrai une image sur deux : un bot « appuie » plusieurs fois au lieu de garder le bouton enfoncé.</summary>
        static bool Pulse => (Time.frameCount & 1) == 0;

        void StartJump(Vector3 landing)
        {
            self.FaceTowards(landing);
            input.Jump = true;
            input.Move = MoveInput(landing, 1f);
            airborneJump = true;
            jumpLanding = landing;
        }

        void SwingLogic()
        {
            var o = Zone ? Zone.GetOrder(self) : default;
            var anchor = self.Tongue.Target as TongueAnchor;
            if (anchor == null || o.anchors == null) return;
            int i = System.Array.IndexOf(o.anchors, anchor);
            Vector3 dir = anchor.SwingDirection;
            Vector3 v = self.Tongue.SwingVelocity;
            float along = Vector3.Dot(self.Center - anchor.AttachPoint, dir);
            input.Move = CharacterMotor.WorldToInput(dir);
            Status = $"balancement {i + 1}/{o.anchors.Length}";
            if (i >= 0 && i < o.anchors.Length - 1)
            {
                var next = o.anchors[i + 1];
                if (along > 0.4f && Vector3.Dot(v, dir) > 0f && self.Tongue.InRange(next)) self.Tongue.FireAt(next);
            }
            else if (along > 0.9f && Vector3.Dot(v, dir) > 0f)
            {
                input.Jump = true;
                airborneJump = true;
                jumpLanding = o.landing;
            }
        }

        // ------------------------------------------------------------------ réflexes

        bool TryRescue()
        {
            foreach (var ally in ChameleonCharacter.All)
            {
                if (ally == self || !ally.NeedsRescue || ally.StateTime < 0.4f || !IsBestRescuer(ally)) continue;
                if (self.Tongue.InRange(ally) && self.Tongue.HasLineOfSight(ally))
                {
                    Status = "sauvetage de " + ally.DisplayName;
                    self.FaceTowards(ally.Center);
                    if (!self.Tongue.IsBusy) self.Tongue.FireAt(ally);
                    return true;
                }
                if (Vector3.Distance(self.Feet, ally.Feet) < self.Stats.tongueRange + 10f)
                {
                    Status = "court sauver " + ally.DisplayName;
                    Vector3 spot = ally.Feet;
                    if (NavMesh.SamplePosition(ally.Feet, out var hit, 5f, NavMesh.AllAreas)) spot = hit.position;
                    NavigateTo(spot, 1.5f, false);
                    return true;
                }
            }
            return false;
        }

        bool IsBestRescuer(ChameleonCharacter ally)
        {
            float mine = Vector3.Distance(self.Mouth, ally.Center);
            foreach (var c in ChameleonCharacter.All)
            {
                if (c == self || c == ally || c.State != CharacterState.Normal || c.IsRespawning) continue;
                float d = Vector3.Distance(c.Mouth, ally.Center);
                if (c.IsHuman && d <= c.Stats.tongueRange) return false;     // un humain à portée : on le laisse agir
                if (!c.IsHuman && d < mine - 0.01f) return false;
            }
            return true;
        }

        void PowerReflexes()
        {
            var p = self.Power;
            if (!p.IsReady) return;
            switch (self.Id)
            {
                case CharacterId.Calea:
                    foreach (var d in Registry<IDanger>.All)
                        if (d != null && d.IsDangerActive && Vector3.Distance(d.DangerPosition, self.Center) < p.Settings.range * 0.9f)
                        { input.Power = true; Status = "anticipe"; return; }
                    break;
                case CharacterId.Caleon:
                    foreach (var c in ChameleonCharacter.All)
                    {
                        if (c.IsRespawning || Vector3.Distance(c.Center, self.Center) > p.Settings.range) continue;
                        foreach (var d in Registry<IDanger>.All)
                            if (d != null && d.IsDangerActive && d.Threatens(c.Center, 1.2f)) { input.Power = true; Status = "protège " + c.DisplayName; return; }
                    }
                    break;
                case CharacterId.Caleane:
                    if (Zone && Zone.WantsReveal)
                        foreach (var r in Registry<IRevealable>.All)
                            if (r != null && r.IsRevealRelevant && Vector3.Distance(r.RevealPosition, self.Center) < p.Settings.range)
                            { input.Power = true; Status = "révèle"; return; }
                    break;
            }
        }

        // ------------------------------------------------------------------ navigation

        /// <summary>Se dirige vers un point ; retourne vrai une fois arrivé.</summary>
        public bool NavigateTo(Vector3 target, float tolerance, bool direct)
        {
            Vector3 pos = self.Feet;
            float dist = Flat(target - pos);
            if (dist <= tolerance) return true;
            Vector3 steer = target;
            if (!direct)
            {
                if (Time.time >= repathAt || (target - pathGoal).sqrMagnitude > 0.5f) Repath(pos, target);
                while (corner < corners.Length - 1 && Flat(corners[corner] - pos) < 0.45f) corner++;
                if (corner < corners.Length) steer = corners[corner];
            }
            Vector3 dir = steer - pos;
            dir.y = 0f;
            Vector3 wish = dir.normalized * Mathf.Clamp(dist / 1.2f, 0.3f, 1f);
            if (!direct && !SafeAhead(wish)) wish = Vector3.zero;
            input.Move = CharacterMotor.WorldToInput(wish);
            DetectStuck(pos, wish);
            return false;
        }

        Vector2 MoveInput(Vector3 target, float speed)
        {
            Vector3 d = target - self.Feet;
            d.y = 0f;
            return CharacterMotor.WorldToInput(d.normalized * speed);
        }

        void Repath(Vector3 from, Vector3 to)
        {
            repathAt = Time.time + 0.6f;
            pathGoal = to;
            corner = 0;
            if (NavMesh.SamplePosition(from, out var a, 2.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(to, out var b, 3f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.corners.Length > 0)
            {
                corners = path.corners;
                corner = corners.Length > 1 ? 1 : 0;
                if (Flat(corners[corners.Length - 1] - to) > 0.5f) corners = Append(corners, to);
            }
            else corners = new[] { to };
        }

        static Vector3[] Append(Vector3[] a, Vector3 p)
        {
            var r = new Vector3[a.Length + 1];
            a.CopyTo(r, 0);
            r[a.Length] = p;
            return r;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>Refuse un pas vers le vide, vers l'eau ou sur un nénuphar-piège.</summary>
        bool SafeAhead(Vector3 wish)
        {
            if (wish.sqrMagnitude < 0.01f) return true;
            Vector3 probe = self.Feet + wish.normalized * 0.7f + Vector3.up * 0.6f;
            if (!Physics.Raycast(probe, Vector3.down, out var hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.point.y < self.Feet.y - 1.6f) return false;
            if (hit.collider.GetComponentInParent<UnsafeGround>()) return false;   // nénuphars, rochers : seulement par un saut décidé
            foreach (var w in Registry<WaterVolume>.All)
                if (w && w.Contains(hit.point) && hit.point.y < w.surfaceY) return false;
            return true;
        }

        void DetectStuck(Vector3 pos, Vector3 wish)
        {
            if (wish.sqrMagnitude < 0.01f || (pos - lastPosition).sqrMagnitude > 0.04f)
            {
                lastPosition = pos;
                lastProgressTime = Time.time;
                return;
            }
            if (Time.time - lastProgressTime > 1.2f && self.Motor.IsGrounded)
            {
                input.Jump = true;                 // petit saut pour se dégager d'une marche
                repathAt = 0f;
                lastProgressTime = Time.time;
            }
        }
    }
}
