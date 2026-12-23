using System;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>Grande corolle au ras du sol : elle s'enfonce et s'illumine tant qu'un caméléon s'y tient.</summary>
    public class TreadFlower : MonoBehaviour
    {
        const float Height = 0.9f, Sink = 0.12f, CallEvery = 1.4f;
        public float radius = 1.15f;
        public Color color = new Color(1f, 0.7f, 0.25f);
        public Renderer[] glow = Array.Empty<Renderer>();
        public bool Calls { get; set; }
        /// <summary>Énigme résolue : elle reste enfoncée sans personne dessus.</summary>
        public bool Kept { get; set; }
        public ChameleonCharacter Presser { get; private set; }
        public bool IsPressed => Kept || Presser;
        float weight, nextCall;
        Vector3 rest;

        void Awake() => rest = transform.localPosition;

        void Update()
        {
            var was = Presser;
            Presser = null;
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsRespawning && Mathf.Abs(c.Feet.y - transform.position.y) < Height && Cue.Flat(c.Feet, transform.position) < radius) { Presser = c; break; }
            if (Presser && !was)
            {
                AudioManager.Play(Sfx.Plate, transform.position, 0.6f);
                PhoneFeedback.Send(Presser, PhoneFeedback.Strength.Light, "");
            }
            weight = Mathf.MoveTowards(weight, IsPressed ? 1f : 0f, Time.deltaTime * 5f);
            transform.localPosition = rest + Vector3.down * (Sink * weight);
            bool calling = Calls && !IsPressed;
            Cue.Glow(glow, color * (0.7f * weight + (calling ? 0.1f + 0.45f * Cue.Breath(4f) : 0f)));
            if (!calling || Time.time < nextCall) return;
            nextCall = Time.time + CallEvery;
            FxFactory.Pulse(transform.position + Vector3.up * 0.1f, radius * 1.7f, color);
        }
    }
}
