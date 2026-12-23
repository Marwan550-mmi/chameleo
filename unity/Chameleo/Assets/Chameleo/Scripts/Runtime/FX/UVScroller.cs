using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>Fait défiler la texture d'un matériau partagé (eau, cascades) et, si demandé, ses rides de détail (refonte 2026).</summary>
    public class UVScroller : MonoBehaviour
    {
        public Material material;
        public Vector2 speed = new Vector2(0f, -0.4f);
        [Tooltip("Défilement des rides (carte de normales de détail) ; nul : immobiles")] public Vector2 detailSpeed;
        [Tooltip("Ces modèles reçoivent leur propre copie : le matériau partagé n'est jamais modifié")] public Renderer[] own = new Renderer[0];
        Vector2 offset, detailOffset;
        Material copy;

        void Awake()
        {
            if (own.Length == 0 || !material) return;
            copy = new Material(material);
            foreach (var r in own)
            {
                if (!r) continue;
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++) if (shared[i] == material) shared[i] = copy;
                r.sharedMaterials = shared;
            }
            material = copy;
        }

        void OnDestroy()
        {
            if (copy) Destroy(copy);
        }

        void Update()
        {
            if (!material) return;
            offset += speed * Time.deltaTime;
            offset.x = Mathf.Repeat(offset.x, 1f);
            offset.y = Mathf.Repeat(offset.y, 1f);
            if (material.HasProperty("_BaseMap")) material.SetTextureOffset("_BaseMap", offset);
            if (detailSpeed == Vector2.zero || !material.HasProperty("_DetailAlbedoMap")) return;
            detailOffset.x = Mathf.Repeat(detailOffset.x + detailSpeed.x * Time.deltaTime, 1f);
            detailOffset.y = Mathf.Repeat(detailOffset.y + detailSpeed.y * Time.deltaTime, 1f);
            material.SetTextureOffset("_DetailAlbedoMap", detailOffset);
        }
    }
}
