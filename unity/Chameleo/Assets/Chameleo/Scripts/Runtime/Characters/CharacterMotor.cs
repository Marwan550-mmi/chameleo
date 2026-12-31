using System;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Déplacement et saut communs (CharacterController). La gravité et l'impulsion sont calculées depuis les
    /// valeurs officielles : un saut à 4 m/s monte à 1,5 m et retombe 3 m plus loin sur un sol plat.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class CharacterMotor : MonoBehaviour
    {
        /// <summary>Repère des commandes (la caméra de groupe) : « haut » sur le joystick = vers le fond de l'écran.</summary>
        public static Transform ViewReference;

        public CharacterController Controller { get; private set; }
        ChameleonCharacter owner;
        public Vector3 Velocity;
        public float SpeedMultiplier = 1f;
        public bool IsGrounded { get; private set; }
        public Collider GroundCollider { get; private set; }
        public Vector3 GroundPoint { get; private set; }
        public Vector3 LastSafePosition { get; private set; }
        public float LastJumpTime { get; private set; } = -10f;
        public Vector3 HorizontalVelocity => new Vector3(Velocity.x, 0f, Velocity.z);

        public event Action Jumped;
        public event Action<float> Landed;

        CharacterStats stats;
        float lastGroundedTime = -10f, lastJumpPress = -10f, safeTimer;
        bool jumpedSinceGround, wasGrounded;
        Transform platform;
        Vector3 platformLocal;
        float fallSpeed;

        const float GroundProbe = 0.14f;
        const float SafeDelay = 0.4f;

        public void Init(ChameleonCharacter character)
        {
            owner = character;
            stats = character.Stats;
            Controller = GetComponent<CharacterController>();
            LastSafePosition = transform.position;
        }

        /// <summary>Convertit le joystick en direction monde selon la caméra.</summary>
        public static Vector3 InputToWorld(Vector2 move)
        {
            if (move.sqrMagnitude < 0.0001f) return Vector3.zero;
            Vector3 forward = Vector3.forward, right = Vector3.right;
            var view = ViewReference ? ViewReference : (Camera.main ? Camera.main.transform : null);
            if (view)
            {
                forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(view.up, Vector3.up);
                forward.Normalize();
                right = Vector3.Cross(Vector3.up, forward);
            }
            return forward * move.y + right * move.x;
        }

        /// <summary>Joystick qui produit le déplacement monde demandé (utilisé par les bots).</summary>
        public static Vector2 WorldToInput(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return Vector2.zero;
            Vector3 f = InputToWorld(Vector2.up), r = InputToWorld(Vector2.right);
            return Vector2.ClampMagnitude(new Vector2(Vector3.Dot(direction, r), Vector3.Dot(direction, f)), 1f);
        }

        /// <summary>Pas le plus long d'une image figée : au-delà, un caméléon en plein saut traversait l'eau d'un coup et finissait debout au
        /// fond de la rivière, invisible (map 2, 31/12 : il suffisait d'une image d'un tiers de seconde). Il ralentit un instant à la place.</summary>
        public const float LongestStep = 0.15f;

        public void Tick(Vector2 move, bool jumpPressed, float dt)
        {
            dt = Mathf.Min(dt, LongestStep);
            CarryWithPlatform();
            Vector3 wish = CameraFrameLimit.Limit(owner, InputToWorld(move) * stats.walkSpeed * SpeedMultiplier);   // limite du cadrage
            Vector3 current = HorizontalVelocity;
            Vector3 hv;
            if (IsGrounded) hv = Vector3.MoveTowards(current, wish, (wish.sqrMagnitude < current.sqrMagnitude ? stats.groundDeceleration : stats.groundAcceleration) * dt);
            else if (wish.sqrMagnitude < 0.01f) hv = Vector3.MoveTowards(current, Vector3.zero, 2.5f * dt);   // garde l'élan
            else if (current.magnitude > stats.walkSpeed * SpeedMultiplier + 0.1f)                              // élan d'un balancement : on oriente sans freiner net
                hv = Vector3.MoveTowards(current, wish.normalized * Mathf.Max(wish.magnitude, current.magnitude - 3f * dt), stats.airAcceleration * dt);
            else hv = Vector3.MoveTowards(current, wish, stats.airAcceleration * dt);
            float now = Time.time;
            if (jumpPressed) lastJumpPress = now;
            // au sol, on saute toujours : sur une image longue (navigateur lent), le délai de grâce seul refusait le saut
            bool canJump = !jumpedSinceGround && (IsGrounded || now - lastGroundedTime <= stats.coyoteTime);
            bool jumped = false;
            float vy = Velocity.y, vy1, dy;
            if (now - lastJumpPress <= stats.jumpBuffer && canJump)
            {
                vy = stats.JumpVelocity;
                jumpedSinceGround = true;
                jumped = true;
                lastJumpPress = -10f;
                LastJumpTime = now;
            }
            if (IsGrounded && !jumped && vy <= 0f)
            {
                vy1 = 0f;
                dy = -(hv.magnitude * dt + 0.02f);   // colle au sol dans les pentes et les marches
            }
            else
            {
                vy1 = vy - stats.Gravity * dt;
                dy = (vy + vy1) * 0.5f * dt;         // intégration exacte d'une accélération constante
            }
            Velocity = new Vector3(hv.x, vy1, hv.z);
            var flags = Controller.Move(hv * dt + Vector3.up * dy);
            if ((flags & CollisionFlags.Above) != 0 && Velocity.y > 0f) Velocity.y = 0f;
            if (jumped) Jumped?.Invoke();
            RefreshGround();
            if (hv.sqrMagnitude > 0.04f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(hv), stats.turnSpeed * dt);
            UpdateSafePosition(dt);
        }

        /// <summary>Met à jour l'information de sol (aussi quand un autre système déplace le personnage).</summary>
        public void RefreshGround()
        {
            if (!Controller || !Controller.enabled) return;
            bool hitGround = Physics.SphereCast(transform.position + Vector3.up * (Controller.radius + 0.05f), Controller.radius * 0.9f,
                Vector3.down, out var hit, 0.05f + GroundProbe, Layers.SolidMask, QueryTriggerInteraction.Ignore);
            bool grounded = (Controller.isGrounded || (hitGround && hit.distance <= GroundProbe)) && Velocity.y <= 0.5f;
            if (grounded && hitGround)
            {
                GroundCollider = hit.collider;
                GroundPoint = hit.point;
            }
            else if (!grounded) GroundCollider = null;
            if (grounded)
            {
                lastGroundedTime = Time.time;
                if (Velocity.y <= 0f) jumpedSinceGround = false;
                if (!wasGrounded) Landed?.Invoke(fallSpeed);
                TrackPlatform();
            }
            else
            {
                fallSpeed = Mathf.Max(0f, -Velocity.y);
                platform = null;
            }
            wasGrounded = IsGrounded = grounded;
        }

        void TrackPlatform()
        {
            var carrier = GroundCollider ? GroundCollider.GetComponentInParent<PlatformCarrier>() : null;
            platform = carrier ? carrier.transform : null;
            if (platform) platformLocal = platform.InverseTransformPoint(transform.position);
        }

        void CarryWithPlatform()
        {
            if (!platform) return;
            Vector3 delta = platform.TransformPoint(platformLocal) - transform.position;
            if (delta.sqrMagnitude > 1e-8f && delta.sqrMagnitude < 4f) Controller.Move(delta);
        }

        void UpdateSafePosition(float dt)
        {
            bool safe = IsGrounded && GroundCollider && GroundCollider.gameObject.layer == Layers.Ground
                        && !GroundCollider.GetComponentInParent<UnsafeGround>();
            safeTimer = safe ? safeTimer + dt : 0f;
            if (safeTimer > SafeDelay) LastSafePosition = transform.position;
        }

        public void ResetMotion(Vector3 position)
        {
            Velocity = Vector3.zero;
            platform = null;
            GroundCollider = null;
            IsGrounded = wasGrounded = false;
            jumpedSinceGround = false;
            lastJumpPress = -10f;
            LastSafePosition = position;
            RefreshGround();
        }

        /// <summary>Joystick à appliquer pour atteindre un point en vol ou au sol (bots).</summary>
        public Vector2 SteerTowards(Vector3 target)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < 0.05f) return Vector2.zero;
            float t = IsGrounded ? 1f : Mathf.Max(0.15f, TimeToHeight(target.y), Time.deltaTime);   // jamais plus loin que la cible en une seule image longue
            float needed = Mathf.Clamp01(dist / (stats.walkSpeed * t));
            return WorldToInput(d.normalized * Mathf.Max(needed, 0.2f));
        }

        /// <summary>Temps avant de redescendre à la hauteur donnée (trajectoire balistique).</summary>
        public float TimeToHeight(float y)
        {
            float g = stats.Gravity, vy = Velocity.y, h = transform.position.y - y;
            float disc = vy * vy + 2f * g * h;
            if (disc < 0f) return 0f;
            return (vy + Mathf.Sqrt(disc)) / g;
        }
    }
}
