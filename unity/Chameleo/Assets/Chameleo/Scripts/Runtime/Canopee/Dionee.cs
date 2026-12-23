using System;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Dionée endormie sous la mousse : presque invisible sans la Vigilance de Caléa. Elle se referme sur l'imprudent et le retient un
    /// instant ; un frère l'en sort d'un coup de langue.
    /// </summary>
    public class Dionee : MonoBehaviour
    {
        public Transform left, right;
        public Renderer[] renderers = Array.Empty<Renderer>();
        public HiddenDanger danger;
        public float radius = 0.85f, hold = 2.6f;

        const float Asleep = 4f, Shut = 82f, Rearm = 4f, Flattened = 0.12f;
        ChameleonCharacter prey;
        float closed, freeAt, readyAt, shown;
        public int Caught { get; private set; }
        public bool Active { get; set; }

        void Update()
        {
            danger.armed = Active;
            shown = Mathf.MoveTowards(shown, prey || Active && danger.IsKnown ? 1f : 0f, Time.deltaTime * 3f);
            if (prey && (Time.time > freeAt || prey.State != CharacterState.Stunned)) Release();
            if (!prey && Active && Time.time > readyAt) Bite();
            closed = Mathf.MoveTowards(closed, prey ? 1f : 0f, Time.deltaTime * (prey ? 9f : 1.4f));
            float a = Mathf.Lerp(Asleep, Shut, closed);
            left.localRotation = Quaternion.Euler(0f, 0f, -a);
            right.localRotation = Quaternion.Euler(0f, 0f, a);
            left.localScale = right.localScale = new Vector3(1f, Mathf.Lerp(Flattened, 1f, Mathf.Max(shown, closed)), 1f);
            Cue.Glow(renderers, Cue.Danger * (shown * (0.35f + 0.4f * Cue.Breath(5f))));
        }

        void Bite()
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || c.State != CharacterState.Normal || !c.Motor.IsGrounded || Cue.Flat(c.Feet, transform.position) > radius) continue;
                if (Mathf.Abs(c.Feet.y - transform.position.y) > 1f || !c.TrySetState(CharacterState.Stunned, this)) continue;
                prey = c;
                Caught++;
                freeAt = Time.time + hold;
                AudioManager.Play(Sfx.Thud, transform.position);
                FxFactory.Burst(FxKind.Leaves, transform.position + Vector3.up * 0.4f, new Color(0.9f, 0.3f, 0.4f), 1.1f);
                PhoneFeedback.Send(c, PhoneFeedback.Strength.Strong, "", PhoneFeedback.Danger, true);
                return;
            }
        }

        void Release()
        {
            if (prey.State == CharacterState.Stunned && prey.StateOwner == (object)this) prey.ReleaseState(this);
            prey = null;
            readyAt = Time.time + Rearm;
        }
    }
}
