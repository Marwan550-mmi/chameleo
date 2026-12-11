using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Carte télé d'une épreuve, présentée par Caléane (à gauche, violette) : une phrase très courte, puis le caméléon utile et le
    /// bouton de son pouvoir, dessiné selon la manette de son joueur et qui s'enfonce en rythme. En bas au centre, au-dessus des portraits de l'équipe ; jamais envoyée aux téléphones.
    /// Un caméléon qui passe derrière la carte n'est pas caché : la carte devient translucide tant qu'il y est.
    /// </summary>
    public class TrialTeaserCard : MonoBehaviour
    {
        const float Width = 820f, Height = 116f, PortraitSize = 92f, KeySize = 64f, RightSide = 210f, VeiledAlpha = 0.35f, LowerSpeed = 7f, VeilSpeed = 10f;
        static readonly Vector2 Home = new Vector2(0f, 232f);

        RectTransform box, portraitSlot, heroSlot;
        Image key;
        TMP_Text keyText, keyIcon;
        CanvasGroup group, veil;
        readonly Vector3[] corners = new Vector3[4];
        Image body, accent;
        TMP_Text kicker, text;
        Coroutine running;

        public string Shown { get; private set; } = "";
        public int Count { get; private set; }

        const float BarHeight = 0.09f, BarSpeed = 3.2f;
        RectTransform topBar, bottomBar;
        float bars;
        TrialTeaser current;
        /// <summary>Bandes de cinéma (0 : absentes, 1 : en place).</summary>
        public float Bars => bars;

        static RectTransform Bar(RectTransform root, string name)
        {
            var r = UIFactory.Stretch(root, name);
            var image = r.gameObject.AddComponent<Image>();
            image.color = new Color(0.05f, 0.03f, 0.08f, 1f);
            image.raycastTarget = false;
            r.SetAsFirstSibling();                                        // sous le HUD et la carte
            return r;
        }

        /// <summary>Les bandes entrent et sortent avec le trailer, jamais pendant un simple coup d'œil.</summary>
        void Update()
        {
            if (!topBar) return;
            bool on = current && current.Playing && current.IsTrailer && (!TrailerCamera.Active || !TrailerCamera.Active.Ending);
            bars = Mathf.MoveTowards(bars, on ? 1f : 0f, BarSpeed * Time.unscaledDeltaTime);
            float h = BarHeight * Mathf.SmoothStep(0f, 1f, bars);
            topBar.anchorMin = new Vector2(0f, 1f - h);
            topBar.anchorMax = Vector2.one;
            bottomBar.anchorMin = Vector2.zero;
            bottomBar.anchorMax = new Vector2(1f, h);
            topBar.gameObject.SetActive(bars > 0f);
            bottomBar.gameObject.SetActive(bars > 0f);
        }

        public void Build(RectTransform root)
        {
            topBar = Bar(root, "Bande_Haut");
            bottomBar = Bar(root, "Bande_Bas");
            veilLayer = UIFactory.Stretch(root, "Teaser_Voile");          // opacité propre au voile, indépendante des entrées/sorties
            veil = UIFactory.Group(veilLayer);
            body = UIFactory.Surface(veilLayer, "Teaser_Epreuve", new Vector2(0.5f, 0f), Home, new Vector2(Width, Height), UITheme.Cream, Height * 0.5f);
            box = (RectTransform)body.transform.parent;
            group = UIFactory.Group(box);
            accent = UIFactory.Disc(body.transform, "Halo", PortraitSize + 18f, UITheme.Sun, new Vector2(0f, 0.5f), new Vector2(6f, 0f));
            portraitSlot = UIFactory.Node(body.transform, "Portrait", new Vector2(0f, 0.5f), new Vector2(15f, 0f), new Vector2(PortraitSize, PortraitSize));
            heroSlot = UIFactory.Node(body.transform, "Cameleon_Utile", new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(PortraitSize, PortraitSize));
            key = UIFactory.Disc(body.transform, "Bouton", KeySize, UITheme.Sun, new Vector2(1f, 0.5f), new Vector2(-22f, 0f));
            keyText = UIFactory.TextFill(key.transform, "Touche", "", TextRole.Heading, UITheme.Paper, TextAlignmentOptions.Center);
            keyText.fontSize = 34f;
            keyIcon = UIFactory.Icon(key.transform, "Icone", UIIcon.Lightning, 34f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            kicker = UIFactory.Text(body.transform, "Pouvoir", "", TextRole.Label, UITheme.Ink, TextAlignmentOptions.Left,
                                    new Vector2(0f, 1f), new Vector2(PortraitSize + 44f, -16f), new Vector2(Width - PortraitSize - 60f - RightSide, 30f));
            kicker.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            kicker.characterSpacing = 6f;
            kicker.textWrappingMode = TextWrappingModes.NoWrap;              // une seule ligne : le titre rétrécit plutôt que de chevaucher la phrase
            kicker.enableAutoSizing = true;
            kicker.fontSizeMax = kicker.fontSize;
            kicker.fontSizeMin = 13f;
            text = UIFactory.Text(body.transform, "Phrase", "", TextRole.Heading, UITheme.Ink, TextAlignmentOptions.Left,
                                  new Vector2(0f, 1f), new Vector2(PortraitSize + 44f, -46f), new Vector2(Width - PortraitSize - 60f - RightSide, 58f));
            text.fontSize = 30f;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;                                    // deux lignes au plus, sans déborder de la carte
            text.fontSizeMax = 30f;
            text.fontSizeMin = 21f;
            box.gameObject.SetActive(false);
            TrialTeaser.Started += OnStarted;
        }

        void OnDestroy() => TrialTeaser.Started -= OnStarted;

        /// <summary>Opacité de la carte (1 : pleine ; translucide en dernier recours), pour les tests.</summary>
        public float Opacity => veil ? veil.alpha : 1f;
        /// <summary>La carte est descendue au bas de l'écran pour ne pas cacher un caméléon.</summary>
        public bool Lowered => lowerK > 0.5f;
        /// <summary>Plus aucun caméléon caché : carte déplacée (et lisible), ou estompée si même en bas elle en cache un.</summary>
        public bool ClearsTeam => !box || !box.gameObject.activeInHierarchy || !HidesTeamAt(veilLayer.anchoredPosition.y) || Opacity < 0.5f;

        RectTransform veilLayer;
        float lowerK;

        /// <summary>
        /// La carte reste pleinement lisible : si elle cache un caméléon, elle glisse au bas de l'écran (au-dessus des portraits) ;
        /// elle ne s'estompe que si, même en bas, elle cache encore quelqu'un. La décision se prend à sa place d'origine : pas de va-et-vient.
        /// </summary>
        void LateUpdate()
        {
            if (!veil) return;
            bool active = box && box.gameObject.activeInHierarchy;
            float low = -(Home.y - UITheme.SafeMargin);
            bool homeHides = active && HidesTeamAt(0f);
            lowerK = Mathf.MoveTowards(lowerK, homeHides ? 1f : 0f, LowerSpeed * Time.unscaledDeltaTime);
            veilLayer.anchoredPosition = new Vector2(0f, Mathf.SmoothStep(0f, 1f, lowerK) * low);
            float target = homeHides && HidesTeamAt(low) ? VeiledAlpha : 1f;
            veil.alpha = Mathf.Lerp(veil.alpha, target, 1f - Mathf.Exp(-VeilSpeed * Time.unscaledDeltaTime));
        }

        /// <summary>Un caméléon (son corps) serait à l'écran derrière la carte placée à ce décalage vertical (unités du canevas).</summary>
        bool HidesTeamAt(float offset)
        {
            var cam = Camera.main;
            if (!cam) return false;
            box.GetWorldCorners(corners);                                     // canevas en superposition : coins en pixels d'écran
            float shift = (offset - veilLayer.anchoredPosition.y) * veilLayer.lossyScale.y;
            var area = Rect.MinMaxRect(corners[0].x, corners[0].y + shift, corners[2].x, corners[2].y + shift);
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                var p = cam.WorldToScreenPoint(c.Center);
                if (p.z > 0f && area.Contains(new Vector2(p.x, p.y))) return true;
            }
            return false;
        }

        void OnStarted(TrialTeaser teaser)
        {
            current = teaser;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Show(teaser));
        }

        IEnumerator Show(TrialTeaser teaser)
        {
            foreach (Transform child in portraitSlot) Destroy(child.gameObject);
            foreach (Transform child in heroSlot) Destroy(child.gameObject);
            var roster = CharacterRoster.Load();
            var caleane = roster ? roster.Get(CharacterId.Caleane) : null;
            var violet = caleane ? caleane.color : teaser.PowerColor;
            var ring = UIFactory.Portrait(portraitSlot, "Visage", caleane, PortraitSize, new Vector2(0.5f, 0.5f), Vector2.zero, 6f);
            var hero = ChameleonCharacter.Find(teaser.featured);
            var useful = UIFactory.Portrait(heroSlot, "Utile", teaser.Definition, PortraitSize * 0.86f, new Vector2(0.5f, 0.5f), Vector2.zero, 5f);
            // bouton du pouvoir : seulement si un joueur le tient (un bot n'a pas de bouton à presser)
            bool played = hero && hero.IsHuman;
            key.gameObject.SetActive(played);
            heroSlot.anchoredPosition = new Vector2(played ? -96f : -26f, 0f);
            string letter = CaleaGuide.PowerKey(hero);
            keyText.text = letter ?? "";
            keyIcon.gameObject.SetActive(letter == null);
            key.color = teaser.PowerColor;
            kicker.text = teaser.title;
            kicker.color = UITheme.Deep(teaser.PowerColor, 0.45f);
            text.text = teaser.line;
            Shown = teaser.line;
            Count++;
            box.gameObject.SetActive(true);
            UIMotion.Enter(group, new Vector2(0f, -30f), Home, UITheme.Slow);
            UIMotion.Pop(ring.transform, 0.6f, 0.45f, 0.12f);
            UIMotion.Pop(useful.transform, 0.6f, 0.45f, 0.35f);
            float hold = Mathf.Max(1.6f, teaser.IsTrailer ? teaser.Length - 0.4f : teaser.Length + 0.6f);
            float t = 0f;
            while (t < hold && !(teaser && teaser.Skipped))
            {
                t += Time.unscaledDeltaTime;
                float a = 0.25f + 0.2f * Mathf.Sin(t * 6f);
                accent.color = new Color(violet.r, violet.g, violet.b, a);
                float press = Mathf.Repeat(t, 0.9f) < 0.18f ? 0.82f : 1f;                 // le bouton s'enfonce : « appuie ici »
                key.transform.localScale = Vector3.one * Mathf.Lerp(key.transform.localScale.x, press, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
                yield return null;
            }
            UIMotion.Exit(group, new Vector2(0f, -20f), Home, UITheme.Base, () => box.gameObject.SetActive(false));
            Shown = "";
            running = null;
        }
    }
}
