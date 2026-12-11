using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Carte télé d'un teaser d'épreuve : portrait du caméléon mis en avant, nom du pouvoir dans sa couleur, une phrase
    /// (quel pouvoir, pourquoi). En bas au centre, au-dessus des portraits de l'équipe ; jamais envoyée aux téléphones.
    /// Un caméléon qui passe derrière la carte n'est pas caché : la carte devient translucide tant qu'il y est.
    /// </summary>
    public class TrialTeaserCard : MonoBehaviour
    {
        const float Width = 1040f, Height = 136f, PortraitSize = 108f, VeiledAlpha = 0.35f, LowerSpeed = 7f, VeilSpeed = 10f;
        static readonly Vector2 Home = new Vector2(0f, 232f);

        RectTransform box, portraitSlot;
        CanvasGroup group, veil;
        readonly Vector3[] corners = new Vector3[4];
        Image body, accent;
        TMP_Text kicker, text;
        Coroutine running;

        public string Shown { get; private set; } = "";
        public int Count { get; private set; }

        public void Build(RectTransform root)
        {
            veilLayer = UIFactory.Stretch(root, "Teaser_Voile");          // opacité propre au voile, indépendante des entrées/sorties
            veil = UIFactory.Group(veilLayer);
            body = UIFactory.Surface(veilLayer, "Teaser_Epreuve", new Vector2(0.5f, 0f), Home, new Vector2(Width, Height), UITheme.Cream, Height * 0.5f);
            box = (RectTransform)body.transform.parent;
            group = UIFactory.Group(box);
            accent = UIFactory.Disc(body.transform, "Halo", PortraitSize + 18f, UITheme.Sun, new Vector2(0f, 0.5f), new Vector2(6f, 0f));
            portraitSlot = UIFactory.Node(body.transform, "Portrait", new Vector2(0f, 0.5f), new Vector2(15f, 0f), new Vector2(PortraitSize, PortraitSize));
            kicker = UIFactory.Text(body.transform, "Pouvoir", "", TextRole.Label, UITheme.Ink, TextAlignmentOptions.Left,
                                    new Vector2(0f, 1f), new Vector2(PortraitSize + 52f, -20f), new Vector2(Width - PortraitSize - 90f, 34f));
            kicker.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            kicker.characterSpacing = 6f;
            kicker.textWrappingMode = TextWrappingModes.NoWrap;              // une seule ligne : le titre rétrécit plutôt que de chevaucher la phrase
            kicker.enableAutoSizing = true;
            kicker.fontSizeMax = kicker.fontSize;
            kicker.fontSizeMin = 13f;
            text = UIFactory.Text(body.transform, "Phrase", "", TextRole.Heading, UITheme.Ink, TextAlignmentOptions.Left,
                                  new Vector2(0f, 1f), new Vector2(PortraitSize + 52f, -56f), new Vector2(Width - PortraitSize - 90f, 64f));
            text.fontSize = 32f;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;                                    // deux lignes au plus, sans déborder de la carte
            text.fontSizeMax = 32f;
            text.fontSizeMin = 22f;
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
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Show(teaser));
        }

        IEnumerator Show(TrialTeaser teaser)
        {
            foreach (Transform child in portraitSlot) Destroy(child.gameObject);
            var def = teaser.Definition;
            var ring = UIFactory.Portrait(portraitSlot, "Visage", def, PortraitSize, new Vector2(0.5f, 0.5f), Vector2.zero, 6f);
            accent.color = new Color(teaser.PowerColor.r, teaser.PowerColor.g, teaser.PowerColor.b, 0.35f);
            kicker.text = string.IsNullOrEmpty(teaser.title) ? teaser.PowerName : $"{teaser.title}  ·  {teaser.PowerName}";
            kicker.color = UITheme.Deep(teaser.PowerColor, 0.45f);
            text.text = teaser.line;
            Shown = teaser.line;
            Count++;
            box.gameObject.SetActive(true);
            UIMotion.Enter(group, new Vector2(0f, -30f), Home, UITheme.Slow);
            UIMotion.Pop(ring.transform, 0.6f, 0.45f, 0.12f);
            float hold = Mathf.Max(1.6f, teaser.duration + 0.6f);
            float t = 0f;
            while (t < hold)
            {
                t += Time.unscaledDeltaTime;
                float a = 0.25f + 0.2f * Mathf.Sin(t * 6f);
                accent.color = new Color(teaser.PowerColor.r, teaser.PowerColor.g, teaser.PowerColor.b, a);
                yield return null;
            }
            UIMotion.Exit(group, new Vector2(0f, -20f), Home, UITheme.Base, () => box.gameObject.SetActive(false));
            Shown = "";
            running = null;
        }
    }
}
