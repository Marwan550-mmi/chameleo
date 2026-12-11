using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>Poisson qui saute par-dessus son rocher à intervalle régulier ; il ne saute plus tant que le rocher est occupé.</summary>
    public class JumpingFish : MonoBehaviour, IDanger
    {
        public FishRock rock;
        public Transform body;
        public Vector3 axis = Vector3.right;
        public float period = 2.8f, phase, jumpDuration = 0.9f, arcHeight = 1.6f, span = 3.4f, waterY, resumeDelay = 1f;
        const float PlainLead = 0.45f, SeenLead = 1.6f;                 // bulles avant le saut : bien plus tôt quand Caléa l'a senti
        float resumeAt, anticipatedUntil;
        bool wasJumping, wasSuppressed;
        ParticleSystem bubbles;
        public int Jumps { get; private set; }
        public int Hits { get; private set; }

        public bool IsSuppressed => (rock && rock.Occupied) || Time.time < resumeAt;
        float Cycle => Mathf.Repeat(Time.time + phase, period);
        public bool IsJumping => !IsSuppressed && Cycle < jumpDuration;
        public float TimeToNextJump => IsSuppressed ? Mathf.Max(0.01f, resumeAt - Time.time) + period : (Cycle < jumpDuration ? 0f : period - Cycle);

        public Vector3 DangerPosition => rock ? rock.Top : transform.position;
        public bool IsDangerActive => isActiveAndEnabled;
        public string DangerLabel => "Poisson sauteur";

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        void Start()
        {
            bubbles = FxFactory.CreateLoop(FxKind.Bubbles, transform, new Color(0.85f, 0.95f, 1f));
            bubbles.transform.position = StartPoint();
            bubbles.Play();
        }

        Vector3 StartPoint() => new Vector3(rock.Top.x, waterY, rock.Top.z) - axis.normalized * span * 0.5f;

        void Update()
        {
            bool occupied = rock && rock.Occupied;
            if (occupied) wasSuppressed = true;
            else if (wasSuppressed)
            {
                wasSuppressed = false;
                resumeAt = Time.time + resumeDelay;
                phase = Mathf.Repeat(period - jumpDuration - (Time.time + resumeDelay) - 0.8f, period);   // reprise annoncée, jamais immédiate
            }
            bool jumping = IsJumping;
            if (jumping)
            {
                float k = Cycle / jumpDuration;
                Vector3 a = StartPoint();
                Vector3 p = a + axis.normalized * span * k;
                float top = rock.Top.y + arcHeight;
                p.y = waterY + (top - waterY) * 4f * k * (1f - k);
                Vector3 prev = body.position;
                body.position = p;
                if ((p - prev).sqrMagnitude > 0.0001f) body.rotation = Quaternion.LookRotation(p - prev);
                body.gameObject.SetActive(true);
                if (!wasJumping) { Jumps++; AudioManager.Play(Sfx.FishJump, p, 0.6f); FxFactory.Burst(FxKind.Splash, a, Color.white, 0.6f); }
                HitCheck(p);
            }
            else body.gameObject.SetActive(false);
            if (wasJumping && !jumping) FxFactory.Burst(FxKind.Splash, StartPoint() + axis.normalized * span, Color.white, 0.6f);
            wasJumping = jumping;
            if (!bubbles) return;
            var em = bubbles.emission;
            em.enabled = !IsSuppressed && !jumping && TimeToNextJump < (Time.time < anticipatedUntil ? SeenLead : PlainLead);
        }

        void HitCheck(Vector3 p)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsRespawning || c.State != CharacterState.Normal || Vector3.Distance(c.Center, p) > 0.75f) continue;
                Hits++;
                if (c.ReceiveHit(new HitInfo { origin = p - axis.normalized, source = "poisson", knockback = 5f }))
                    c.Motor.Velocity = axis.normalized * 5f + Vector3.up * 4f;
            }
        }

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            anticipatedUntil = Time.time + duration;
            WorldBubble.ShowAlert(rock.transform, duration, 1.2f);
        }

        public bool Threatens(Vector3 position, float horizon) =>
            !IsSuppressed && TimeToNextJump < horizon && Vector3.Distance(position, rock.Top + Vector3.up * 0.5f) < 1.6f;
    }
}
