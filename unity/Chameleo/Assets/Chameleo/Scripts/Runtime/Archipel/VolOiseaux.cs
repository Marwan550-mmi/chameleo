using System;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>Oiseaux blancs au loin : de petites bandes planent en grands cercles entre les îles ; ils battent des ailes par à-coups.</summary>
    public class VolOiseaux : MonoBehaviour
    {
        public Transform model;
        [Tooltip("Centre des rondes")] public Vector3[] centers = Array.Empty<Vector3>();
        public int perFlock = 5;
        public float radius = 15f, speed = 5.5f, size = 1.5f;

        Transform[] birds;
        float[] seed;

        void Start()
        {
            birds = new Transform[centers.Length * perFlock];
            seed = new float[birds.Length];
            for (int i = 0; i < birds.Length; i++)
            {
                birds[i] = Instantiate(model.gameObject, transform).transform;
                birds[i].gameObject.SetActive(true);
                seed[i] = UnityEngine.Random.value * 10f;
            }
            model.gameObject.SetActive(false);
        }

        void Update()
        {
            var cam = Camera.main;
            float near = cam ? cam.transform.position.z : 0f;
            for (int i = 0; i < birds.Length; i++)
            {
                int flock = i / perFlock, rank = i % perFlock;
                Vector3 c = centers[flock];
                bool seen = c.z > near - 10f && c.z < near + 190f;                     // loin derrière : ni calcul ni affichage
                if (birds[i].gameObject.activeSelf != seen) birds[i].gameObject.SetActive(seen);
                if (!seen) continue;
                float way = flock % 2 == 0 ? 1f : -1f, r = radius + rank * 1.1f;
                float a = way * (Time.time * speed / radius + flock * 2.1f) - way * (rank + 1) / 2 * 0.13f;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(Time.time * 0.5f + seed[i]) * 0.8f + (rank % 2) * 0.5f, Mathf.Sin(a) * r * 0.7f);
                Vector3 ahead = new Vector3(-Mathf.Sin(a) * way, 0f, Mathf.Cos(a) * 0.7f * way);
                birds[i].SetPositionAndRotation(p, Quaternion.LookRotation(ahead) * Quaternion.Euler(0f, 0f, way * 16f));
                float beat = Mathf.Clamp01(Mathf.Sin(Time.time * 0.8f + seed[i]) * 2f);                 // trois battements, puis il plane
                birds[i].localScale = new Vector3(size, size * (1f + 1.1f * beat * Mathf.Sin(Time.time * 13f + seed[i])), size);
            }
        }
    }
}
