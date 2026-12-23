using System;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>Point que seule la Force de Caléo peut frapper.</summary>
    public class ForcePoint : MonoBehaviour, IForceInteractable
    {
        public float radius = 1f;
        public bool available = true;
        public Renderer[] glow = Array.Empty<Renderer>();
        public event Action<ChameleonCharacter, Vector3> Struck;
        bool lit;

        public bool IsForceAvailable => available && isActiveAndEnabled;
        public Vector3 ClosestPoint(Vector3 from) => transform.position + Vector3.ClampMagnitude(from - transform.position, radius);
        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (!IsForceAvailable || by.Id != CharacterId.Caleo) return false;
            Struck?.Invoke(by, direction);
            return true;
        }

        void Update()
        {
            if (!available && !lit) return;
            lit = available;
            Cue.Glow(glow, available ? Cue.Caleo * (0.15f + 0.75f * Cue.Breath()) : Color.black);
        }
    }
}
