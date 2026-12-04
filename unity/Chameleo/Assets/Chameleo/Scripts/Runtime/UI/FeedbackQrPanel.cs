using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// QR code des avis des joueurs (site de collecte des retours) : le fichier fourni (Art/UI/Avis/qrcode_avis.svg), affiché
    /// tel quel à partir d'une image tirée de ce SVG (512 px, sans compression, contraste intact). Il n'est jamais généré ni modifié.
    /// Distinct du QR code de connexion des manettes (<see cref="JoinQrPanel"/>) : autre fonction, autre emplacement (bas gauche du
    /// menu principal, haut droit de l'écran de victoire).
    /// </summary>
    public class FeedbackQrPanel : MonoBehaviour
    {
        const string ImageResource = "Chameleo/Avis/qrcode_avis";
        static Texture2D texture;

        /// <summary>Image du QR code d'avis, chargée une fois (PNG lu tel quel : aucune compression de texture).</summary>
        public static Texture2D Image
        {
            get
            {
                if (texture) return texture;
                var asset = Resources.Load<TextAsset>(ImageResource);
                if (!asset) return null;
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "QR_Avis", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                if (!texture.LoadImage(asset.bytes)) { Destroy(texture); texture = null; }
                return texture;
            }
        }

        public static FeedbackQrPanel Create(Transform parent, Vector2 anchor, Vector2 position, float size)
        {
            var image = Image;
            if (!image)
            {
                Debug.LogWarning("[Chaméléo] QR code des avis introuvable (Resources/Chameleo/Avis)");
                return null;
            }
            const float textWidth = 250f;
            var body = UIFactory.Surface(parent, "QR_Avis", anchor, position, new Vector2(size + textWidth + 40f, size + 28f), UITheme.Cream, UITheme.RadiusM);
            var panel = body.transform.parent.gameObject.AddComponent<FeedbackQrPanel>();
            var white = UIFactory.Panel(body.transform, "Fond_QR", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(size, size), Color.white);
            white.sprite = UISprites.Rounded(UITheme.RadiusS);
            var qr = UIFactory.Stretch(white.transform, "QR", 6f).gameObject.AddComponent<RawImage>();
            qr.texture = image;
            qr.raycastTarget = false;
            float left = size + 32f;
            var title = UIFactory.Text(body.transform, "Titre", "Donnez-nous votre avis !", TextRole.Label, UITheme.Ink, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(left, -16f), new Vector2(textWidth - 4f, 90f));
            title.font = UITheme.DisplayFont;
            title.fontSize = size >= 160f ? 30f : 26f;
            title.lineSpacing = -14f;
            var caption = UIFactory.Text(body.transform, "Aide", "Scannez avec votre téléphone", TextRole.Caption, UITheme.InkSoft, TextAlignmentOptions.BottomLeft,
                new Vector2(0f, 0f), new Vector2(left, 14f), new Vector2(textWidth - 4f, 54f));
            caption.fontSize = 18f;
            return panel;
        }
    }
}
