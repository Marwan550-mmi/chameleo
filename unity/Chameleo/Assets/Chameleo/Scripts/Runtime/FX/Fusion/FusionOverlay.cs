using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Habillage écran de la cinématique de fusion : bandes de cinéma fines (sous le HUD : la jauge reste au premier plan), une
    /// courte phrase dans la bande du bas, le calque des étincelles de la jauge et l'éclair de lumière de l'impulsion.
    /// </summary>
    public class FusionOverlay : MonoBehaviour
    {
        const float BarHeight = 0.06f;               // part de la hauteur de l'écran, en haut et en bas

        RectTransform top, bottom;
        Image flash;
        TMP_Text caption;
        CanvasGroup captionGroup;
        float bar, barTarget;
        Coroutine captionRoutine;

        public RectTransform SparkLayer { get; private set; }
        public float Bars => bar;
        public string CaptionText => caption ? caption.text : "";

        public static FusionOverlay Create(Transform parent)
        {
            var go = new GameObject("Cinematique_Ecran");
            go.transform.SetParent(parent, false);
            var o = go.AddComponent<FusionOverlay>();
            o.Build();
            return o;
        }

        void Build()
        {
            var under = UIFactory.ScreenCanvas("Cinematique_Bandes", 9, transform);         // sous le HUD (10), au-dessus des bulles (8)
            under.GetComponent<GraphicRaycaster>().enabled = false;
            top = Band(under.transform, "Bande_Haut", true);
            bottom = Band(under.transform, "Bande_Bas", false);
            caption = UIFactory.TextFill(bottom, "Phrase", "", TextRole.Heading, UITheme.Paper, TextAlignmentOptions.Center, new Vector4(40f, 4f, 40f, 4f), TextFx.Shadow);
            caption.fontSize = 34f;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.raycastTarget = false;
            captionGroup = UIFactory.Group(caption);
            captionGroup.alpha = 0f;

            var over = UIFactory.ScreenCanvas("Cinematique_Lumiere", 12, transform);        // au-dessus du HUD, sous l'écran de victoire (30)
            over.GetComponent<GraphicRaycaster>().enabled = false;
            SparkLayer = (RectTransform)over.transform;
            var fgo = new GameObject("Eclair", typeof(RectTransform), typeof(Image));
            fgo.transform.SetParent(over.transform, false);
            var frt = (RectTransform)fgo.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.sizeDelta = Vector2.zero;
            flash = fgo.GetComponent<Image>();
            flash.raycastTarget = false;
            flash.color = new Color(1f, 0.97f, 0.9f, 0f);
            fgo.SetActive(false);
            Apply();
        }

        static RectTransform Band(Transform parent, string name, bool atTop)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.02f, 0.03f, 0.03f, 0.93f);
            img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.pivot = new Vector2(0.5f, atTop ? 1f : 0f);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        public void ShowBars(bool on) => barTarget = on ? BarHeight : 0f;

        void Update()
        {
            if (Mathf.Approximately(bar, barTarget)) return;
            bar = Mathf.MoveTowards(bar, barTarget, Time.deltaTime * BarHeight / 0.8f);
            Apply();
        }

        void Apply()
        {
            float k = bar / BarHeight;
            float h = BarHeight * k * k * (3f - 2f * k);
            top.anchorMin = new Vector2(0f, 1f - h);
            top.anchorMax = Vector2.one;
            bottom.anchorMin = Vector2.zero;
            bottom.anchorMax = new Vector2(1f, h);
            top.gameObject.SetActive(h > 0.0005f);
            bottom.gameObject.SetActive(h > 0.0005f);
        }

        /// <summary>Phrase courte dans la bande du bas (texte riche accepté), apparition et disparition en fondu.</summary>
        public void Say(string text, float hold)
        {
            if (captionRoutine != null) StopCoroutine(captionRoutine);
            captionRoutine = StartCoroutine(Caption(text, hold));
        }

        IEnumerator Caption(string text, float hold)
        {
            if (captionGroup.alpha > 0.01f)
                for (float a = captionGroup.alpha; a > 0f; a -= Time.deltaTime / 0.25f) { captionGroup.alpha = a; yield return null; }
            caption.text = text;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) { captionGroup.alpha = t / 0.5f; yield return null; }
            captionGroup.alpha = 1f;
            yield return new WaitForSeconds(hold);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) { captionGroup.alpha = 1f - t / 0.6f; yield return null; }
            captionGroup.alpha = 0f;
            captionRoutine = null;
        }

        /// <summary>Éclair de lumière plein écran (impulsion de la fusion) : montée très brève, retombée douce.</summary>
        public void Flash(float peak, float duration) => StartCoroutine(FlashRoutine(peak, duration));

        IEnumerator FlashRoutine(float peak, float duration)
        {
            flash.gameObject.SetActive(true);
            const float rise = 0.06f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float a = t < rise ? t / rise : 1f - (t - rise) / (duration - rise);
                flash.color = new Color(1f, 0.97f, 0.9f, peak * a * a);
                yield return null;
            }
            flash.color = new Color(1f, 0.97f, 0.9f, 0f);
            flash.gameObject.SetActive(false);
        }
    }
}
