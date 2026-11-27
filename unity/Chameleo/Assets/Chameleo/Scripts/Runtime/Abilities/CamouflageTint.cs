using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Couleur de l'environnement prise par le camouflage (volumes posés par le niveau).</summary>
    public class CamouflageTint : MonoBehaviour
    {
        static readonly List<CamouflageTint> volumes = new List<CamouflageTint>();
        public static Color DefaultColor = new Color(0.3f, 0.52f, 0.24f);
        public Color color = new Color(0.3f, 0.52f, 0.24f);
        public Vector3 size = new Vector3(10f, 6f, 10f);

        void OnEnable() => volumes.Add(this);
        void OnDisable() => volumes.Remove(this);

        public static Color ColorAt(Vector3 p)
        {
            foreach (var v in volumes)
            {
                Vector3 l = v.transform.InverseTransformPoint(p);
                if (Mathf.Abs(l.x) <= v.size.x * 0.5f && Mathf.Abs(l.y) <= v.size.y * 0.5f && Mathf.Abs(l.z) <= v.size.z * 0.5f) return v.color;
            }
            return DefaultColor;
        }
    }
}
