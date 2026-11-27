using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Cristal fragile : Caléo le brise d'un coup de Force (prévu pour la map 3).</summary>
    public class BreakableCrystal : MonoBehaviour, IForceInteractable
    {
        public Collider mainCollider;
        public Color color = new Color(0.6f, 0.8f, 1f);
        public bool IsBroken { get; private set; }
        public event Action<BreakableCrystal> Broken;

        public bool IsForceAvailable => !IsBroken;
        public Vector3 ClosestPoint(Vector3 from) => mainCollider ? mainCollider.ClosestPoint(from) : transform.position;
        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (IsBroken || by.Id != CharacterId.Caleo) return false;
            IsBroken = true;
            FxFactory.Burst(FxKind.Sparkle, transform.position + Vector3.up, color, 2f);
            AudioManager.Play(Sfx.Force, transform.position);
            Broken?.Invoke(this);
            gameObject.SetActive(false);
            return true;
        }
    }
}
