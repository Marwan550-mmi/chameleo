using System;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>Bulbe de liane que l'on arrache d'un coup de langue.</summary>
    public class PullBulb : MonoBehaviour, ITongueTarget, ITongueReactive
    {
        public bool available;
        public Renderer[] glow = Array.Empty<Renderer>();
        public event Action<ChameleonCharacter> Pulled;
        public Transform TargetTransform => transform;
        public Vector3 AttachPoint => transform.position;
        public TongueTargetKind TargetKind => TongueTargetKind.Lever;
        public bool CanBeTargetedBy(ChameleonCharacter c) => available && isActiveAndEnabled;
        void OnEnable() => Registry<ITongueTarget>.Add(this);
        void OnDisable() => Registry<ITongueTarget>.Remove(this);
        public void OnTongueAttached(TongueAbility tongue) => Pulled?.Invoke(tongue.Owner);
        public void OnTongueReleased(TongueAbility tongue) { }
        public bool RequestRelease(TongueAbility tongue) => true;

        void Update()
        {
            if (available) Cue.Glow(glow, new Color(1f, 0.8f, 0.3f) * (0.4f + 0.8f * Cue.Breath(4f)));
        }
    }
}
