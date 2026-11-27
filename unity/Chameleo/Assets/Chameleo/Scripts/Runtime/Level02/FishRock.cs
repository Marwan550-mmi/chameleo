using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>Rocher de la traversée : occupé dès qu'un caméléon s'y tient.</summary>
    public class FishRock : MonoBehaviour
    {
        public float radius = 0.85f;
        public Vector3 Top => transform.position;

        public bool Occupied
        {
            get
            {
                foreach (var c in ChameleonCharacter.All) if (IsOn(c)) return true;
                return false;
            }
        }

        public int Count
        {
            get
            {
                int n = 0;
                foreach (var c in ChameleonCharacter.All) if (IsOn(c)) n++;
                return n;
            }
        }

        public bool IsOn(ChameleonCharacter c)
        {
            if (c.IsRespawning) return false;
            Vector3 d = c.Feet - transform.position;
            float y = d.y;
            d.y = 0f;
            return d.magnitude <= radius + 0.15f && y > -0.3f && y < 0.7f && (c.Motor.IsGrounded || c.State != CharacterState.Normal);
        }
    }
}
