using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>Fait défiler la texture d'un matériau partagé (eau, cascades).</summary>
    public class UVScroller : MonoBehaviour
    {
        public Material material;
        public Vector2 speed = new Vector2(0f, -0.4f);
        Vector2 offset;

        void Update()
        {
            if (!material) return;
            offset += speed * Time.deltaTime;
            offset.x = Mathf.Repeat(offset.x, 1f);
            offset.y = Mathf.Repeat(offset.y, 1f);
            if (material.HasProperty("_BaseMap")) material.SetTextureOffset("_BaseMap", offset);
        }
    }
}
