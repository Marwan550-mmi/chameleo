using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Carte « Rejoindre » : code QR à scanner avec le téléphone (même Wi-Fi que la télévision) et adresse en clair.
    /// L'adresse est vérifiée régulièrement ; si le serveur des manettes est arrêté, la carte le dit simplement.
    /// </summary>
    public class JoinQrPanel : MonoBehaviour
    {
        RawImage image;
        Image qrBack;
        TMP_Text offline;
        TMP_Text title, caption;
        string shownUrl = "?";
        float nextCheck;
        string heading;
        public CanvasGroup Group { get; private set; }

        public static JoinQrPanel Create(Transform parent, Vector2 anchor, Vector2 position, float size, string heading)
        {
            float textWidth = size >= 140f ? 300f : 280f;
            var body = UIFactory.Surface(parent, "QR_Rejoindre", anchor, position, new Vector2(size + textWidth + 40f, size + 28f), UITheme.Cream, UITheme.RadiusM);
            var box = body.transform.parent;
            var p = box.gameObject.AddComponent<JoinQrPanel>();
            p.Group = UIFactory.Group(box);
            p.heading = heading;
            var white = UIFactory.Panel(body.transform, "Fond_QR", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(size, size), Color.white);
            white.sprite = UISprites.Rounded(UITheme.RadiusS);
            p.qrBack = white;
            // sans relais : pas de carré blanc vide (on croirait une image cassée), mais le clavier avec lequel jouer
            p.offline = UIFactory.Icon(white.transform, "Hors_Ligne", UIIcon.Keyboard, size * 0.46f, UITheme.InkSoft, new Vector2(0.5f, 0.5f), Vector2.zero);
            var rt = UIFactory.Stretch(white.transform, "QR", 8f);
            p.image = rt.gameObject.AddComponent<RawImage>();
            p.image.raycastTarget = false;
            float left = size + 32f, h = size + 28f;
            p.title = UIFactory.Text(body.transform, "Titre", heading, TextRole.Label, UITheme.Ink, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(left, -16f), new Vector2(textWidth - 4f, 70f));
            p.title.font = UITheme.DisplayFont;
            p.title.fontSize = size >= 140f ? 30f : 25f;
            p.title.lineSpacing = -14f;
            p.caption = UIFactory.Text(body.transform, "Adresse", "", TextRole.Caption, UITheme.InkSoft, TextAlignmentOptions.BottomLeft, new Vector2(0f, 0f), new Vector2(left, 14f), new Vector2(textWidth - 4f, 54f));
            p.caption.fontSize = 18f;
            p.Refresh();
            return p;
        }

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 2f;
            Refresh();
        }

        void Refresh()
        {
            var session = GameSession.Instance;
            string url = session && session.Phones && session.Phones.IsRunning ? session.JoinUrl : null;
            if (url == shownUrl) return;
            shownUrl = url;
            if (image.texture) Destroy(image.texture);
            image.texture = url != null ? QrCode.ToTexture(url) : null;
            image.enabled = image.texture != null;
            offline.gameObject.SetActive(url == null);
            qrBack.color = url != null ? Color.white : UITheme.PaperSoft;
            title.text = url != null ? heading : "Manettes indisponibles";
            string room = session && session.Phones ? session.Phones.RoomCode : "";
            caption.text = url == null ? "Jouez au clavier"
                : !string.IsNullOrEmpty(room) ? $"Scannez avec votre téléphone\nPartie <color=#1D2E2B><b>{room}</b></color>"    // relais (navigateur)
                : $"Même Wi-Fi que la télé\n<color=#1D2E2B><b>{url.Replace("http://", "")}</b></color>";
        }
    }
}
