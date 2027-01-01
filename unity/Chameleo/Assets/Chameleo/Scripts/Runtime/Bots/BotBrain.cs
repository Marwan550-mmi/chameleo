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
    public partial class BotBrain : MonoBehaviour
    {
        ChameleonCharacter self;
        ProgrammableInputSource input;
        NavMeshPath path;
        Vector3[] corners = new Vector3[0];
        int corner;
        Vector3 pathGoal;
        float repathAt, lastProgressTime;
        BotAction lastAction = BotAction.Idle;
        bool waitedBefore;
        Vector3 lastPosition;
        bool airborneJump;
        Vector3 jumpLanding;
        bool pathComplete = true;
        float sidestepUntil, nextCallout, lastStuckTime = -10f;
        int stuckCount;
        float progressAt, bestDist;
        Vector3 progressTarget;
        const float GiveUpAfter = 12f;
        public const string NoPathReason = "bloqué sans chemin";
        Vector3 arrivedPoint = new Vector3(float.NaN, 0f, 0f);
        float arrivedSince = -1f;
        const float SamePoint = 0.05f, PreciseAfter = 1.5f;

        /// <summary>Filet de sécurité : un bot « arrivé » (dans la tolérance) à qui le palier redonne le même objectif ne reste pas
        /// planté à quelques centimètres — après 1,5 s il finit l'approche avec précision (le palier attendait un point plus proche).</summary>
        float ApproachTolerance(BotOrder o)
        {
            bool same = (o.point - arrivedPoint).sqrMagnitude < SamePoint * SamePoint;
            if (!same) { arrivedSince = -1f; return o.tolerance; }
            if (arrivedSince < 0f) arrivedSince = Time.time;
            return Time.time - arrivedSince > PreciseAfter ? Mathf.Min(o.tolerance, 0.15f) : o.tolerance;
        }

        bool PreciseApproach(Vector3 point) => (point - arrivedPoint).sqrMagnitude < SamePoint * SamePoint && arrivedSince >= 0f && Time.time - arrivedSince > PreciseAfter && Close(point);
        public string NavDebug => $"chemin {(pathComplete ? "complet" : "partiel")}, {corners.Length} coins";
        Vector3 sidestep;
        const float FarAhead = 10f, WaitDistance = 4f, Personal = 0.8f, MaxAutoJump = 2.9f;

        public BotOrder CurrentOrder { get; private set; }
        public string Status { get; private set; } = "";
        /// <summary>Dernier saut décidé par le bot (raison et instant), pour les journaux : un saut inattendu s'explique.</summary>
        public string LastJump { get; private set; } = "";

        void NoteJump(string reason) => LastJump = $"{reason} à {Time.time:0.0} s";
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
            if (HelpWithSecret(out var help)) { CurrentOrder = help; Execute(help); return; }
            var order = Zone ? Zone.GetOrder(self) : BotOrder.Idle();
            if (!BotPacing.MayAct(self, order, out var why)) order = BotPacing.Accompany(self, why);   // le joueur humain découvre d'abord
            CurrentOrder = order;
            if (order.action == BotAction.MoveTo && order.note != "laisse chercher" && WaitForHuman()) return;
            Execute(order);
        }

        /// <summary>Cohésion : un bot trop en avance sur un joueur humain revient vers lui, l'attend et l'appelle
        /// (les ordres d'énigme — tenir, pousser, se balancer — ne sont jamais interrompus).</summary>
        bool WaitForHuman()
        {
            var z = Zone;
            if (!z || !z.exitPoint) return false;
            Vector3 exit = z.exitPoint.position;
            ChameleonCharacter lag = null;
            float lagD = 0f;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c.IsHuman || c.IsRespawning || z.HoldsForTheOthers(c)) continue;
                float d = Flat(exit - c.Feet);
                if (d > lagD) { lagD = d; lag = c; }
            }
            if (!lag || lagD - Flat(exit - self.Feet) < FarAhead) return false;
            float dist = Flat(lag.Feet - self.Feet);
            Vector3 meet = lag.Feet + (self.Feet - lag.Feet).normalized * WaitDistance;
            if (!z.IsPastExit(self) && dist > WaitDistance + 2f) NavigateTo(meet, 1f, false);
            else self.FaceTowards(lag.Center);
            CurrentOrder = BotOrder.Stay(meet, lag.Center, "attend " + lag.DisplayName);
            Status = CurrentOrder.note;
            if (Time.time > nextCallout && dist < 14f)
            {
                CaleaGuide.Say("attente:" + lag.Id, "Par ici : on t'attend !", GuideKind.Tip, lag, 30f);   // seule Caléa guide
                nextCallout = Time.time + Random.Range(7f, 11f);
            }
            return true;
        }

        /// <summary>
        /// Coup de main pour un éclat de couleur, seulement quand un joueur humain le demande par sa présence : il attend sur une
        /// fleur-plaque (le bot le plus proche vient sur l'autre) ou devant une gangue (Caléo, s'il est un bot, vient la briser).
        /// Sans joueur humain, les bots ignorent les secrets et suivent le parcours.
        /// </summary>
        bool HelpWithSecret(out BotOrder order)
        {
            order = default;
            foreach (var shard in ColorShard.All)
            {
                if (!shard || shard.IsTaken) continue;
                Vector3 at = shard.transform.position;
                if (shard.seal == ColorShard.Seal.TwinFlowers && !shard.IsRevealed)
                {
                    PressureFlower held = null, free = null;
                    foreach (var f in shard.flowers)
                    {
                        if (!f) continue;
                        if (f.IsPressed && f.Presser && f.Presser.IsHuman) held = f;
                        else if (!f.IsPressed) free = f;
                    }
                    if (!held || !free || NearestBot(free.transform.position, SecretReach) != self) continue;
                    order = BotOrder.MoveTo(free.transform.position, 0.35f, direct: Close(free.transform.position), note: "vient tenir la seconde fleur");
                    return true;
                }
                if (shard.IsSealed && self.Id == CharacterId.Caleo && Flat(self.Feet - at) < SecretReach)
                {
                    bool waiting = false;
                    foreach (var c in ChameleonCharacter.All) if (c && c.IsHuman && Flat(c.Feet - at) < 3f) waiting = true;
                    if (!waiting) continue;
                    Vector3 stand = at + (self.Feet - at).normalized * 1.3f;
                    stand.y = self.Feet.y;
                    order = BotOrder.Power(stand, at + Vector3.up * 1.1f, "brise la gangue");
                    return true;
                }
            }
            return false;
        }

        const float SecretReach = 22f;

        static ChameleonCharacter NearestBot(Vector3 p, float reach)
        {
            ChameleonCharacter best = null;
            float bestD = reach;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsHuman || c.Bot == null || c.IsRespawning) continue;
                float d = Flat(c.Feet - p);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>Deux bots qui attendent au même endroit : le second se décale (pas d'empilement).</summary>
        Vector3 Spread(Vector3 point)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (c == self || c.IsHuman || (int)c.Id >= (int)self.Id || c.Bot == null) continue;
                var o = c.Bot.CurrentOrder;
                if (o.action == BotAction.Stay && Flat(o.point - point) < 0.6f)
                    return point + Quaternion.Euler(0f, 90f * ((int)self.Id + 1), 0f) * Vector3.forward * 0.9f;
            }
            return point;
        }

        static PuzzleZone Zone => LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;

        /// <summary>Ligne droite seulement à l'approche du but (sinon le NavMesh contourne murs et troncs).</summary>
        bool Close(Vector3 point) => Flat(point - self.Feet) < 3f;

        // ------------------------------------------------------------------ ordres

        void Execute(BotOrder o)
        {
            waitedBefore = lastAction == BotAction.Stay || lastAction == BotAction.Idle;   // il attendait sur place juste avant
            lastAction = o.action;
            Status = o.note ?? o.action.ToString();
            input.Camouflage = o.camouflage || InSnakeSight();
            switch (o.action)
            {
                case BotAction.MoveTo:
                    if (NavigateTo(o.point, ApproachTolerance(o), o.direct || PreciseApproach(o.point))) arrivedPoint = o.point;
                    break;
                case BotAction.Stay:
                    Vector3 waitAt = WaitPoint(o);
                    if (RegroupingWith) Status = $"{Status} — se rapproche de {RegroupingWith.DisplayName}";
                    if (NavigateTo(Spread(waitAt), o.tolerance, o.direct) && o.lookAt != Vector3.zero) self.FaceTowards(o.lookAt);
                    break;
                case BotAction.Power:
                    if (NavigateTo(o.point, o.tolerance, Close(o.point)))
                    {
                        self.FaceTowards(o.lookAt);
                        input.Power = self.Power.IsReady && Pulse;      // appuis successifs, pas un bouton maintenu
                    }
                    break;
                case BotAction.Tongue:
                case BotAction.HoldTongue:
                    if (self.Tongue.IsBusy) break;
                    if (NavigateTo(o.point, o.tolerance, Close(o.point)) && o.tongueTarget != null)
                    {
                        self.FaceTowards(o.tongueTarget.AttachPoint);
                        self.Tongue.FireAt(o.tongueTarget);
                    }
                    break;
                case BotAction.Jump:
                    if (NavigateTo(o.point, o.tolerance, Close(o.point)) && self.Motor.IsGrounded) StartJump(o.landing);
                    break;
                case BotAction.Swing:
                    if (!self.Motor.IsGrounded) { input.Move = self.Motor.SteerTowards(o.landing); break; }
                    if (self.Tongue.IsBusy || o.anchors == null || o.anchors.Length == 0) break;
                    if (NavigateTo(o.point, o.tolerance, Close(o.point)))
                    {
                        self.FaceTowards(o.anchors[0].AttachPoint);
                        if (!self.Tongue.FireAt(o.anchors[0])) input.Move = MoveInput(o.anchors[0].AttachPoint, 0.4f);
                    }
                    break;
                case BotAction.Board:
                    if (!NavigateTo(o.point, o.tolerance, Close(o.point))) break;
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
            NoteJump($"saut vers {landing:F1} (ordre « {Status} »)");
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
                NoteJump("lâche la liane");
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
                // dans l'eau ou étourdi seulement : un frère posé sur un nénuphar y est peut-être pour l'énigme, un bot ne l'en arrache pas
                bool urgent = ally.State == CharacterState.InWater || ally.State == CharacterState.Stunned;
                if (ally == self || !urgent || ally.StateTime < 0.4f || WaterVolume.ReturnsAlone(ally) || !IsBestRescuer(ally)) continue;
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

        /// <summary>
        /// Un serpent visible pourrait me voir (cône élargi de son balayage, un peu plus loin) : camouflage réflexe, comme un joueur
        /// prudent. Un serpent caché ne compte pas tant que Caléa ou Caléane ne l'a pas montré.
        /// </summary>
        bool InSnakeSight()
        {
            foreach (var d in Registry<IDanger>.All)
            {
                if (!(d is Level02.SnakeSentinel s) || !s || !s.isActiveAndEnabled || !s.IsVisible || s.IsStunned) continue;
                if (s.warnsFirst)                                      // son terrain est connu : à l'abri, la jauge se recharge
                {
                    if (s.CouldReach(self.Feet, KeeperMargin)) return true;
                    continue;
                }
                Vector3 to = self.Center - s.transform.position;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > s.viewDistance + SnakeMargin) continue;
                float cone = (s.viewAngle + (s.patrol.Length > 0 ? 0f : s.sweepAngle)) * 0.5f + 15f;
                if (dist < 2f || Vector3.Angle(s.transform.forward, to) <= cone) return true;
            }
            return false;
        }

        const float SnakeMargin = 1.5f, KeeperMargin = 0.35f;

        void PowerReflexes()
        {
            var p = self.Power;
            if (!p.IsReady) return;
            switch (self.Id)
            {
                case CharacterId.Calea:
                    if (!(Zone && Zone.HoldsVigilance) && p is AnticipationPower sense && sense.WorthUsing()) { input.Power = true; Status = "anticipe"; return; }
                    break;
                case CharacterId.Caleon:
                    foreach (var c in ChameleonCharacter.All)
                    {
                        if (c.IsRespawning || c.IsShielded || c.IsCamouflaged || Vector3.Distance(c.Center, self.Center) > p.Settings.range) continue;   // déjà à l'abri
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
            if (dist <= tolerance) { progressAt = Time.time; bestDist = dist; refusedSince = -1f; skirting = false; NotStuck(pos); return true; }
            if (CameraFrameLimit.IsHeld(self))                                   // au bord du cadrage : il attend le groupe, ce n'est pas un blocage
            {
                progressAt = Time.time;          // (pas de remise à zéro du dégagement ici : retenu, un pas de côté peut encore le libérer)
                Status = "attend le groupe (bord de l'image)";
            }
            // progression = se rapprocher du but (un bot qui s'agite sur place ne progresse pas)
            if ((target - progressTarget).sqrMagnitude > 0.25f)
            {
                // nouveau but juste après une attente sur place : le premier pas n'est pas un blocage (le délai repart de zéro)
                if (waitedBefore) NotStuck(pos);
                progressTarget = target; bestDist = dist; progressAt = Time.time;
            }
            else if (dist < bestDist - 0.5f) { bestDist = dist; progressAt = Time.time; }
            else if (Time.time - progressAt > GiveUpAfter && (!pathComplete || refusedSince >= 0f) && self.Motor.IsGrounded)
            {
                // dernier recours : aucun chemin et aucune progression depuis 12 s → retour au point de contrôle (comme une chute)
                progressAt = Time.time;
                Status = "se replace au point de contrôle";
                self.FallAndRespawn(NoPathReason, 0.2f);
                return false;
            }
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
            if (direct && Time.time < sidestepUntil) wish = (wish + sidestep * 0.8f).normalized * wish.magnitude;
            if (!direct)
            {
                wish = Steer(wish);
                if (!SafeAhead(wish))
                {
                    if (TryAutoJump(wish, target)) return false;
                    if (refusedSince < 0f) refusedSince = Time.time;
                    // le chemin existe mais le pas suivant est refusé (arête, fente) : il longe le bord au lieu de rester figé
                    wish = pathComplete && Time.time - refusedSince > SkirtAfter ? Skirt(wish) : Vector3.zero;
                    skirting = wish != Vector3.zero;
                }
                else if (!skirting || Flat(target - pos) < bestDist) { refusedSince = -1f; skirting = false; }
            }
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
                pathComplete = path.status == NavMeshPathStatus.PathComplete;
                corner = corners.Length > 1 ? 1 : 0;
                if (Flat(corners[corners.Length - 1] - to) > 0.5f) corners = Append(corners, to);
            }
            else { corners = new[] { to }; pathComplete = false; }
        }

        /// <summary>Espacement : on s'écarte d'un frère trop proche, et d'un côté quand on reste bloqué.</summary>
        Vector3 Steer(Vector3 wish)
        {
            Vector3 push = Vector3.zero;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c == self || c.IsRespawning) continue;
                Vector3 d = self.Feet - c.Feet;
                d.y = 0f;
                float m = d.magnitude;
                if (m > 0.001f && m < Personal) push += d / m * (Personal - m);
            }
            if (Time.time < sidestepUntil) push += sidestep * 0.8f;
            Vector3 r = wish + push * 1.5f;
            return r.sqrMagnitude > 1f ? r.normalized : r;
        }

        /// <summary>Saut autonome : quand le NavMesh ne relie pas la destination (trou, marche), le bot cherche devant lui
        /// une réception sûre à portée de saut (≤ 2,7 m, ≤ +1,1 m) qui le rapproche du but, et saute.</summary>
        bool TryAutoJump(Vector3 wish, Vector3 target)
        {
            if (pathComplete || !self.Motor.IsGrounded || wish.sqrMagnitude < 0.01f) return false;
            Vector3 dir = wish.normalized;
            float here = Flat(target - self.Feet);
            for (float d = 1.4f; d <= MaxAutoJump; d += 0.3f)
            {
                Vector3 probe = self.Feet + dir * d + Vector3.up * 2f;
                if (!Physics.Raycast(probe, Vector3.down, out var hit, 4.6f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                float rise = hit.point.y - self.Feet.y;
                if (rise > 1.1f || rise < -2.5f || hit.collider.GetComponentInParent<UnsafeGround>()) continue;
                bool wet = false;
                foreach (var w in Registry<WaterVolume>.All) if (w && w.Contains(hit.point) && hit.point.y < w.surfaceY) wet = true;
                if (wet || Flat(target - hit.point) > here - 0.8f) continue;
                Status = "saute";
                StartJump(hit.point);
                return true;
            }
            return false;
        }

        static Vector3[] Append(Vector3[] a, Vector3 p)
        {
            var r = new Vector3[a.Length + 1];
            a.CopyTo(r, 0);
            r[a.Length] = p;
            return r;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        const float SkirtAfter = 0.8f;
        float refusedSince = -1f;
        bool skirting;

        /// <summary>Direction sûre la plus proche de celle voulue (de plus en plus écartée, jusqu'au pas en arrière).</summary>
        Vector3 Skirt(Vector3 wish)
        {
            float hand = ((int)(Time.time / 2f) + (int)self.Id) % 2 == 0 ? 1f : -1f;             // change de côté toutes les 2 s s'il n'avance pas
            foreach (float angle in new[] { 35f, 60f, 85f, 110f, 150f })
                foreach (float side in new[] { hand, -hand })
                {
                    Vector3 turned = Quaternion.Euler(0f, angle * side, 0f) * wish;
                    if (SafeAhead(turned)) return turned * 0.7f;
                }
            return Vector3.zero;
        }

        /// <summary>Refuse un pas vers le vide, vers l'eau ou sur un nénuphar-piège.</summary>
        bool SafeAhead(Vector3 wish)
        {
            if (wish.sqrMagnitude < 0.01f) return true;
            Vector3 ahead = wish.normalized;
            RaycastHit hit = default;
            bool found = false;
            foreach (float d in new[] { 0.7f, 0.55f, 0.85f })      // une fente de quelques centimètres entre deux blocs n'est pas un vide
            {
                if (Physics.Raycast(self.Feet + ahead * d + Vector3.up * 0.6f, Vector3.down, out hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) { found = true; break; }
            }
            if (!found) return false;
            if (hit.point.y < self.Feet.y - 1.6f) return false;
            return !Treacherous(hit);
        }

        /// <summary>Appui à éviter en marchant : nénuphars, rochers (seulement par un saut décidé), fond sous l'eau.</summary>
        static bool Treacherous(RaycastHit hit)
        {
            if (hit.collider.GetComponentInParent<UnsafeGround>()) return true;
            foreach (var w in Registry<WaterVolume>.All)
                if (w && w.Contains(hit.point) && hit.point.y < w.surfaceY) return true;
            return false;
        }

        /// <summary>
        /// Arrivé : immobile mais pas bloqué, le délai avant un dégagement repart de zéro. Sans cela, au premier pas après une attente,
        /// le bot se croyait bloqué depuis son arrivée et sautait aussitôt — au bord d'un ravin, dedans.
        /// </summary>
        void NotStuck(Vector3 pos)
        {
            lastPosition = pos;
            lastProgressTime = Time.time;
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
                stuckCount = Time.time - lastStuckTime < 4f ? stuckCount + 1 : 0;
                lastStuckTime = Time.time;
                // jamais de saut de dégagement pour un bot qui ne fait qu'accompagner le joueur (« laisse chercher »), ni pour un bot
                // retenu par le bord de l'image : ce n'est pas un obstacle, un saut ne le libère pas et, au bord d'un ravin, l'y jette
                // (test M1_Palier6_apres_une_longue_attente…) ; il contourne seulement
                bool mayJump = CurrentOrder.note != "laisse chercher" && !CameraFrameLimit.IsHeld(self);
                if (stuckCount % 2 == 1 || !mayJump)   // un blocage sur deux : on contourne par le côté
                {
                    sidestep = Vector3.Cross(Vector3.up, wish.normalized) * (Random.value < 0.5f ? 1f : -1f);
                    sidestepUntil = Time.time + 0.7f;
                }
                else { input.Jump = true; NoteJump($"dégagement (bloqué, envie {wish:F1}, ordre « {Status} »)"); }   // sinon : petit saut pour se dégager d'une marche
                repathAt = 0f;
                lastProgressTime = Time.time;
            }
        }
    }
}
