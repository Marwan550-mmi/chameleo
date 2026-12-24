using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>États exclusifs du corps : un seul système contrôle le déplacement à la fois.</summary>
    public enum CharacterState { Normal, InWater, BeingPulled, Swinging, Ziplining, Rooted, Scripted, Stunned }

    /// <summary>Le système qui a pris le contrôle du personnage est prévenu quand un autre le lui retire.</summary>
    public interface IStateOwner
    {
        void OnStateInterrupted(ChameleonCharacter character);
    }

    public struct HitInfo
    {
        public Vector3 origin;
        public string source;
        public bool sendToCheckpoint;
        public float knockback;
    }

    /// <summary>Bouclier partagé : un coup absorbé au total pour Caléon et le frère ou la sœur protégé.</summary>
    public class ShieldPool
    {
        /// <summary>Dômes actifs (les projectiles s'y écrasent avant d'atteindre un caméléon).</summary>
        public static readonly List<ShieldPool> Live = new List<ShieldPool>();
        /// <summary>Nombre de dômes réellement actifs (les dômes expirés ou orphelins sont retirés de la liste).</summary>
        public static int LiveCount { get { Live.RemoveAll(p => p == null || !p.Active || !p.guardian); return Live.Count; } }

        public ChameleonCharacter guardian;
        public int hits;
        public int capacity = 1;
        public float until;
        /// <summary>Rayon du dôme autour du gardien (m) ; 0 = bulle personnelle sans dôme.</summary>
        public float radius;
        public readonly List<ChameleonCharacter> members = new List<ChameleonCharacter>();
        public bool Active => hits > 0 && Time.time < until;
        /// <summary>Part des coups encore absorbables (1 = intact) : le dôme se fissure en dessous.</summary>
        public float Integrity => capacity > 0 ? Mathf.Clamp01((float)Mathf.Max(0, hits) / capacity) : 0f;
        public Vector3 Center => guardian ? guardian.Feet + Vector3.up * 0.2f : Vector3.zero;
        public event Action Ended;
        /// <summary>Coup encaissé (point d'impact sur le dôme ou sur un protégé).</summary>
        public event Action<Vector3> Absorbed;

        public void Open()
        {
            if (radius > 0f && !Live.Contains(this)) Live.Add(this);
        }

        /// <summary>Vrai si le point est sous le dôme (demi-sphère posée au sol autour du gardien, un peu aplatie).</summary>
        public bool Covers(Vector3 point)
        {
            if (!Active || radius <= 0f || !guardian) return false;
            Vector3 d = point - guardian.Feet;
            if (d.y < -1f) return false;
            d.y *= 0.8f;
            return d.magnitude <= radius;
        }

        /// <summary>Encaisse un coup : le dôme ondule, se fissure, et cède au dernier coup.</summary>
        public void Absorb(Vector3 point)
        {
            if (!Active) return;
            hits--;
            Absorbed?.Invoke(point);
            if (hits <= 0) End();
        }

        public void End()
        {
            if (hits < 0) return;
            hits = -1;
            Live.Remove(this);
            foreach (var m in members.ToArray()) if (m) m.ClearShield(this);
            Ended?.Invoke();
        }
    }

    /// <summary>
    /// Classe commune des quatre caméléons. Elle lit la source de commandes active (humain ou bot) et distribue
    /// l'image de commandes aux capacités communes (déplacement, saut, langue, camouflage) et au pouvoir spécial.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class ChameleonCharacter : MonoBehaviour, ITongueTarget, IForceInteractable
    {
        public static readonly List<ChameleonCharacter> All = new List<ChameleonCharacter>();

        /// <summary>Point de réapparition fourni par le niveau (point de contrôle du palier en cours).</summary>
        public static Func<ChameleonCharacter, Pose?> CheckpointProvider;

        [SerializeField] CharacterDefinition definition;
        [SerializeField] CharacterStats stats;

        public CharacterDefinition Definition => definition;
        public CharacterStats Stats => stats;
        public CharacterId Id => definition != null ? definition.id : CharacterId.Caleo;
        public string DisplayName => definition != null ? definition.displayName : name;

        public CharacterMotor Motor { get; private set; }
        public TongueAbility Tongue { get; private set; }
        public CamouflageAbility Camouflage { get; private set; }
        public PowerAbility Power { get; private set; }
        public CharacterVisual Visual { get; private set; }
        public BotBrain Bot { get; private set; }

        public ICharacterInputSource HumanInput { get; private set; }
        public ProgrammableInputSource BotInput { get; } = new ProgrammableInputSource(ControllerKind.Bot);
        public bool IsHuman => HumanInput != null && HumanInput.IsActive && !IsAutoPiloted;
        /// <summary>Joueur sans réaction pendant que les autres l'attendent à la sortie : un bot le relaie jusqu'à sa prochaine commande.</summary>
        public bool IsAutoPiloted { get; private set; }
        float lastInputAt = -1f;
        /// <summary>Secondes depuis la dernière commande du joueur.</summary>
        public float IdleTime => lastInputAt < 0f ? 0f : Time.time - lastInputAt;
        /// <summary>Vient de réapparaître et n'a pas encore rejoint le groupe : il ne retient personne (caméra, limite du cadre).</summary>
        public bool IsCatchingUp { get; set; }
        /// <summary>Où il réapparaîtra si tout va bien ; la caméra garde ce point pendant la chute.</summary>
        public Vector3 FallSpot { get; private set; }
        public SafeTrail Trail { get; } = new SafeTrail();
        StuckRescue stuck;
        public ControllerKind ActiveKind => IsHuman ? HumanInput.Kind : ControllerKind.Bot;
        public CharacterInputFrame CurrentInput { get; private set; }
        public bool InputLocked { get; set; }
        /// <summary>Saut retenu par une épreuve (le lotus de la map 2) : il marche et utilise son pouvoir, mais ne saute pas.</summary>
        public bool JumpHeld { get; set; }
        /// <summary>Appui sur Saut pendant qu'il est retenu : l'épreuve répond par un petit effet, jamais par un message.</summary>
        public event Action JumpRefused;

        public CharacterState State { get; private set; } = CharacterState.Normal;
        public object StateOwner { get; private set; }
        public float StateTime => Time.time - stateSince;
        float stateSince;

        ShieldPool shield;
        public bool IsShielded => shield != null && shield.Active;
        public ShieldPool Shield => IsShielded ? shield : null;

        public bool IsCamouflaged => Camouflage != null && Camouflage.IsCamouflaged;
        public bool IsGroundedNormal => State == CharacterState.Normal && Motor.IsGrounded;
        public bool IsRespawning { get; private set; }

        public Vector3 Feet => transform.position;
        public Vector3 Center => transform.position + Vector3.up * 0.5f;
        public Vector3 Mouth => transform.position + Vector3.up * 0.72f + transform.forward * 0.3f;
        public Vector3 BubblePoint => transform.position + Vector3.up * 1.6f;

        public const float KillHeight = -40f;

        // ITongueTarget : un frère ou une sœur en danger peut être rattrapé à la langue.
        public Transform TargetTransform => transform;
        public Vector3 AttachPoint => Center;
        public TongueTargetKind TargetKind => TongueTargetKind.Ally;
        public bool CanBeTargetedBy(ChameleonCharacter other) => other != this && NeedsRescue;
        public bool NeedsRescue => State == CharacterState.InWater || State == CharacterState.Stunned || IsStranded;

        /// <summary>Isolé sur un appui précaire (nénuphar piège, pierre qui s'enfonce, feuille fragile) depuis un moment, sans avancer :
        /// les autres joueurs peuvent le tirer à la langue vers la terre ferme. Les sols ordinaires ne comptent pas, et un simple passage
        /// sur un nénuphar non plus (les énigmes qui demandent de s'y tenir restent intactes : les bots ne l'en arrachent jamais).</summary>
        public bool IsStranded => onUnsafe && Time.time - unsafeSince >= GameplayTuning.StrandedDelay && !PadsArePartOfPuzzle;

        static bool PadsArePartOfPuzzle
        {
            get
            {
                var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
                return zone && zone.WaitingOnUnsafeGroundExpected;
            }
        }

        /// <summary>Appel à l'aide (téléphones, HUD) : dans l'eau ou étourdi, ou joueur humain isolé.</summary>
        public bool WantsHelp => !IsRespawning && (State == CharacterState.InWater || State == CharacterState.Stunned || IsStranded && IsHuman);
        bool onUnsafe;
        float unsafeSince;
        Vector3 unsafeSpot;
        Collider strandedProbe;
        bool helpSignalled;
        float pushedUntil;

        void UpdateHelpState()
        {
            var g = State == CharacterState.Normal && Motor.IsGrounded ? Motor.GroundCollider : null;
            if (g != strandedProbe)
            {
                strandedProbe = g;
                bool unsafeGround = g && (g.GetComponentInParent<UnsafeGround>() || g.GetComponentInParent<Level01.SinkingPlatform>()
                                          || g.GetComponentInParent<Level02.LilyPadTrap>() || g.GetComponentInParent<Level04.FragileLeaf>());
                if (unsafeGround != onUnsafe || unsafeGround) { unsafeSince = Time.time; unsafeSpot = Feet; }
                onUnsafe = unsafeGround;
            }
            if (State != CharacterState.Normal) onUnsafe = false;
            else if (onUnsafe && (Feet - unsafeSpot).sqrMagnitude > 0.36f) { unsafeSince = Time.time; unsafeSpot = Feet; }   // il avance : pas isolé
            bool needs = WantsHelp;
            if (needs && !helpSignalled) GameEvents.RaiseNeedsHelp(this);
            helpSignalled = needs;
        }

        // ------------------------------------------------------------------ Caléo pousse un camarade (Force, au contact, volontaire)

        public bool IsForceAvailable => State == CharacterState.Normal && !IsRespawning && Time.time > pushedUntil;
        public Vector3 ClosestPoint(Vector3 from) => Motor != null && Motor.Controller ? Motor.Controller.ClosestPoint(from) : Center;

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (!by || by == this || by.Id != CharacterId.Caleo || !IsForceAvailable) return false;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : by.transform.forward;
            // arrivée sûre seulement (sol praticable, pas d'eau, pas de vide) : sinon une petite poussée sur place
            Vector3 land = Feet;
            foreach (float d in new[] { GameplayTuning.PushDistance, GameplayTuning.PushDistance * 0.6f, 0.8f })
                if (SafeLanding(Feet + direction * d, out land)                         // ni à travers un mur, un tronc ou une barrière
                    && BodyPath.Clear(Motor.Controller, BodyPath.Arc(Feet, land, GameplayTuning.PushHeight))) break;
                else land = Feet;
            StartCoroutine(PushedRoutine(land, by));
            return true;
        }

        bool SafeLanding(Vector3 p, out Vector3 land)
        {
            land = p;
            if (!Physics.Raycast(p + Vector3.up * 2.6f, Vector3.down, out var hit, 5f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.point.y < Feet.y - 1.2f || hit.point.y > Feet.y + GameplayTuning.PushHeight + 0.2f) return false;
            foreach (var w in Registry<WaterVolume>.All) if (w && w.Contains(hit.point) && hit.point.y < w.surfaceY) return false;
            if (hit.collider.GetComponentInParent<UnsafeGround>()) return false;
            if (HasNavMesh() && !UnityEngine.AI.NavMesh.SamplePosition(hit.point, out _, 0.7f, UnityEngine.AI.NavMesh.AllAreas)) return false;
            land = hit.point + Vector3.up * 0.05f;
            return true;
        }

        static int navCheckedScene = -1;
        static bool navPresent;

        /// <summary>La scène a-t-elle un NavMesh ? (sinon on ne peut pas exiger qu'une arrivée y soit reliée — scènes de test)</summary>
        static bool HasNavMesh()
        {
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scene != navCheckedScene)
            {
                navCheckedScene = scene;
                navPresent = UnityEngine.AI.NavMesh.CalculateTriangulation().vertices.Length > 0;
            }
            return navPresent;
        }

        IEnumerator PushedRoutine(Vector3 land, ChameleonCharacter by)
        {
            if (!TrySetState(CharacterState.Scripted, this)) yield break;
            pushedUntil = Time.time + GameplayTuning.PushAllyCooldown;
            Vector3 from = Feet;
            FaceTowards(land + (land - from));
            Visual.PlayOneShot("Jump", 0.5f);
            FxFactory.Burst(FxKind.Dust, from, new Color(0.85f, 0.7f, 0.5f), 0.8f);
            for (float t = 0f; t < GameplayTuning.PushDuration; t += Time.deltaTime)
            {
                float k = t / GameplayTuning.PushDuration;
                MoveExternal(Vector3.Lerp(from, land, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * GameplayTuning.PushHeight, false);
                yield return null;
            }
            MoveExternal(land, false);
            Motor.ResetMotion(land);
            ReleaseState(this);
            AudioManager.Play(Sfx.Land, land, 0.8f);
            GameEvents.RaiseAllyPushed(this, by);
        }

        /// <summary>
        /// Hauteur enjambée sans sauter (m). Ne pas l'augmenter : à 0,45, on traverse le pont-levis dressé et le socle bleu de la map 1 (essai
        /// du 24/12). Un ressaut d'herbe trop haut s'adoucit sur place par une rampe (Niveau02Builder.Ramps).
        /// </summary>
        public const float StepHeight = 0.35f;

        /// <summary>Monte les composants d'un personnage à partir de sa fiche (même code pour les quatre).</summary>
        public void Setup(CharacterDefinition def, CharacterStats commonStats)
        {
            definition = def;
            stats = commonStats;
            name = def.displayName;
            gameObject.layer = Layers.Character;
            var cc = GetComponent<CharacterController>();
            cc.height = 1f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.5f, 0f);
            cc.stepOffset = StepHeight;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;
            Motor = GetOrAdd<CharacterMotor>();
            Motor.Init(this);
            CoopGroup.Ensure();                                  // bousculade, laisse et retour au groupe
            Tongue = GetOrAdd<TongueAbility>();
            Tongue.Init(this);
            Camouflage = GetOrAdd<CamouflageAbility>();
            Camouflage.Init(this);
            Power = AddPower(def.power.type);
            Power.Init(this, def.power);
            Visual = GetOrAdd<CharacterVisual>();
            Visual.Init(this);
            GetOrAdd<Personality>().Init(this);                 // regards, réactions et fêtes (visuel seul, jamais le déplacement)
            Bot = GetOrAdd<BotBrain>();
            Bot.Init(this);
        }

        PowerAbility AddPower(PowerType type)
        {
            foreach (var p in GetComponents<PowerAbility>()) Destroy(p);
            switch (type)
            {
                case PowerType.Force: return gameObject.AddComponent<ForcePower>();
                case PowerType.Anticipation: return gameObject.AddComponent<AnticipationPower>();
                case PowerType.Bouclier: return gameObject.AddComponent<ShieldPower>();
                default: return gameObject.AddComponent<RevealPower>();
            }
        }

        T GetOrAdd<T>() where T : Component
        {
            var c = GetComponent<T>();
            return c ? c : gameObject.AddComponent<T>();
        }

        public void SetHumanInput(ICharacterInputSource source) => HumanInput = source;

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            Registry<ITongueTarget>.Add(this);
            Registry<IForceInteractable>.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
            Registry<ITongueTarget>.Remove(this);
            Registry<IForceInteractable>.Remove(this);
        }

        void Update()
        {
            if (definition == null || Motor == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool human = HumanInput != null && HumanInput.IsActive;
            var played = human ? HumanInput.Read() : default;                   // lu une seule fois par image (les appuis sont consommés)
            UpdateAutoPilot(human, played);
            if (!IsHuman) Bot.Think(dt);
            var frame = InputLocked ? default : (IsHuman ? played : BotInput.Read());
            if (InputLocked && human && played.jumpPressed) TrialTeaser.AskSkip();
            CurrentInput = frame;
            if (CoopGroup.ReturnAssist(this, frame.move, out var back)) frame.move = back;   // joueur immobile très loin : il rejoint le groupe
            Camouflage.Tick(frame.camouflageHeld && State == CharacterState.Normal, dt);
            Power.Tick(dt);
            if (frame.powerPressed && State == CharacterState.Normal) Power.TryActivate();
            Tongue.Tick(frame, dt);
            if (JumpHeld && frame.jumpPressed)
            {
                frame.jumpPressed = false;
                JumpRefused?.Invoke();
            }
            if (State == CharacterState.Normal) Motor.Tick(frame.move, frame.jumpPressed, dt);
            else Motor.RefreshGround();
            if (shield != null && !shield.Active) shield.End();
            UpdateHelpState();
            Trail.Record(this);
            if (transform.position.y < KillHeight && !IsRespawning) FallAndRespawn("chute");
            if ((stuck ??= new StuckRescue(this)).Tick()) FallAndRespawn("creux");
            Visual.Tick(dt);
        }

        void UpdateAutoPilot(bool human, CharacterInputFrame f)
        {
            bool touched = f.move.sqrMagnitude > 0.01f || f.jumpPressed || f.powerPressed || f.tonguePressed || f.camouflageHeld;
            if (!human || touched || lastInputAt < 0f) { lastInputAt = Time.time; IsAutoPiloted = false; return; }
            if (IsAutoPiloted || IdleTime < GameplayTuning.AutoPilotDelay) return;
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            if (!zone || zone.IsPastExit(this)) return;
            bool absent = IdleTime >= GameplayTuning.AutoPilotAbsentDelay;
            foreach (var c in All)
            {
                if (!c || c == this || !c.IsHuman) continue;
                // un autre joueur est déjà passé et l'attend, ou joue sans lui depuis longtemps (son pouvoir peut être indispensable)
                if (zone.IsPastExit(c) || absent && c.IdleTime < GameplayTuning.ActivePlayerIdle) { IsAutoPiloted = true; return; }
            }
        }

        // ------------------------------------------------------------------ états

        /// <summary>Prend le contrôle du corps. Refusé si un autre système le tient, sauf priorité supérieure.</summary>
        public bool TrySetState(CharacterState next, object owner)
        {
            if (IsRespawning) return false;
            if (State != CharacterState.Normal && StateOwner != owner && Priority(next) <= Priority(State)) return false;
            ForceState(next, owner);
            return true;
        }

        public void ForceState(CharacterState next, object owner)
        {
            var previousOwner = StateOwner;
            if (previousOwner != null && previousOwner != owner && previousOwner is IStateOwner so)
            {
                StateOwner = null;
                so.OnStateInterrupted(this);
            }
            if (next != CharacterState.Normal && Camouflage) Camouflage.ForceOff();
            State = next;
            StateOwner = next == CharacterState.Normal ? null : owner;
            stateSince = Time.time;
            if (next != CharacterState.Normal) Motor.Velocity = Vector3.zero;
        }

        public void ReleaseState(object owner)
        {
            if (StateOwner != owner && owner != null) return;
            State = CharacterState.Normal;
            StateOwner = null;
            stateSince = Time.time;
        }

        static int Priority(CharacterState s)
        {
            switch (s)
            {
                case CharacterState.Scripted: return 5;
                case CharacterState.BeingPulled: return 4;
                case CharacterState.Ziplining:
                case CharacterState.Swinging:
                case CharacterState.Rooted: return 3;
                case CharacterState.InWater: return 2;
                case CharacterState.Stunned: return 1;
                default: return 0;
            }
        }

        // ------------------------------------------------------------------ bouclier et coups

        public void ApplyShield(ShieldPool pool)
        {
            if (shield != null && shield != pool) shield.members.Remove(this);
            shield = pool;
            if (!pool.members.Contains(this)) pool.members.Add(this);
            Visual.SetShieldVisible(true);
        }

        public void ClearShield(ShieldPool pool)
        {
            pool?.members.Remove(this);
            if (shield != pool) return;
            shield = null;
            Visual.SetShieldVisible(false);
        }

        /// <summary>Retourne vrai si le coup a porté (faux s'il a été absorbé par le bouclier).</summary>
        public bool ReceiveHit(HitInfo hit)
        {
            if (IsRespawning || TrialTeaser.Holds(this)) return false;          // présentation d'une épreuve : il ne peut pas se défendre
            if (IsShielded)
            {
                var pool = shield;
                GameEvents.RaiseShieldAbsorbed(this, pool.guardian);
                AffectionGauge.Add(pool.guardian != this ? 10f : 4f, pool.guardian);
                FxFactory.Burst(FxKind.ShieldPop, Center, pool.guardian ? pool.guardian.Definition.color : Definition.color);
                AudioManager.Play(Sfx.ShieldBlock, Center);
                pool.Absorb(Center);
                return false;
            }
            Visual.Hurt();
            AudioManager.Play(Sfx.Hurt, Center);
            if (hit.sendToCheckpoint) FallAndRespawn(hit.source);
            else if (hit.knockback > 0f)
            {
                Vector3 away = transform.position - hit.origin;
                away.y = 0f;
                Motor.Velocity = away.normalized * hit.knockback + Vector3.up * 5f;
            }
            return true;
        }

        // ------------------------------------------------------------------ réapparition

        /// <summary>Cause de la dernière remise au point de contrôle (chute, vide, eau, blocage…), pour les journaux de test.</summary>
        public string LastFallReason { get; private set; } = "";

        public void FallAndRespawn(string reason, float delay = 1.1f)
        {
            if (IsRespawning || !isActiveAndEnabled) return;
            LastFallReason = reason ?? "";
            StartCoroutine(RespawnRoutine(reason, delay));
        }

        IEnumerator RespawnRoutine(string reason, float delay)
        {
            FallSpot = Motor.LastSafePosition;
            IsRespawning = true;
            Tongue.Cancel();
            ForceState(CharacterState.Scripted, this);
            GameEvents.RaiseFell(this);
            Visual.PlayFall();
            yield return new WaitForSeconds(delay);
            var pose = CheckpointProvider?.Invoke(this) ?? new Pose(Motor.LastSafePosition, transform.rotation);
            Teleport(pose.position, pose.rotation);
            IsRespawning = false;
            IsCatchingUp = true;
            ForceState(CharacterState.Normal, null);
            Visual.Appear();
            GameEvents.RaiseRespawned(this);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            var cc = Motor.Controller;
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
            Motor.ResetMotion(position);
            stuck?.Reset();
        }

        /// <summary>Déplacement imposé par un système (courant, langue, tyrolienne), avec ou sans collisions.</summary>
        public void MoveExternal(Vector3 target, bool collide)
        {
            if (collide) Motor.Controller.Move(target - transform.position);
            else
            {
                var cc = Motor.Controller;
                cc.enabled = false;
                transform.position = target;
                cc.enabled = true;
            }
        }

        public void FaceTowards(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        }

        public static ChameleonCharacter Find(CharacterId id)
        {
            foreach (var c in All) if (c.Id == id) return c;
            return null;
        }
    }
}
