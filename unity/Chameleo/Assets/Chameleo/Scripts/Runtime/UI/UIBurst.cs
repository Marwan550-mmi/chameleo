using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Éclat d'étoiles dans l'interface (réussite d'un palier, victoire) : quelques étoiles qui jaillissent puis s'effacent.</summary>
    public class UIBurst : MonoBehaviour
    {
        Vector2 velocity;
        float life, age, spin;
        Image img;
        RectTransform rt;

        public static void Spawn(RectTransform around, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var star = UITheme.Icon(around, "Eclat", UITheme.IconStar, Color.Lerp(color, Color.white, Random.value * 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Random.Range(18f, 34f));
                var b = star.gameObject.AddComponent<UIBurst>();
                float a = Random.Range(0f, Mathf.PI * 2f);
                b.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * Random.Range(260f, 520f);
                b.life = Random.Range(0.7f, 1.2f);
                b.spin = Random.Range(-300f, 300f);
                b.img = star;
                b.rt = (RectTransform)star.transform;
            }
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            rt.anchoredPosition += velocity * Time.unscaledDeltaTime;
            velocity *= 1f - 2.2f * Time.unscaledDeltaTime;
            rt.Rotate(0f, 0f, spin * Time.unscaledDeltaTime);
            var c = img.color;
            c.a = 1f - age / life;
            img.color = c;
            if (age >= life) Destroy(gameObject);
        }
    }
}
