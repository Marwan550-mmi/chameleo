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
        Vector2 offset, detailOffset;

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
