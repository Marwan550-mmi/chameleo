using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>Corde visible entre deux points qui bougent (plateau, panier, roue).</summary>
    public class CordeTendue : MonoBehaviour
    {
        public Transform from, to;
        public Vector3 fromOffset, toOffset;
        public float thickness = 0.1f;

        void LateUpdate()
        {
            bool on = from && to && from.gameObject.activeInHierarchy && to.gameObject.activeInHierarchy;
            if (!on) { transform.localScale = Vector3.zero; return; }
            Vector3 a = from.position + fromOffset, b = to.position + toOffset, d = b - a;
            transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d));
            transform.localScale = new Vector3(thickness, d.magnitude * 0.5f, thickness);
        }
    }
}
