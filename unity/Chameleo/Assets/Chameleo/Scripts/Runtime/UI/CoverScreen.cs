using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Décor d'une scène 1920 × 1080 agrandi jusqu'à couvrir tout l'écran : en 21:9 ou en 4:3, il s'arrêtait net entre deux bandes
    /// sombres. En 16:9, rien ne change. Le logo, les textes et les boutons gardent leur taille : seul le fond est concerné.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class CoverScreen : MonoBehaviour
    {
        void LateUpdate()
        {
            Vector2 screen = ((RectTransform)transform.parent).rect.size, own = ((RectTransform)transform).sizeDelta;
            if (screen.x < 1f || screen.y < 1f) return;
            transform.localScale = Vector3.one * Mathf.Max(1f, screen.x / own.x, screen.y / own.y);
        }
    }
}
