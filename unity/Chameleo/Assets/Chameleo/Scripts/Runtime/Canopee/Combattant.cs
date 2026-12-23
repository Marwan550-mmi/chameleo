using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Le caméléon arc-en-ciel mené par quatre joueurs. Les manettes ne changent pas : le joystick de chacun le pousse (moyenne des
    /// joysticks utilisés), n'importe qui le fait sauter, et chacun garde le pouvoir de sa couleur. Les quatre lueurs qui l'entourent
    /// sont sa cohésion : un coup en éteint une. Les bots donnent leur couleur quand il le faut, et ne le déplacent que si personne ne le fait.
    /// </summary>
    public class Combattant : MonoBehaviour
    {
        public struct Menace { public Vector3 at; public float radius; }

        const float Speed = 8.2f, Accel = 34f, TurnRate = 9f, JumpSpeed = 13f, Gravity = 30f, Bound = 14.2f, Invulnerable = 1.7f, KnockSpeed = 11f,
                    PunchTime = 0.45f, PunchGap = 0.8f, DomeTime = 2.5f, DomeGap = 4.2f, SightTime = 6f, SightGap = 8f, LickGap = 0.6f,
                    BotDelay = 0.55f, IdleBeforeHelp = 6f, DeadStick = 0.15f, Margin = 1.9f, AirborneAt = 0.9f, JumpLead = 0.28f;
        public const float LickReach = 8f;

        public Vector3 Position => body.transform.position;
        public Vector3 Heart => Position + Vector3.up * body.Height * 0.5f;
        public bool Airborne => height > AirborneAt;
        public bool Domed => Time.time < domeUntil;
        public bool Vigilant => Time.time < sightUntil;
        public bool Revealing => Time.time < revealUntil;
        public int Spirits { get; private set; } = 4;
        public bool Down => Spirits <= 0;
        public bool Playing { get; set; }
        /// <summary>Couleur attendue en ce moment : sa lueur grandit, et un bot de cette couleur répond.</summary>
        public CharacterId? Wanted { get; private set; }
        /// <summary>Tête à frapper, vers laquelle les bots se dirigent.</summary>
        public Vector3? Prey { get; set; }
        public float PunchReach { get; set; } = 5.2f;
        /// <summary>Instant où il faut être en l'air (balayage de la queue).</summary>
        public float JumpAt { get; set; } = -1f;
        public readonly List<Menace> Threats = new List<Menace>();
        public event Action Punched;
        public event Action<CharacterId> Called;
        public event Action<Vector3> Licked;

        RainbowChameleon body;
        FusionCinematic fusion;
        List<ChameleonCharacter> party;
        Vector3 center, velocity, knock;
        float height, fall, domeUntil = -1f, domeReady, sightUntil = -1f, sightReady, revealUntil = -1f, revealReady, punchUntil = -1f, punchReady,
              safeUntil = -1f, wantedSince, idleSince, lickReady;
        Renderer dome;
        string clip = "";

        public void Init(FusionCinematic cinematic, List<ChameleonCharacter> characters, Vector3 arena)
        {
            fusion = cinematic;
            body = cinematic.creature;
            party = characters;
            center = arena;
            dome = fusion.Fx.Glow("Dome_Caleon", PrimitiveType.Sphere, Cue.Caleon, 0.12f, 1.6f, 0f);
            dome.transform.localScale = Vector3.zero;
            foreach (var c in party) c.InputLocked = false;                    // toujours « Scripted » : leur corps ne bouge pas, leurs manettes sont lues ici
            idleSince = Time.time;
        }

        public void Want(CharacterId? id)
        {
            if (Wanted == id) return;
            Wanted = id;
            wantedSince = Time.time;
            if (id == null) return;
            var c = ChameleonCharacter.Find(id.Value);
            if (c) PhoneFeedback.Send(c, PhoneFeedback.Strength.Light, "");
        }

        public void Restore(int count)
        {
            Spirits = Mathf.Clamp(Spirits + count, 0, 4);
            safeUntil = Time.time + Invulnerable;
        }

        /// <summary>Un coup reçu : une lueur s'éteint. Faux si le dôme ou le répit l'a protégé.</summary>
        public bool Hurt(Vector3 from)
        {
            if (!Playing || Domed || Time.time < safeUntil || Down) return false;
            Spirits--;
            safeUntil = Time.time + Invulnerable;
            Vector3 d = Position - from;
            d.y = 0f;
            knock = (d.sqrMagnitude > 0.05f ? d.normalized : Vector3.back) * KnockSpeed;
            AudioManager.Play(Sfx.Hurt, Position);
            FxFactory.Burst(FxKind.Sparkle, Heart, Cue.Of((CharacterId)Spirits), 2.4f);
            Cue.Buzz(PhoneFeedback.Strength.Strong, PhoneFeedback.Danger);
            return true;
        }

        void Update()
        {
            if (!body) return;
            float dt = Time.deltaTime;
            Read(out Vector3 wish, out bool jump);
            Move(wish, jump, dt);
            for (int i = 0; i < 4; i++)
            {
                bool lit = i < Spirits, wanted = Wanted.HasValue && (int)Wanted.Value == i;
                fusion.SpiritGlow[i] = wanted ? 1.5f + 0.7f * Cue.Breath(9f) : lit ? 1f : 0.18f;
            }
            dome.transform.position = Heart;
            dome.transform.localScale = Vector3.Lerp(dome.transform.localScale, Vector3.one * (Domed ? body.Height * 1.9f : 0f), 1f - Mathf.Exp(-16f * dt));
            FusionFx.SetGlow(dome, Cue.Caleon, 0.1f, 1.7f, 0f);
        }

        void LateUpdate()
        {
            if (!body || party == null) return;
            foreach (var c in party) if (c) c.MoveExternal(Position + Vector3.up * 0.3f, false);
        }

        // ------------------------------------------------------------------ manettes et bots

        void Read(out Vector3 wish, out bool jump)
        {
            Vector2 sum = Vector2.zero;
            int sticks = 0;
            jump = false;
            wish = Vector3.zero;
            if (!Playing) return;
            foreach (var c in party)
            {
                if (!c) continue;
                if (!c.IsHuman) { BotPower(c); continue; }
                var f = c.CurrentInput;
                if (f.move.sqrMagnitude > DeadStick * DeadStick) { sum += f.move; sticks++; }
                jump |= f.jumpPressed;
                if (f.powerPressed) Use(c.Id);
                if (f.tonguePressed) Lick();
            }
            if (sticks > 0) wish = CharacterMotor.InputToWorld(Vector2.ClampMagnitude(sum / sticks, 1f));
            if (sticks > 0 || jump) idleSince = Time.time;
            if (party.Exists(c => c && c.IsHuman) && Time.time - idleSince < IdleBeforeHelp) return;
            wish = BotWish();
            jump |= JumpAt > 0f && Time.time > JumpAt - JumpLead && Time.time < JumpAt;
        }

        void BotPower(ChameleonCharacter c)
        {
            if (Wanted != c.Id || Time.time - wantedSince < BotDelay) return;
            if (c.Id == CharacterId.Caleo && Prey.HasValue && Cue.Flat(Position, Prey.Value) > PunchReach - 0.4f) return;
            Use(c.Id);
        }

        Vector3 BotWish()
        {
            Vector3 p = Position, flee = Vector3.zero;
            foreach (var t in Threats)
            {
                Vector3 d = p - t.at;
                d.y = 0f;
                float room = t.radius + Margin - d.magnitude;
                if (room <= 0f) continue;
                Vector3 inward = (center - p) * 0.06f;                          // jamais acculé au rebord
                flee += ((d.sqrMagnitude > 0.05f ? d.normalized : Vector3.right) + new Vector3(inward.x, 0f, inward.z)) * (0.6f + room);
            }
            if (flee.sqrMagnitude > 0.01f) return Vector3.ClampMagnitude(flee * 2f, 1f);
            Vector3 to = (Prey ?? center + new Vector3(0f, 0f, -4.5f)) - p;
            to.y = 0f;
            return to.magnitude < (Prey.HasValue ? PunchReach - 1.2f : 0.8f) ? Vector3.zero : Vector3.ClampMagnitude(to, 1f);
        }

        void Use(CharacterId id)
        {
            float now = Time.time;
            Vector3 floor = Position + Vector3.up * 0.2f;
            switch (id)
            {
                case CharacterId.Caleo:
                    if (now < punchReady) return;
                    punchReady = now + PunchGap;
                    punchUntil = now + PunchTime;
                    Play("magic_spin", 0.05f, true);
                    AudioManager.Play(Sfx.Force, floor);
                    FxFactory.Pulse(floor, PunchReach, Cue.Caleo);
                    Punched?.Invoke();
                    break;
                case CharacterId.Calea:
                    if (now < sightReady) return;
                    sightReady = now + SightGap;
                    sightUntil = now + SightTime;
                    AudioManager.Play(Sfx.Anticipate, floor);
                    FxFactory.Pulse(floor, 12f, Cue.Calea);
                    break;
                case CharacterId.Caleon:
                    if (now < domeReady) return;
                    domeReady = now + DomeGap;
                    domeUntil = now + DomeTime;
                    AudioManager.Play(Sfx.ShieldUp, floor);
                    break;
                default:
                    if (now < revealReady) return;
                    revealReady = now + SightGap;
                    revealUntil = now + SightTime;
                    AudioManager.Play(Sfx.Reveal, floor);
                    FxFactory.Pulse(floor, 16f, Cue.Caleane);
                    break;
            }
            Called?.Invoke(id);
        }

        /// <summary>Coup de pouce après plusieurs échecs : le dôme s'ouvre seul.</summary>
        public void HelpDome()
        {
            domeReady = 0f;
            Use(CharacterId.Caleon);
        }

        void Lick()
        {
            if (Time.time < lickReady) return;
            lickReady = Time.time + LickGap;
            AudioManager.Play(Sfx.TongueOut, Position);
            Licked?.Invoke(Position);
        }

        // ------------------------------------------------------------------ corps

        void Move(Vector3 wish, bool jump, float dt)
        {
            bool punching = Time.time < punchUntil;
            velocity = Vector3.MoveTowards(velocity, punching ? Vector3.zero : wish * Speed, Accel * dt);
            knock = Vector3.MoveTowards(knock, Vector3.zero, 24f * dt);
            if (jump && height <= 0.01f)
            {
                fall = JumpSpeed;
                Play("jump", 0.08f, true);
                AudioManager.Play(Sfx.Jump, Position);
            }
            fall -= Gravity * dt;
            bool flew = height > 0.01f;
            height = Mathf.Max(0f, height + fall * dt);
            if (height <= 0f)
            {
                fall = 0f;
                if (flew) Land();
            }
            Vector3 p = Position + (velocity + knock) * dt - center;
            p.y = 0f;
            p = center + Vector3.ClampMagnitude(p, Bound) + Vector3.up * height;
            body.transform.position = p;
            Vector3 face = punching && Prey.HasValue ? Prey.Value - p : velocity;
            face.y = 0f;
            if (face.sqrMagnitude > 0.3f) body.transform.rotation = Quaternion.Slerp(body.transform.rotation, Quaternion.LookRotation(face), 1f - Mathf.Exp(-TurnRate * dt));
            if (height > 0.01f || punching || !Playing) return;
            float speed = velocity.magnitude;
            Play(speed > 4f ? "run" : speed > 0.6f ? "walk" : "idle", 0.18f, false);
        }

        void Land()
        {
            clip = "";
            AudioManager.Play(Sfx.Land, Position);
            FxFactory.Burst(FxKind.Dust, Position, new Color(0.8f, 0.7f, 0.5f), 1.4f);
        }

        void Play(string name, float fade, bool again)
        {
            if (!again && clip == name) return;
            clip = name;
            body.Play(name, fade);
        }

        /// <summary>Fin d'une séquence : plus de commandes, il se repose.</summary>
        public void Rest()
        {
            Playing = false;
            velocity = knock = Vector3.zero;
            domeUntil = JumpAt = -1f;
            Prey = null;
            Threats.Clear();
            Want(null);
            Play("idle", 0.3f, false);
        }

        /// <summary>Les quatre redeviennent eux-mêmes : la créature n'est plus pilotée.</summary>
        public void Release()
        {
            Rest();
            party = null;
            if (dome) dome.transform.localScale = Vector3.zero;
            enabled = false;
        }
    }
}
