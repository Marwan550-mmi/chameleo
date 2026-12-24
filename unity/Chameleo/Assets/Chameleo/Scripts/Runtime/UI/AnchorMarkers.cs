using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Repères des points d'accroche de la langue (tests joueurs de décembre 2026 : dans la grotte, les anneaux se perdaient parmi les
    /// cristaux et derrière les pics). Dessinés par-dessus le décor, donc jamais cachés :
    /// - de loin (un caméléon à moins de <see cref="SeeDistance"/> m) : petit anneau doré qui respire, « ici on peut s'accrocher » ;
    /// - à portée de langue : grand anneau qui bat, main qui agrippe, et pour un joueur humain l'étiquette de sa commande
    ///   (« Utiliser la langue », discret), seulement là où elle est indispensable pour avancer ; rien pour un bot.
    /// </summary>
    public class AnchorMarkers : MonoBehaviour
    {
        public const float SeeDistance = 16f;
        const float EdgeSide = 0.1f, EdgeLow = 0.25f, EdgeHigh = 0.9f, Small = 46f, Big = 78f, Grow = 8f, ShowSpeed = 5f, FarAlpha = 0.7f;
        static readonly Color Gold = new Color(1f, 0.8f, 0.28f), Shut = new Color(0.72f, 0.72f, 0.76f);

        public static AnchorMarkers Instance { get; private set; }

        class Marker
        {
            public TongueAnchor anchor;
            public RectTransform root, chip;
            public CanvasGroup group, chipGroup;
            public Image ring, halo, logo;
            public TMP_Text icon, chipText;
            public float size = Small;
        }

        readonly Dictionary<TongueAnchor, Marker> markers = new Dictionary<TongueAnchor, Marker>();
        readonly List<TongueAnchor> gone = new List<TongueAnchor>();
        RectTransform layer;

        public static AnchorMarkers Ensure()
        {
            if (Instance) return Instance;
            var canvas = UIFactory.ScreenCanvas("Reperes_Accroches", 6);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            Instance = canvas.gameObject.AddComponent<AnchorMarkers>();
            Instance.layer = (RectTransform)canvas.transform;
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>État du repère d'une accroche (tests) : visible, et à portée (grand anneau).</summary>
        public bool Shown(TongueAnchor a, out bool inReach)
        {
            inReach = false;
            if (!a || !markers.TryGetValue(a, out var m)) return false;
            inReach = m.size > (Small + Big) * 0.5f;
            return m.group.alpha > 0.4f;
        }

        /// <summary>Texte affiché sous le repère (commande, ou note de l'accroche fermée), null s'il est caché (tests).</summary>
        public string Chip(TongueAnchor a) => a && markers.TryGetValue(a, out var m) && m.group.alpha > 0.4f && m.chipGroup.alpha > 0.4f ? m.chipText.text : null;

        void Build(TongueAnchor a)
        {
            var m = new Marker { anchor = a };
            m.root = UIFactory.Node(layer, "Accroche_" + a.name, Vector2.zero, Vector2.zero, new Vector2(Small, Small));
            m.group = UIFactory.Group(m.root);
            m.group.alpha = 0f;
            m.halo = UIFactory.Disc(m.root, "Halo", Big, UITheme.WithAlpha(Gold, 0.22f), new Vector2(0.5f, 0.5f), Vector2.zero);
            m.halo.rectTransform.anchorMin = Vector2.zero;
            m.halo.rectTransform.anchorMax = Vector2.one;
            m.halo.rectTransform.sizeDelta = new Vector2(18f, 18f);
            m.ring = UIFactory.RadialGauge(m.root, "Anneau", Small, 0.15f, Gold, new Vector2(0.5f, 0.5f), Vector2.zero);
            m.ring.rectTransform.anchorMin = Vector2.zero;
            m.ring.rectTransform.anchorMax = Vector2.one;
            m.ring.rectTransform.sizeDelta = Vector2.zero;
            m.icon = UIFactory.Icon(m.root, "Main", UIIcon.HandGrabbing, Small * 0.5f, Gold, new Vector2(0.5f, 0.5f), Vector2.zero);
            var chipBack = UIFactory.Panel(m.root, "Commande", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(190f, 40f), UITheme.WithAlpha(UITheme.JungleDeep, 0.9f));
            chipBack.sprite = UISprites.Rounded(20f);
            m.chip = chipBack.rectTransform;
            m.chipGroup = UIFactory.Group(m.chip);
            m.chipGroup.alpha = 0f;
            m.chipText = UIFactory.TextFill(m.chip, "Texte", "", TextRole.Caption, Gold, TextAlignmentOptions.Center, new Vector4(12f, 0f, 12f, 0f));
            m.chipText.fontSize = TonguePrompt.FontSize;
            m.logo = TonguePrompt.AddLogo(m.chip);
            m.chipText.font = UITheme.DisplayFont;
            markers[a] = m;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            bool hidden = !cam || TrailerCamera.Active || LevelDirector.Current && LevelDirector.Current.LevelFinished;
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            foreach (var a in TongueAnchor.All)
                if (a && !markers.ContainsKey(a)) Build(a);
            gone.Clear();
            foreach (var pair in markers)
            {
                var a = pair.Key;
                var m = pair.Value;
                if (!a) { Destroy(m.root.gameObject); gone.Add(a); continue; }
                float d = a.Nearest(out var who, out bool reach);
                bool usable = a.active && a.isActiveAndEnabled;
                // accroche fermée à ce caméléon (la branche du palier 3 une fois deux passés) : cadenas gris, jamais « Utiliser la langue »
                bool shut = usable && who && !a.CanBeTargetedBy(who);
                string glyph = shut ? UIIcon.Lock : UIIcon.HandGrabbing;
                if (m.icon.text != glyph) m.icon.text = glyph;
                // fermée, à portée d'un joueur : la note dit pourquoi (« 2/2 passés »), au lieu de le laisser croire à une panne
                string note = shut && reach && usable && a.shutNote != null ? a.shutNote() : null;
                reach &= usable && !shut;
                bool near = usable && d <= SeeDistance;
                var sp = cam ? cam.WorldToScreenPoint(a.AttachPoint) : Vector3.back;
                bool onScreen = sp.z > 0f && sp.x > 0f && sp.x < Screen.width && sp.y > 0f && sp.y < Screen.height;
                // au bord du passage mais l'anneau est au-dessus de l'image : son repère reste au bord de l'écran, sinon rien ne dirait quoi faire
                if (!onScreen && sp.z > 0f && reach && who.IsHuman && TonguePrompt.NeededToPass(who, a.AttachPoint))
                {
                    sp = new Vector3(Mathf.Clamp(sp.x, Screen.width * EdgeSide, Screen.width * (1f - EdgeSide)), Mathf.Clamp(sp.y, Screen.height * EdgeLow, Screen.height * EdgeHigh), sp.z);
                    onScreen = true;
                }
                float target = hidden || !near || !onScreen ? 0f : reach ? 1f : FarAlpha;
                m.group.alpha = Mathf.MoveTowards(m.group.alpha, target, dt * ShowSpeed);
                if (m.group.alpha <= 0f) continue;

                float beat = UIMotion.Reduced ? 0f : reach ? Mathf.Sin(now * 6f) : Mathf.Sin(now * 1.6f);
                m.size = Mathf.MoveTowards(m.size, reach ? Big : Small, dt * 160f);
                float s = m.size + beat * (reach ? Grow : 3f);
                m.root.sizeDelta = new Vector2(s, s);
                m.icon.fontSize = s * 0.48f;
                Color tint = shut ? Shut : Gold;
                m.halo.color = UITheme.WithAlpha(tint, reach ? 0.3f + 0.12f * beat : 0.14f);
                m.ring.color = reach ? Color.Lerp(Gold, UITheme.Paper, 0.25f + 0.25f * beat) : tint;
                m.icon.color = tint;

                bool human = who && who.IsHuman && (note != null || reach && TonguePrompt.NeededToPass(who, a.AttachPoint));
                m.chipGroup.alpha = Mathf.MoveTowards(m.chipGroup.alpha, human ? 1f : 0f, dt * ShowSpeed);
                if (human)
                {
                    string label = note ?? TonguePrompt.Label(who);
                    m.chipText.color = note != null ? UITheme.Paper : Gold;     // la note se lit de loin ; seul le cadenas est gris
                    if (m.chipText.text != label)
                    {
                        m.chipText.text = label;
                        TonguePrompt.Fit(m.chip, m.chipText, m.logo, label, note == null);
                    }
                }
                float scale = layer.lossyScale.x > 0f ? 1f / layer.lossyScale.x : 1f;
                m.root.anchoredPosition = new Vector2(sp.x * scale, sp.y * scale);
            }
            foreach (var a in gone) markers.Remove(a);
        }
    }
}
