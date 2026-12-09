using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Hautes herbes : un caméléon qui s'y tient est caché aux yeux des créatures, sans dépenser d'énergie de camouflage.
    /// Entre deux touffes, à découvert, il faut choisir son moment, se camoufler ou profiter d'une diversion.
    /// </summary>
    public class TallGrass : MonoBehaviour
    {
        static readonly List<TallGrass> all = new List<TallGrass>();
        [Tooltip("Emprise locale (largeur, hauteur, profondeur)")] public Vector3 size = new Vector3(2.6f, 1.3f, 2.6f);

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public bool Contains(Vector3 point)
        {
            Vector3 l = transform.InverseTransformPoint(point);
            return Mathf.Abs(l.x) <= size.x * 0.5f && Mathf.Abs(l.z) <= size.z * 0.5f && l.y > -0.5f && l.y < size.y;
        }

        public static bool Hides(ChameleonCharacter c)
        {
            if (!c) return false;
            for (int i = 0; i < all.Count; i++) if (all[i] && all[i].Contains(c.Feet)) return true;
            return false;
        }
    }
}
