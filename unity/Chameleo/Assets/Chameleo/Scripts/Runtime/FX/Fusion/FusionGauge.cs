using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// La jauge ATTACHEMENT pendant la cinématique de fusion : même place, même libellé. Elle devient
    /// un élément du récit : ses quatre segments s'allument aux couleurs des quatre caméléons (l'appel), son énergie part vers eux en
    /// étincelles, les couleurs se mélangent pendant la fusion, puis l'énergie arc-en-ciel du nouveau-né revient la remplir de lumière
    /// (état de récompense : dégradé qui défile, reflet, halo, emblème du lien qui tourne). Dès l'appel, elle se remplit jusqu'à 100 %
    /// (front lumineux qui court jusqu'au bout, gerbe d'étincelles quand elle est pleine), en même temps que la valeur de jeu.
    /// </summary>
    public class FusionGauge : MonoBehaviour
    {
        const float SparkTime = 1.05f, FillTime = 1.3f, FullBurst = 18;

        RectTransform sparks, box, fillRect, icon;
        Image halo, iconHalo, shine;
        readonly Image[] quarters = new Image[4];
        RawImage spectrum;
        Color[] family;
        Color iconBase = Color.white;
        float blend, lit, rewardAt = -1f, fullAt = -1f, iconTurn;
        static Texture2D spectrumTexture;

        public bool Ready => box && fillRect;
        public float Blend => blend;
        public bool Rewarded => rewardAt >= 0f;
        /// <summary>Part affichée de la jauge (1 : pleine).</summary>
        public float Shown => fillRect ? fillRect.anchorMax.x : 0f;
        public bool Full => fullAt >= 0f;

        public void Init(HUD hud, RectTransform sparkLayer, Color[] colors)
        {
            sparks = sparkLayer;
            family = colors;
            if (!hud) return;
            box = hud.AffectionBox;
            var fill = hud.AffectionFill;
            icon = hud.AffectionIcon;
            if (!box || !fill) return;
            fillRect = fill.rectTransform;

            halo = Img(box, "Halo_Fusion", UISprites.Glow, new Vector2(0.5f, 0.5f), Vector2.zero, box.rect.size + new Vector2(150f, 110f));
            halo.transform.SetAsFirstSibling();
            if (!fill.GetComponent<Mask>())                             // le dégradé épouse la forme arrondie de la jauge
                fill.gameObject.AddComponent<Mask>().showMaskGraphic = true; // (la jauge du kit Forêt, map 1, a déjà sa découpe)
            for (int i = 0; i < 4; i++)
            {
                quarters[i] = Img(fillRect, "Couleur_" + i, null, Vector2.zero, Vector2.zero, Vector2.zero);
                var rt = quarters[i].rectTransform;
                rt.anchorMin = new Vector2(i / 4f, 0f);
                rt.anchorMax = new Vector2((i + 1) / 4f, 1f);
                rt.sizeDelta = Vector2.zero;
                quarters[i].color = Alpha(colors[i], 0f);
            }
            var sgo = new GameObject("Arc_En_Ciel", typeof(RectTransform), typeof(RawImage));
            sgo.transform.SetParent(fillRect, false);
            spectrum = sgo.GetComponent<RawImage>();
            spectrum.texture = SpectrumTexture();
            spectrum.raycastTarget = false;
            var srt = spectrum.rectTransform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.sizeDelta = Vector2.zero;
            spectrum.color = new Color(1f, 1f, 1f, 0f);
            shine = Img(fillRect, "Reflet", UISprites.Glow, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(46f, 40f));
            shine.color = new Color(1f, 1f, 1f, 0f);
            if (icon)
            {
                iconHalo = Img(icon.parent, "Halo_Lien", UISprites.Glow, icon.anchorMin, icon.anchoredPosition, icon.sizeDelta * 2.1f);
                iconHalo.rectTransform.anchorMax = icon.anchorMax;
                iconHalo.rectTransform.pivot = icon.pivot;
                iconHalo.transform.SetSiblingIndex(icon.GetSiblingIndex());
                iconHalo.color = new Color(1f, 1f, 1f, 0f);
                var g = icon.GetComponent<Graphic>();
                if (g) iconBase = g.color;
            }
        }

        static Image Img(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        static Texture2D SpectrumTexture()
        {
            if (spectrumTexture) return spectrumTexture;
            spectrumTexture = new Texture2D(128, 1, TextureFormat.RGBA32, false) { name = "Jauge_Arc_En_Ciel", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
            for (int x = 0; x < 128; x++) spectrumTexture.SetPixel(x, 0, FusionFx.Spectrum(x / 128f));
            spectrumTexture.Apply(false, true);
            return spectrumTexture;
        }

        // ------------------------------------------------------------------ récit

        /// <summary>Appel : le segment de la couleur <paramref name="i"/> s'allume, l'emblème prend cette couleur.</summary>
        public void Call(int i)
        {
            if (!Ready || i < 0 || i >= 4) return;
            var q = quarters[i];
            Color c = family[i];
            UIMotion.Run(q, "appel", 0.35f, Ease.OutCubic, k => q.color = Alpha(c, k));
            UIMotion.Punch(box, 0.07f);
            lit = Mathf.Max(lit, (i + 1) / 4f);
            if (icon) { var g = icon.GetComponent<Graphic>(); if (g) g.color = Color.Lerp(iconBase, c, 0.85f); UIMotion.Punch(icon, 0.25f); }
        }

        /// <summary>Fusion : les quatre couleurs se fondent en un dégradé arc-en-ciel (0 → 1).</summary>
        public void SetBlend(float k)
        {
            blend = Mathf.Clamp01(k);
            if (!Ready) return;
            foreach (var q in quarters) q.color = Alpha(q.color, 1f - blend);
            spectrum.color = new Color(1f, 1f, 1f, blend);
        }

        /// <summary>Impulsion de la fusion : la jauge vibre.</summary>
        public void Pulse()
        {
            if (Ready) UIMotion.Punch(box, 0.16f, 0.4f);
        }

        /// <summary>Récompense : l'énergie du nouveau-né est arrivée, la jauge brille aux couleurs de l'arc-en-ciel.</summary>
        public void Reward()
        {
            if (!Ready) return;
            SetBlend(1f);
            rewardAt = Time.time;
            UIMotion.Punch(box, 0.2f, 0.45f);
            if (icon) UIMotion.Punch(icon, 0.35f, 0.5f);
            if (fullAt < 0f) StartCoroutine(FillUp());
        }

        /// <summary>Les quatre réunis : la jauge atteint réellement 100 % (valeur de jeu complétée au même instant).</summary>
        public void Complete()
        {
            if (Ready && fullAt < 0f) StartCoroutine(FillUp());
        }

        /// <summary>L'énergie arc-en-ciel remplit la jauge jusqu'au bout : un front de lumière court le long de la piste.</summary>
        IEnumerator FillUp()
        {
            var track = (RectTransform)fillRect.parent;
            float from = fillRect.anchorMax.x;
            var front = Img(track, "Front_Lumiere", UISprites.Glow, new Vector2(from, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            float nextSpark = 0f;
            for (float t = 0f; t < FillTime; t += Time.deltaTime)
            {
                float k = t / FillTime;
                float x = Mathf.Lerp(from, 1f, k * k * (3f - 2f * k));
                fillRect.anchorMax = new Vector2(x, 1f);
                front.rectTransform.anchorMin = front.rectTransform.anchorMax = new Vector2(x, 0.5f);
                front.color = Alpha(Color.Lerp(Color.white, FusionFx.Spectrum(x * 0.7f), 0.4f), Mathf.Sin(Mathf.Min(1f, k * 1.3f) * Mathf.PI * 0.5f));
                if (t >= nextSpark)
                {
                    nextSpark = t + 0.045f;
                    StartCoroutine(Spark(track, new Vector2(x, 0.5f), new Vector2(Random.Range(-40f, 10f), Random.Range(-70f, 70f)), FusionFx.Spectrum(x * 0.7f), 14f, 0.45f));
                }
                yield return null;
            }
            fillRect.anchorMax = Vector2.one;
            Destroy(front.gameObject);
            // pleine : éclat, gerbe d'étincelles tout le long de la jauge, l'emblème du lien tourne vite
            fullAt = Time.time;
            iconTurn -= 180f;
            UIMotion.Punch(box, 0.28f, 0.5f);
            if (icon) UIMotion.Punch(icon, 0.45f, 0.55f);
            for (int i = 0; i < FullBurst; i++)
            {
                float x = i / (FullBurst - 1f);
                float a = Random.Range(0f, Mathf.PI * 2f);
                var v = new Vector2(Mathf.Cos(a) * Random.Range(40f, 110f), Mathf.Sin(a) * Random.Range(60f, 150f));
                StartCoroutine(Spark(track, new Vector2(x, 0.5f), v, FusionFx.Spectrum(x * 0.85f), Random.Range(14f, 24f), Random.Range(0.6f, 0.9f)));
            }
        }

        /// <summary>Petite étincelle d'interface qui s'envole et s'éteint.</summary>
        IEnumerator Spark(RectTransform parent, Vector2 anchor, Vector2 velocity, Color color, float size, float life)
        {
            var img = Img(parent, "Etincelle_Jauge", UISprites.Glow, anchor, Vector2.zero, Vector2.one * size);
            var rt = img.rectTransform;
            for (float t = 0f; t < life && img; t += Time.deltaTime)
            {
                float k = t / life;
                rt.anchoredPosition = velocity * t + Vector2.down * (60f * t * t);
                rt.localScale = Vector3.one * (1f - k * 0.6f);
                img.color = Alpha(Color.Lerp(Color.white, color, Mathf.Min(1f, k * 3f)), (1f - k) * (1f - k));
                yield return null;
            }
            if (img) Destroy(img.gameObject);
        }

        void Update()
        {
            if (!Ready) return;
            float t = Time.time;
            float reward = rewardAt < 0f ? 0f : Mathf.Clamp01((t - rewardAt) / 0.6f);
            float flash = fullAt < 0f ? 0f : Mathf.Clamp01(1f - (t - fullAt) / 0.7f);      // éclat quand la jauge est pleine
            float energy = Mathf.Max(lit * 0.55f, blend * 0.75f, reward) + flash * 0.6f;
            Color glow = blend > 0.01f || reward > 0f ? FusionFx.Spectrum(t * 0.18f) : family[Mathf.Clamp(Mathf.CeilToInt(lit * 4f) - 1, 0, 3)];
            glow = Color.Lerp(glow, Color.white, flash * 0.6f);
            float breathe = 0.85f + 0.15f * Mathf.Sin(t * 3.2f);
            halo.color = Alpha(glow, energy * 0.75f * breathe);
            halo.rectTransform.localScale = Vector3.one * (1f + reward * 0.18f * breathe + flash * 0.35f);
            spectrum.uvRect = new Rect(-t * (0.12f + reward * 0.25f), 0f, 1f, 1f);
            if (reward > 0f)
            {
                float sweep = Mathf.Repeat((t - rewardAt) / 1.6f, 1f);
                var srt = shine.rectTransform;
                srt.anchorMin = srt.anchorMax = new Vector2(Mathf.Lerp(-0.1f, 1.1f, sweep), 0.5f);
                shine.color = new Color(1f, 1f, 1f, 0.75f * Mathf.Sin(sweep * Mathf.PI));
                iconTurn -= Time.deltaTime * Mathf.Lerp(220f, 40f, Mathf.Clamp01((t - rewardAt) / 2.5f));
                icon.localRotation = Quaternion.Euler(0f, 0f, iconTurn);
            }
            if (icon && iconHalo)
            {
                iconHalo.color = Alpha(glow, energy * 0.9f * breathe);
                if (blend > 0.5f) { var g = icon.GetComponent<Graphic>(); if (g) g.color = Color.Lerp(Color.white, FusionFx.Spectrum(t * 0.25f), 0.65f); }
            }
        }

        // ------------------------------------------------------------------ étincelles entre la jauge et la scène

        Vector2 GaugePoint()
        {
            Vector3 world = fillRect.TransformPoint(fillRect.rect.center);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(sparks, RectTransformUtility.WorldToScreenPoint(null, world), null, out var local);
            return local;
        }

        bool ScenePoint(Camera cam, Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            if (!cam) return false;
            Vector3 s = cam.WorldToScreenPoint(world);
            if (s.z <= 0f) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(sparks, s, null, out local);
        }

        /// <summary>Une comète de lumière part de la jauge vers un caméléon (suivi à l'écran pendant que la caméra bouge).</summary>
        public void SendTo(Transform target, Color color, float delay)
        {
            if (Ready && sparks && target) StartCoroutine(Comet(() => GaugePoint(), () => target ? (Vector3?)(target.position + Vector3.up * 0.55f) : null, color, delay, true));
        }

        /// <summary>L'énergie arc-en-ciel revient d'un point de la scène vers la jauge.</summary>
        public void ReceiveFrom(Vector3 world, float delay, float hue)
        {
            if (Ready && sparks) StartCoroutine(Comet(() => GaugePoint(), () => (Vector3?)world, FusionFx.Spectrum(hue), delay, false));
        }

        IEnumerator Comet(System.Func<Vector2> gauge, System.Func<Vector3?> scene, Color color, float delay, bool outward)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            var cam = Camera.main;
            const int parts = 4;
            var images = new Image[parts];
            for (int i = 0; i < parts; i++)
            {
                images[i] = Img(sparks, "Etincelle", UISprites.Glow, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * Mathf.Lerp(34f, 12f, i / (parts - 1f)));
                images[i].color = Alpha(Color.Lerp(color, Color.white, i == 0 ? 0.45f : 0f), 0f);
            }
            float bend = Random.Range(-160f, 160f);
            for (float t = 0f; t < SparkTime + 0.24f; t += Time.deltaTime)
            {
                var w = scene();
                if (w == null || !ScenePoint(cam, w.Value, out var sp)) break;
                Vector2 gp = gauge();
                Vector2 a = outward ? gp : sp, b = outward ? sp : gp;
                Vector2 ctrl = (a + b) * 0.5f + new Vector2(-(b - a).y, (b - a).x).normalized * bend + Vector2.down * 90f;
                for (int i = 0; i < parts; i++)
                {
                    float k = Mathf.Clamp01((t - i * 0.07f) / SparkTime);
                    float e = k * k * (3f - 2f * k);
                    Vector2 p = Vector2.Lerp(Vector2.Lerp(a, ctrl, e), Vector2.Lerp(ctrl, b, e), e);
                    images[i].rectTransform.anchoredPosition = p;
                    float alpha = Mathf.Clamp01(k * 6f) * Mathf.Clamp01((1f - k) * 5f + 0.2f) * (1f - i * 0.2f);
                    images[i].color = Alpha(images[i].color, k >= 1f ? 0f : alpha);
                }
                yield return null;
            }
            foreach (var img in images) if (img) Destroy(img.gameObject);
            if (!outward) UIMotion.Punch(box, 0.05f);
        }
    }
}
