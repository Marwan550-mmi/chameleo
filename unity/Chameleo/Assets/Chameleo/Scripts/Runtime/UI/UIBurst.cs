using TMPro;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Éclat d'étoiles dans l'interface (validation d'un palier, victoire) : quelques étoiles qui jaillissent puis s'effacent.</summary>
    public class UIBurst : MonoBehaviour
    {
        Vector2 velocity;
        float life, age, spin;
        TMP_Text glyph;
        RectTransform rt;
        Color color;

        public static void Spawn(RectTransform around, Color color, int count, float speed = 1f)
        {
            if (!around) return;
            if (UIMotion.Reduced) count = Mathf.Min(count, 4);
            for (int i = 0; i < count; i++)
            {
                var c = Color.Lerp(color, Color.white, Random.value * 0.45f);
                var t = UIFactory.Icon(around, "Eclat", i % 3 == 0 ? UIIcon.Sparkle : UIIcon.Star, Random.Range(16f, 30f), c, new Vector2(0.5f, 0.5f), Vector2.zero);
                var b = t.gameObject.AddComponent<UIBurst>();
                float a = Random.Range(0f, Mathf.PI * 2f);
                b.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.7f) * Random.Range(240f, 500f) * speed * (UIMotion.Reduced ? 0.4f : 1f);
                b.life = Random.Range(0.6f, 1.1f);
                b.spin = Random.Range(-260f, 260f);
                b.glyph = t;
                b.color = c;
                b.rt = t.rectTransform;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            age += dt;
            rt.anchoredPosition += velocity * dt;
            velocity *= 1f - 2.4f * dt;
            rt.Rotate(0f, 0f, spin * dt);
            float k = age / life;
            rt.localScale = Vector3.one * (k < 0.2f ? k / 0.2f : 1f - (k - 0.2f) * 0.5f);
            color.a = 1f - k * k;
            glyph.color = color;
            if (age >= life) Destroy(gameObject);
        }
    }
}
