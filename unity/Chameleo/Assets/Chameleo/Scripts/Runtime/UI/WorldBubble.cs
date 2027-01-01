using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    public enum BubbleKind { Hint, Dialogue, Alert, Success, Failure }

    /// <summary>
    /// Bulle au-dessus d'un objet ou d'un caméléon, dessinée à l'écran (taille constante, lisible sur la télévision, jamais hors
    /// de la zone de sécurité). Une famille de styles : réplique (crème cerclée de la couleur du personnage), indication (crème,
    /// liseré soleil, icône), alerte (pastille orange « ! » qui pulse), réussite (verte), échec (rouge doux).
    /// Une seule bulle par objet : la même phrase prolonge la bulle, une nouvelle phrase la remplace, jamais de pile.
    /// </summary>
    public class WorldBubble : MonoBehaviour
    {
        const float MaxTextWidth = 430f, Pad = 18f, AnnounceGap = 14f, PushSpeed = 14f, BubbleGap = 10f;
        const float ReadBase = 1.4f, ReadPerChar = 0.06f, ReadMax = 5.5f;        // temps de lecture sur la télévision (à 3 m, à plusieurs)
        static readonly System.Collections.Generic.List<Rect> placedNow = new System.Collections.Generic.List<Rect>();
        static int placedFrame = -1;
        static readonly Dictionary<Transform, WorldBubble> active = new Dictionary<Transform, WorldBubble>();
        static RectTransform layer;
        public static int ShownCount { get; private set; }
        public static string LastText { get; private set; }

        Transform anchor;
        float until, height;
        RectTransform rt, box;
        CanvasGroup group;
        Image body, ring, tail, tailRing, badge;
        TMP_Text text, icon, badgeIcon;
        bool closing, placed;
        float push;                       // descente (lissée) qui fait passer la bulle sous le titre du palier annoncé
        float lift;                       // montée (lissée) qui l'écarte d'une autre bulle déjà posée à cet endroit

        public string Message { get; private set; } = "";
        public bool IsAlert { get; private set; }
        public BubbleKind Kind { get; private set; }

        /// <summary>Indication (style soleil) — compatibilité des appels existants.</summary>
        public static WorldBubble Show(Transform anchor, string message, Color color, float duration, float height = 1.9f)
            => Open(anchor, message, color, duration, height, BubbleKind.Hint);

        public static WorldBubble Show(Transform anchor, string message, BubbleKind kind, Color color, float duration, float height = 1.9f)
            => Open(anchor, message, color, duration, height, kind);

        /// <summary>Réplique d'un caméléon, cerclée de sa couleur.</summary>
        public static WorldBubble Say(ChameleonCharacter c, string message, float duration = 1.8f)
            => c ? Open(c.transform, message, c.Definition.color, duration, 1.9f, BubbleKind.Dialogue) : null;

        public static WorldBubble ShowAlert(Transform anchor, float duration, float height = 1.6f)
            => Open(anchor, "!", UITheme.Alert, duration, height, BubbleKind.Alert);

        public static bool HasAlert(Transform anchor) => anchor && active.TryGetValue(anchor, out var b) && b && b.IsAlert && Time.time < b.until;

        /// <summary>Une bulle est encore affichée au-dessus de lui (un avertissement, un décompte).</summary>
        public static bool Speaking(Transform anchor) => anchor && active.TryGetValue(anchor, out var b) && b && !b.closing && Time.time < b.until;

        /// <summary>Bulle affichée dans le décor : sur quoi, de quel type, quel texte (contrôle « seule Caléa guide » dans les tests).</summary>
        public struct Record { public string anchor; public BubbleKind kind; public string text; }
        public static readonly System.Collections.Generic.List<Record> History = new System.Collections.Generic.List<Record>();

        static WorldBubble Open(Transform anchor, string message, Color color, float duration, float height, BubbleKind kind)
        {
            if (!anchor || string.IsNullOrEmpty(message)) return null;
            if (History.Count > 500) History.RemoveAt(0);
            History.Add(new Record { anchor = anchor.name, kind = kind, text = message });
            if (active.TryGetValue(anchor, out var b) && b && !b.closing && b.Message == message && b.Kind == kind && Time.time < b.until)
            {
                b.until = Mathf.Max(b.until, Time.time + duration);       // même message : on prolonge, sans nouvelle apparition
                return b;
            }
            if (kind != BubbleKind.Alert) duration = Mathf.Max(duration, ReadTime(message));
            ShownCount++;
            LastText = message;
            if (!b) b = Create(anchor);
            b.height = height;
            b.Set(message, color, duration, kind);
            return b;
        }

        /// <summary>Change les mots d'une bulle déjà affichée (compte à rebours), sans la faire réapparaître ni la prolonger.</summary>
        public void Reword(string message)
        {
            if (IsAlert || Message == message) return;
            Message = message;
            text.text = GameText.TintNames(message, true);
        }

        /// <summary>Durée minimale pour lire une bulle à plusieurs devant la télévision (selon sa longueur).</summary>
        public static float ReadTime(string message) => Mathf.Min(ReadMax, ReadBase + ReadPerChar * (message?.Length ?? 0));

        /// <summary>Cinématique de fin : le calque des bulles est caché (le calque appartient à la scène, il disparaît avec elle).</summary>
        public static void HideAll(bool hidden) => Layer().gameObject.SetActive(!hidden);

        static RectTransform Layer()
        {
            if (layer) return layer;
            var canvas = UIFactory.ScreenCanvas("Bulles", 8);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            layer = (RectTransform)canvas.transform;
            return layer;
        }

        static WorldBubble Create(Transform anchor)
        {
            var rt = UIFactory.Node(Layer(), "Bulle_" + anchor.name, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 80f));
            rt.pivot = new Vector2(0.5f, 0f);
            var b = rt.gameObject.AddComponent<WorldBubble>();
            b.anchor = anchor;
            b.rt = rt;
            b.group = UIFactory.Group(rt);
            // pointe (losange) sous la bulle, cerclée comme elle
            b.tailRing = UIFactory.Panel(rt, "Pointe_Contour", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(30f, 30f), Color.white);
            b.tailRing.sprite = UISprites.Rounded(5f);
            b.tailRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            b.body = UIFactory.Surface(rt, "Bulle", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 80f), UITheme.Cream, UITheme.RadiusM);
            b.box = (RectTransform)b.body.transform.parent;
            b.box.anchorMin = Vector2.zero;
            b.box.anchorMax = Vector2.one;
            b.box.sizeDelta = Vector2.zero;
            b.box.anchoredPosition = new Vector2(0f, 12f);
            b.ring = UIFactory.Ring(b.box, UITheme.RadiusM, 4f, Color.white);
            b.tail = UIFactory.Panel(rt, "Pointe", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 7f), new Vector2(22f, 22f), UITheme.Cream);
            b.tail.sprite = UISprites.Rounded(4f);
            b.tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            b.icon = UIFactory.Icon(b.body.transform, "Icone", UIIcon.Sparkle, 26f, UITheme.SunDeep, new Vector2(0f, 0.5f), new Vector2(Pad + 14f, 0f));
            b.text = UIFactory.TextFill(b.body.transform, "Texte", "", TextRole.Body, UITheme.Ink, TextAlignmentOptions.Center, new Vector4(Pad, 10f, Pad, 10f));
            b.badge = UIFactory.Disc(rt, "Alerte", 64f, UITheme.Alert, new Vector2(0.5f, 0f), new Vector2(0f, 4f));
            b.badgeIcon = UIFactory.Icon(b.badge.transform, "Icone", UIIcon.Warning, 34f, UITheme.Paper, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f));
            active[anchor] = b;
            return b;
        }

        void Set(string message, Color color, float duration, BubbleKind kind)
        {
            Message = message;
            Kind = kind;
            IsAlert = kind == BubbleKind.Alert;
            until = Time.time + duration;
            closing = false;

            bool alert = IsAlert;
            body.transform.parent.gameObject.SetActive(!alert);
            tail.gameObject.SetActive(!alert);
            tailRing.gameObject.SetActive(!alert);
            badge.gameObject.SetActive(alert);
            if (alert)
            {
                rt.sizeDelta = new Vector2(64f, 64f);
                AudioManager.PlayUI(Sfx.Alert, 0.25f);
            }
            else
            {
                Color fill = UITheme.Cream, edge = UITheme.Sun;
                string glyph = null;
                switch (kind)
                {
                    case BubbleKind.Dialogue: edge = color; break;
                    case BubbleKind.Hint: edge = UITheme.Sun; glyph = UIIcon.Sparkle; break;
                    case BubbleKind.Success: fill = UITheme.Tint(UITheme.Success, 0.18f); edge = UITheme.Success; glyph = UIIcon.CheckCircle; break;
                    case BubbleKind.Failure: fill = UITheme.Tint(UITheme.Danger, 0.14f); edge = UITheme.Danger; glyph = UIIcon.WarningCircle; break;
                }
                body.color = fill;
                tail.color = fill;
                ring.color = edge;
                tailRing.color = edge;
                icon.gameObject.SetActive(glyph != null);
                if (glyph != null) { icon.text = glyph; icon.color = kind == BubbleKind.Hint ? UITheme.SunDeep : edge; }
                message = GameText.TintNames(message, true);             // bulle claire : prénoms à la couleur de leur caméléon
                text.text = message;
                float left = glyph != null ? Pad + 34f : Pad;
                text.rectTransform.offsetMin = new Vector2(left, 10f);
                var pref = text.GetPreferredValues(message, MaxTextWidth, 0f);
                float w = Mathf.Min(pref.x, MaxTextWidth) + left + Pad + 4f;
                float h = text.GetPreferredValues(message, w - left - Pad, 0f).y + 22f;
                rt.sizeDelta = new Vector2(Mathf.Max(w, 96f), Mathf.Max(h, 56f) + 12f);
            }
            group.alpha = 0f;
            UIMotion.Fade(group, 1f, UITheme.Fast);
            UIMotion.Pop(rt, 0.7f, 0.32f);
            Place();
        }

        void LateUpdate()
        {
            if (!anchor) { Destroy(gameObject); return; }
            bool filmed = TrailerCamera.Active;                              // mini-trailer : la bulle attend son retour
            if (filmed) until += Time.deltaTime;
            box.localScale = filmed ? Vector3.zero : Vector3.one;
            if (!closing && Time.time > until) Close();
            if (IsAlert && !UIMotion.Reduced && !closing)
                badge.rectTransform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 7f));
            Place();
        }

        void Close()
        {
            closing = true;
            UIMotion.Scale(rt, 0.88f, UITheme.Fast, Ease.InCubic);
            UIMotion.Fade(group, 0f, UITheme.Fast, Ease.InCubic, 0f, () => { if (this) Destroy(gameObject); });
        }

        /// <summary>Position à l'écran : au-dessus de l'objet, gardée dans la zone de sécurité de la télévision.</summary>
        void Place()
        {
            var cam = Camera.main;
            if (!cam || !layer) return;
            var sp = cam.WorldToScreenPoint(anchor.position + Vector3.up * height);
            bool behind = sp.z < 0f;
            if (behind) { group.alpha = 0f; return; }
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, sp, null, out var local)) return;
            float target = Mathf.Max(Under(local, HUD.AnnounceArea), Under(local, HUD.ToastArea));
            push = placed ? Mathf.Lerp(push, target, 1f - Mathf.Exp(-PushSpeed * Time.unscaledDeltaTime)) : target;
            placed = true;
            local.y -= push;
            var half = layer.rect.size * 0.5f;
            float m = UITheme.SafeMargin;
            local.x = Mathf.Clamp(local.x, -half.x + m + rt.sizeDelta.x * 0.5f, half.x - m - rt.sizeDelta.x * 0.5f);
            local.y = Mathf.Clamp(local.y, -half.y + m + 140f, half.y - m - rt.sizeDelta.y - 110f);
            float clear = Clearance(local);
            lift = Mathf.Lerp(lift, clear, 1f - Mathf.Exp(-PushSpeed * Time.unscaledDeltaTime));
            local.y += lift;
            if (placedFrame != Time.frameCount) { placedFrame = Time.frameCount; placedNow.Clear(); }
            placedNow.Add(Area(local));
            rt.anchoredPosition = local;
        }

        /// <summary>
        /// Montée nécessaire pour ne chevaucher aucune bulle déjà posée à cette image (deux caméléons côte à côte : les bulles
        /// s'empilent au lieu de se recouvrir). 0 si la place est libre.
        /// </summary>
        float Clearance(Vector2 local)
        {
            if (placedFrame != Time.frameCount) return 0f;
            float up = 0f;
            for (int pass = 0; pass < 4; pass++)
            {
                var me = Area(local + Vector2.up * up);
                bool moved = false;
                foreach (var other in placedNow)
                    if (other.Overlaps(me)) { up = other.yMax + BubbleGap - local.y; moved = true; me = Area(local + Vector2.up * up); }
                if (!moved) break;
            }
            return up;
        }

        Rect Area(Vector2 local) => new Rect(local.x - rt.sizeDelta.x * 0.5f - BubbleGap * 0.5f, local.y, rt.sizeDelta.x + BubbleGap, rt.sizeDelta.y);

        /// <summary>
        /// Descente qui garde la bulle sous le titre du palier annoncé ou sous le message du milieu (texte sur texte : ni l'un ni l'autre ne se lit) ;
        /// 0 si elle ne le croise pas. La bulle reste au-dessus de son caméléon dès qu'ils s'en vont.
        /// </summary>
        float Under(Vector2 local, Rect area)
        {
            if (area.width <= 0f || area.height <= 0f) return 0f;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, new Vector2(area.xMin * Screen.width, area.yMin * Screen.height), null, out var lo)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, new Vector2(area.xMax * Screen.width, area.yMax * Screen.height), null, out var hi))
                return 0f;
            float halfWidth = rt.sizeDelta.x * 0.5f, top = local.y + rt.sizeDelta.y;            // pivot en bas au centre
            bool across = local.x + halfWidth > lo.x - AnnounceGap && local.x - halfWidth < hi.x + AnnounceGap;
            bool beside = top > lo.y - AnnounceGap && local.y < hi.y + AnnounceGap;
            return across && beside ? top - (lo.y - AnnounceGap) : 0f;
        }

        void OnDestroy()
        {
            if (anchor && active.TryGetValue(anchor, out var b) && b == this) active.Remove(anchor);
        }
    }
}
