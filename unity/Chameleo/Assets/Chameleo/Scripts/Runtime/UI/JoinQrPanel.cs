using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>QR code + adresse de la manette web, mis à jour si l'adresse du réseau local change.</summary>
    public class JoinQrPanel : MonoBehaviour
    {
        RawImage image;
        Text caption;
        string shownUrl;
        float nextCheck;
        string title;

        public static JoinQrPanel Create(Transform parent, Vector2 anchor, Vector2 position, float size, string title)
        {
            var back = UIFactory.Panel(parent, "QR_Rejoindre", anchor, anchor, anchor, position, new Vector2(size, size + 70f), new Color(1f, 1f, 1f, 0.95f));
            var p = back.gameObject.AddComponent<JoinQrPanel>();
            p.title = title;
            var rt = UIFactory.Rect(back.transform, "QR", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(size - 16f, size - 16f));
            p.image = rt.gameObject.AddComponent<RawImage>();
            p.image.raycastTarget = false;
            p.caption = UIFactory.Label(back.transform, "Legende", title, Mathf.RoundToInt(Mathf.Clamp(size / 11f, 14f, 24f)), new Color(0.05f, 0.15f, 0.1f),
                TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 36f), new Vector2(-12f, 66f), FontStyle.Bold);
            p.caption.GetComponent<Shadow>().enabled = false;
            return p;
        }

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 2f;
            var session = GameSession.Instance;
            string url = session && session.Phones && session.Phones.IsRunning ? session.JoinUrl : null;
            if (url == shownUrl) return;
            shownUrl = url;
            if (image.texture) Destroy(image.texture);
            image.texture = url != null ? QrCode.ToTexture(url) : null;
            image.enabled = image.texture != null;
            caption.text = url != null ? $"{title}\n{url.Replace("http://", "")}" : "Serveur des manettes indisponible";
        }
    }
}
