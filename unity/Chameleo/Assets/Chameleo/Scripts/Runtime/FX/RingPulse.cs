using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    public class RingPulse : MonoBehaviour
    {
        float radius, duration, t;
        Color color;
        Renderer rend;

        public void Init(float r, float d, Color c) { radius = r; duration = d; color = c; rend = GetComponent<Renderer>(); }

        void Update()
        {
            t += Time.deltaTime;
            float k = t / duration;
            transform.localScale = Vector3.one * Mathf.Lerp(0.5f, radius, Mathf.Sqrt(k));
            if (rend) rend.material.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.7f * (1f - k)));
            if (k >= 1f) Destroy(gameObject);
        }
    }
}
