using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Fondu au noir entre les scènes et pour les transitions.</summary>
    public class ScreenFader : MonoBehaviour
    {
        static ScreenFader instance;
        Image image;

        public static ScreenFader Instance
        {
            get
            {
                if (instance) return instance;
                var canvas = UIFactory.ScreenCanvas("Fondu", 1000);
                DontDestroyOnLoad(canvas.gameObject);
                instance = canvas.gameObject.AddComponent<ScreenFader>();
                instance.image = UIFactory.Panel(canvas.transform, "Noir", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero,
                    Vector2.zero, new Color(0f, 0f, 0f, 0f), false);
                return instance;
            }
        }

        public float Alpha => image ? image.color.a : 0f;

        public IEnumerator Fade(float to, float duration)
        {
            float from = image.color.a;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                image.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            image.color = new Color(0f, 0f, 0f, to);
        }
    }
}
