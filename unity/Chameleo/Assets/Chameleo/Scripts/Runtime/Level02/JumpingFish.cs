using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Carpe qui saute par-dessus son rocher ; elle ne saute plus tant que le rocher est occupé. Elle ne disparaît jamais : entre deux
    /// sauts elle tourne sous l'eau, puis s'élance dans l'autre sens. Départ et retour sous la surface, une seule courbe continue, le nez
    /// toujours dans le sens du mouvement. Un seul avertissement : des bulles là où elle va sortir (plus tôt quand Caléa l'a sentie).
    /// </summary>
    public class JumpingFish : MonoBehaviour, IDanger, ISelfAnnounced
    {
        public FishRock rock;
        public Transform body;
        public Vector3 axis = Vector3.right;
        public float period = 2.8f, phase, jumpDuration = 0.9f, arcHeight = 1.6f, span = 3.4f, waterY, resumeDelay = 1f;
        const float PlainLead = 0.9f, SeenLead = 1.9f, SwimDepth = 0.55f, TurnRadius = 0.5f, SwimBob = 0.06f, HitRadius = 0.75f;
        const float TwoPi = Mathf.PI * 2f;

        // nage : demi-tour (angle 0 = arrivée, π = tête vers le rocher, prête à sauter) ; un tour de plus si le rocher est occupé
        float angle, target = Mathf.PI, resumeAt, anticipatedUntil, jumpTime;
        int side = -1;                                                       // berge où elle se trouve : -1 au départ de l'axe, +1 à l'arrivée
        bool jumping, wasAbove;
        ParticleSystem bubbles;

        public int Jumps { get; private set; }
        public int Hits { get; private set; }

        public bool IsSuppressed => rock && rock.Occupied || Time.time < resumeAt;
        public bool IsJumping => jumping;
        float TurnSpeed => Mathf.PI / Mathf.Max(0.3f, period - jumpDuration);
        public float TimeToNextJump
        {
            get
            {
                if (jumping) return 0f;
                float left = Mathf.Max(0f, target - angle) / TurnSpeed;
                return IsSuppressed ? left + TwoPi / TurnSpeed : left;
            }
        }

        public Vector3 DangerPosition => rock ? rock.Top : transform.position;
        public bool IsDangerActive => isActiveAndEnabled;
        public string DangerLabel => "Poisson sauteur";

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        void Start()
        {
            angle = Mathf.Repeat(phase * TurnSpeed, Mathf.PI);
            bubbles = FxFactory.CreateLoop(FxKind.Bubbles, transform, new Color(0.85f, 0.95f, 1f));
            bubbles.Play();
            Swim(0f);
        }

        Vector3 Axis => axis.normalized;
        Vector3 Across => Vector3.Cross(Vector3.up, Axis);
        Vector3 Shore(int s) => new Vector3(rock.Top.x, waterY, rock.Top.z) + Axis * (span * 0.5f * s);
        /// <summary>Sens du prochain saut (ou du saut en cours).</summary>
        Vector3 Heading => Axis * -side;
        /// <summary>Là où elle percera la surface.</summary>
        Vector3 Exit => Shore(side) + Across * (TurnRadius * side);

        void Update()
        {
            if (!rock || !body) return;
            if (rock.Occupied) resumeAt = Time.time + resumeDelay;
            if (jumping) Leap(Time.deltaTime);
            else Swim(Time.deltaTime);
            if (!bubbles) return;
            bubbles.transform.position = Exit;
            var em = bubbles.emission;
            em.enabled = !IsSuppressed && !jumping && TimeToNextJump < (Time.time < anticipatedUntil ? SeenLead : PlainLead);
        }

        void Swim(float dt)
        {
            angle += TurnSpeed * dt;
            if (angle >= target)
            {
                if (!IsSuppressed && dt > 0f) { StartLeap(); return; }
                if (IsSuppressed) target += TwoPi;
            }
            // cercle sous l'eau : à 0 elle arrive (cap vers le large), à π elle repart vers le rocher
            Vector3 outward = Axis * side;
            Vector3 centre = Shore(side);
            Vector3 p = centre + outward * (Mathf.Sin(angle) * TurnRadius) - Across * (Mathf.Cos(angle) * TurnRadius * side);
            Vector3 way = outward * Mathf.Cos(angle) + Across * (Mathf.Sin(angle) * side);
            p.y = waterY - SwimDepth + Mathf.Sin(Time.time * 2f + phase) * SwimBob * Mathf.Abs(Mathf.Sin(angle));
            Place(p, way);
        }

        void StartLeap()
        {
            jumping = true;
            wasAbove = false;
            jumpTime = 0f;
            Jumps++;
        }

        void Leap(float dt)
        {
            jumpTime += dt;
            float k = Mathf.Clamp01(jumpTime / jumpDuration);
            Vector3 from = Exit, to = Shore(-side) + Across * (TurnRadius * side);
            float bottom = waterY - SwimDepth, rise = rock.Top.y + arcHeight - bottom;
            Vector3 p = Vector3.Lerp(from, to, k);
            p.y = bottom + rise * 4f * k * (1f - k);
            Place(p, (to - from) + Vector3.up * (rise * 4f * (1f - 2f * k)));
            bool above = p.y > waterY;
            if (above != wasAbove)
            {
                FxFactory.Burst(FxKind.Splash, new Vector3(p.x, waterY, p.z), Color.white, 0.6f);
                if (above) AudioManager.Play(Sfx.FishJump, p, 0.6f);
            }
            wasAbove = above;
            if (above) HitCheck(p);
            if (k < 1f) return;
            jumping = false;
            side = -side;
            angle = 0f;
            target = Mathf.PI;
        }

        void Place(Vector3 p, Vector3 way)
        {
            body.position = p;
            if (way.sqrMagnitude > 1e-4f) body.rotation = Quaternion.LookRotation(way);
        }

        void HitCheck(Vector3 p)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsRespawning || c.State != CharacterState.Normal || Vector3.Distance(c.Center, p) > HitRadius) continue;
                Hits++;
                if (c.ReceiveHit(new HitInfo { origin = p - Heading, source = "poisson", knockback = 5f }))
                    c.Motor.Velocity = Heading * 5f + Vector3.up * 4f;
            }
        }

        public void Anticipate(float duration, ChameleonCharacter by) => anticipatedUntil = Time.time + duration;

        public bool Threatens(Vector3 position, float horizon) =>
            !IsSuppressed && TimeToNextJump < horizon && Vector3.Distance(position, rock.Top + Vector3.up * 0.5f) < 1.6f;
    }
}
