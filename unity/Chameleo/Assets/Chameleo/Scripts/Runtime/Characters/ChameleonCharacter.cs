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
        public ChameleonCharacter guardian;
        public int hits;
        public float until;
        public readonly List<ChameleonCharacter> members = new List<ChameleonCharacter>();
        public bool Active => hits > 0 && Time.time < until;
        public event Action Ended;

        public void End()
        {
            if (hits < 0) return;
            hits = -1;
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
    public class ChameleonCharacter : MonoBehaviour, ITongueTarget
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
        public bool IsHuman => HumanInput != null && HumanInput.IsActive;
        public ControllerKind ActiveKind => IsHuman ? HumanInput.Kind : ControllerKind.Bot;
        public CharacterInputFrame CurrentInput { get; private set; }
        public bool InputLocked { get; set; }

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
        public bool NeedsRescue => State == CharacterState.InWater || State == CharacterState.Stunned;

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
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;
            Motor = GetOrAdd<CharacterMotor>();
            Motor.Init(this);
            Tongue = GetOrAdd<TongueAbility>();
            Tongue.Init(this);
            Camouflage = GetOrAdd<CamouflageAbility>();
            Camouflage.Init(this);
            Power = AddPower(def.power.type);
            Power.Init(this, def.power);
            Visual = GetOrAdd<CharacterVisual>();
            Visual.Init(this);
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
        }

        void OnDisable()
        {
            All.Remove(this);
            Registry<ITongueTarget>.Remove(this);
        }

        void Update()
        {
            if (definition == null || Motor == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (!IsHuman) Bot.Think(dt);
            var frame = InputLocked ? default : (IsHuman ? HumanInput.Read() : BotInput.Read());
            CurrentInput = frame;
            Camouflage.Tick(frame.camouflageHeld && State == CharacterState.Normal, dt);
            Power.Tick(dt);
            if (frame.powerPressed && State == CharacterState.Normal) Power.TryActivate();
            Tongue.Tick(frame, dt);
            if (State == CharacterState.Normal) Motor.Tick(frame.move, frame.jumpPressed, dt);
            else Motor.RefreshGround();
            if (shield != null && !shield.Active) shield.End();
            if (transform.position.y < KillHeight && !IsRespawning) FallAndRespawn("chute");
            Visual.Tick(dt);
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
            if (shield != pool) return;
            shield = null;
            Visual.SetShieldVisible(false);
        }

        /// <summary>Retourne vrai si le coup a porté (faux s'il a été absorbé par le bouclier).</summary>
        public bool ReceiveHit(HitInfo hit)
        {
            if (IsRespawning) return false;
            if (IsShielded)
            {
                var pool = shield;
                pool.hits--;
                GameEvents.RaiseShieldAbsorbed(this, pool.guardian);
                AffectionGauge.Add(pool.guardian != this ? 10f : 4f, pool.guardian);
                FxFactory.Burst(FxKind.ShieldPop, Center, Definition.color);
                AudioManager.Play(Sfx.ShieldBlock, Center);
                if (pool.hits <= 0) pool.End();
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

        public void FallAndRespawn(string reason, float delay = 1.1f)
        {
            if (IsRespawning || !isActiveAndEnabled) return;
            StartCoroutine(RespawnRoutine(reason, delay));
        }

        IEnumerator RespawnRoutine(string reason, float delay)
        {
            IsRespawning = true;
            Tongue.Cancel();
            ForceState(CharacterState.Scripted, this);
            GameEvents.RaiseFell(this);
            Visual.PlayFall();
            yield return new WaitForSeconds(delay);
            var pose = CheckpointProvider?.Invoke(this) ?? new Pose(Motor.LastSafePosition, transform.rotation);
            Teleport(pose.position, pose.rotation);
            IsRespawning = false;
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
