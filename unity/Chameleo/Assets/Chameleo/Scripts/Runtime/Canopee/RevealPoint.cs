using System;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>Chose cachée que la Révélation de Caléane fait apparaître ; le palier décide de ce qui se passe.</summary>
    public class RevealPoint : MonoBehaviour, IRevealable
    {
        public int priority;
        public bool relevant = true;
        public event Action<float, ChameleonCharacter> Revealed;

        public bool IsRevealRelevant => relevant && isActiveAndEnabled;
        public Vector3 RevealPosition => transform.position;
        public int RevealPriority => priority;
        public void Reveal(float duration, ChameleonCharacter by) => Revealed?.Invoke(duration, by);
        void OnEnable() => Registry<IRevealable>.Add(this);
        void OnDisable() => Registry<IRevealable>.Remove(this);
    }
}
