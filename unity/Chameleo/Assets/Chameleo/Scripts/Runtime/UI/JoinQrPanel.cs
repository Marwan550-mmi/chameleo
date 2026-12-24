using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Carte « Rejoindre » : code QR à scanner avec le téléphone (même Wi-Fi que la télévision) et adresse en clair.
    /// L'adresse est vérifiée régulièrement ; si le serveur des manettes est arrêté, la carte le dit simplement.
    /// Deux présentations : la carte d'origine (<see cref="Create"/>) et celle de la refonte du 18/12 (<see cref="CreateCard"/>),
    /// au pixel près de la maquette, avec les pastilles des joueurs déjà connectés.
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
        bool card;
        RectTransform chips;
        int chipsShown = -1;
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
            float left = size + 32f;
            p.title = UIFactory.Text(body.transform, "Titre", heading, TextRole.Label, UITheme.Ink, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(left, -16f), new Vector2(textWidth - 4f, 70f));
            p.title.font = UITheme.DisplayFont;
            p.title.fontSize = size >= 140f ? 30f : 25f;
            p.title.lineSpacing = -14f;
            p.caption = UIFactory.Text(body.transform, "Adresse", "", TextRole.Caption, UITheme.InkSoft, TextAlignmentOptions.BottomLeft, new Vector2(0f, 0f), new Vector2(left, 14f), new Vector2(textWidth - 4f, 54f));
            p.caption.fontSize = 18f;
            p.Refresh();
            return p;
        }

        /// <summary>
        /// Carte de la maquette : fond crème arrondi (22), QR blanc, titre en Fredoka, « Scanne le code · Partie CODE »,
        /// et (accueil) les pastilles « ● J1 », « ▲ J2 »… des joueurs connectés puis « + N places ».
        /// Le code est grand (240 sur l'accueil, 164 au choix, pour une image de 1080) : à 132 et 92, il faisait 6 à 7 cm sur une télé de
        /// 55 pouces, et il fallait se lever pour le scanner. Au choix, les textes passent dessous (carte haute, posée sur la barre).
        /// Le coin haut gauche est donné en coordonnées de la maquette (voir <see cref="DesignKit.Box"/>).
        /// </summary>
        public static JoinQrPanel CreateCard(Transform parent, float x, float y, float qr, float textWidth, float titleSize, float captionSize,
            string heading, bool withChips, float padLeft, float gap, float padRight, float radius)
        {
            float pad = 14f;
            float w = withChips ? padLeft + qr + gap + textWidth + padRight : 236f, h = qr + pad * 2f + (withChips ? 0f : 44f + 14f - pad);
            var box = DesignKit.Box(parent, "QR_Rejoindre", x, y, w, h);
            var shadow = DesignKit.FillImg(box, "Ombre", UISprites.SoftShadow(radius, 18f), DesignKit.A(DesignKit.Hex("02120F"), 0.42f), -18f);
            shadow.type = Image.Type.Sliced;
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -7f);
            var body = DesignKit.FillImg(box, "Fond", UISprites.Rounded(radius), DesignKit.Cream);
            body.type = Image.Type.Sliced;
            var p = box.gameObject.AddComponent<JoinQrPanel>();
            p.card = true;
            p.Group = UIFactory.Group(box);
            p.heading = heading;
            p.qrBack = DesignKit.Round(box, "Fond_QR", Color.white, qr > 110f ? 12f : 10f, padLeft, pad, qr, qr);
            p.offline = UIFactory.Icon(p.qrBack.transform, "Hors_Ligne", UIIcon.Keyboard, qr * 0.46f, UITheme.InkSoft, new Vector2(0.5f, 0.5f), Vector2.zero);
            var rt = UIFactory.Stretch(p.qrBack.transform, "QR", qr > 110f ? 8f : 6f);
            p.image = rt.gameObject.AddComponent<RawImage>();
            p.image.raycastTarget = false;

            float left = withChips ? padLeft + qr + gap : (w - textWidth) * 0.5f;
            var column = DesignKit.Box(box, "Textes", left, 0f, textWidth, h);
            column.anchorMin = new Vector2(0f, 0f);
            column.anchorMax = new Vector2(0f, 1f);
            column.pivot = new Vector2(0f, 0.5f);
            column.anchoredPosition = new Vector2(left, 0f);
            column.sizeDelta = new Vector2(textWidth, 0f);
            // titre, légende et pastilles centrés verticalement (flex-direction: column, gap: 6)
            float titleH = titleSize * 1.2f, capH = captionSize * 1.35f, chipH = withChips ? 31f : 0f;
            float total = titleH + 6f + capH + 12f + chipH, line = withChips ? 6f : -2f;
            float top = withChips ? (h - total) * 0.5f : pad + qr + 2f;
            var align = withChips ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.Bottom;
            p.title = DesignKit.Text(column, "Titre", heading, true, titleSize, DesignKit.Ink, 0f, top, textWidth, titleH, align, false);
            p.caption = DesignKit.Text(column, "Adresse", "", false, captionSize, DesignKit.Muted, 0f, top + titleH + line, textWidth, capH, withChips ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Top);
            p.caption.textWrappingMode = TextWrappingModes.NoWrap;   // une seule ligne courte (pas d'ellipse : TMP effacerait la ligne trop haute)
            if (withChips) p.chips = DesignKit.Box(column, "Joueurs", 0f, top + titleH + 6f + capH + 12f, textWidth, chipH);
            p.Refresh();
            return p;
        }

        void Update()
        {
            if (chips) RefreshChips();
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 2f;
            Refresh();
        }

        void RefreshChips()
        {
            var session = GameSession.Instance;
            int humans = session ? Mathf.Clamp(session.HumanCount, 0, 4) : 0;
            if (humans == chipsShown) return;
            chipsShown = humans;
            for (int i = chips.childCount - 1; i >= 0; i--) Destroy(chips.GetChild(i).gameObject);
            float x = 0f;
            for (int i = 0; i < humans; i++)
                x += DesignKit.Pill(chips, "J" + (i + 1), DesignKit.Shapes[i] + " J" + (i + 1), x, 0f, 31f, 12f, 17f, DesignKit.Ink, DesignKit.Cream, false, 14f) + 8f;
            int free = 4 - humans;
            if (free > 0)
                DesignKit.Pill(chips, "Places", $"+ {free} {(free > 1 ? "places" : "place")}", x, 0f, 31f, 12f, 17f, DesignKit.Muted, DesignKit.Muted, true, 14f);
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
            title.text = url != null ? heading : card && !chips ? "Au clavier" : "Manettes indisponibles";
            string room = session && session.Phones ? session.Phones.RoomCode : "";
            if (card)
            {
                const string ink = "<color=#1D2E2B><b>";
                bool compact = !chips;
                caption.text = url == null ? (compact ? "Espace : jouer" : "Jouez au clavier")
                    : !string.IsNullOrEmpty(room) ? (compact ? $"Partie {ink}{room}</b></color>" : $"Scanne le code · Partie {ink}{room}</b></color>")
                    : compact ? $"{ink}{url.Replace("http://", "")}</b></color>"
                    : $"Même Wi-Fi · {ink}{url.Replace("http://", "")}</b></color>";
                return;
            }
            caption.text = url == null ? "Jouez au clavier"
                : !string.IsNullOrEmpty(room) ? $"Scannez avec votre téléphone\nPartie <color=#1D2E2B><b>{room}</b></color>"    // relais (navigateur)
                : $"Même Wi-Fi que la télé\n<color=#1D2E2B><b>{url.Replace("http://", "")}</b></color>";
        }
    }
}
