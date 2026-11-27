using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    public class Bob : MonoBehaviour
    {
        public float amplitude = 0.1f, frequency = 1.5f;
        Vector3 rest;
        void Start() => rest = transform.localPosition;
        void Update() => transform.localPosition = rest + Vector3.up * Mathf.Sin(Time.time * frequency * Mathf.PI * 2f) * amplitude;
    }
}
