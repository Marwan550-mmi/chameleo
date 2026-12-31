using System.Collections.Generic;
using Chameleo.Level02;
using Chameleo.Level04;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// « Utiliser la langue » et le logo du bouton Langue du téléphone : petite mention discrète, seulement quand la langue est indispensable et qu'un joueur humain est à portée.
    /// Les accroches portent la leur sous leur anneau (<see cref="AnchorMarkers"/>) ; celle-ci sert aux autres cas : la branche que
    /// Caléo abaisse, l'anneau de la tyrolienne, un ami tombé à l'eau. Une seule à la fois, rien pour un bot.
    /// Ligne de la tyrolienne tendue : « Sauter ici », à l'endroit exact où un saut accroche (rien ne le disait, et derrière Caléon il rate).
    /// </summary>
    public class TonguePrompt : MonoBehaviour
    {
        public const float FontSize = 20f, Height = 34f;
        const float ShowSpeed = 5f, Discreet = 0.85f, Below = 46f, Behind = -0.5f, BoardNear = 5f;
        static readonly Color Gold = new Color(1f, 0.8f, 0.28f);

        public static TonguePrompt Instance { get; private set; }
        /// <summary>Texte montré en ce moment, null si rien (tests).</summary>
        public string Shown => group && group.alpha > 0.4f ? text.text : null;

        RectTransform layer, chip;
        CanvasGroup group;
        TMP_Text text;
        Image logo;
        static Sprite logoSprite;
        BendableBranch[] branches;
        ZiplineStation[] ziplines;

        public static TonguePrompt Ensure()
        {
            if (Instance) return Instance;
            var canvas = UIFactory.ScreenCanvas("Mention_Langue", 6);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            Instance = canvas.gameObject.AddComponent<TonguePrompt>();
            Instance.Build((RectTransform)canvas.transform);
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Build(RectTransform root)
        {
            layer = root;
            var back = UIFactory.Panel(layer, "Mention", Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(200f, Height), UITheme.WithAlpha(UITheme.Ink, 0.72f));
            back.sprite = UISprites.Rounded(Height * 0.5f);
            chip = back.rectTransform;
            group = UIFactory.Group(chip);
            group.alpha = 0f;
            text = UIFactory.TextFill(chip, "Texte", "", TextRole.Caption, Gold, TextAlignmentOptions.Center, new Vector4(12f, 0f, 12f, 0f));
            text.font = UITheme.DisplayFont;
            text.fontSize = FontSize;
            logo = AddLogo(chip);
            branches = FindObjectsByType<BendableBranch>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            ziplines = FindObjectsByType<ZiplineStation>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        // ------------------------------------------------------------------ logo : celui du bouton Langue du téléphone (controller.html)

        const float LogoSize = 28f, Side = 13f, LogoGap = 8f;
        const int LogoPixels = 128;
        static readonly Color Pink = new Color32(0xFF, 0x8F, 0xB0, 255), Stroke = new Color32(0x1D, 0x2E, 0x2B, 255);

        public static Image AddLogo(RectTransform chip)
        {
            if (!logoSprite) logoSprite = DrawLogo();
            var img = UIFactory.Picture(chip, "Logo_Langue", logoSprite, new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(LogoSize, LogoSize));
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Largeur de la mention : le texte, puis le logo à droite (sans logo pour une note comme « 2/2 passés »).</summary>
        public static void Fit(RectTransform chip, TMP_Text text, Image logo, string label, bool withLogo)
        {
            float right = withLogo ? LogoSize + 4f + LogoGap : Side;
            text.margin = new Vector4(Side, 0f, right, 0f);
            text.text = label;
            logo.gameObject.SetActive(withLogo);
            chip.sizeDelta = new Vector2(text.GetPreferredValues(label, 4000f, 0f).x + Side + right + 2f, Height);
        }

        /// <summary>Rond rose et langue enroulée : le tracé SVG du téléphone (boîte de 24, trait de 2,4), dessiné une fois.</summary>
        static Sprite DrawLogo()
        {
            const float Box = 24f, Shown = 32f, Half = 1.2f, TipRadius = 2.5f;          // la boîte de 24 occupe les trois quarts du rond
            var line = new List<Vector2>();
            Curve(line, new Vector2(3f, 9f), new Vector2(6f, 9f), new Vector2(8f, 10f), new Vector2(10f, 12f));
            Curve(line, new Vector2(10f, 12f), new Vector2(12f, 14f), new Vector2(13f, 16f), new Vector2(17f, 16f));
            var tip = new Vector2(19f, 16f);
            var tex = new Texture2D(LogoPixels, LogoPixels, TextureFormat.RGBA32, true) { name = "Logo_Langue", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[LogoPixels * LogoPixels];
            float unit = Shown / LogoPixels;
            for (int y = 0; y < LogoPixels; y++)
                for (int x = 0; x < LogoPixels; x++)
                {
                    var fromCenter = new Vector2(x + 0.5f - LogoPixels * 0.5f, LogoPixels * 0.5f - y - 0.5f) * unit;   // y du SVG vers le bas
                    var p = fromCenter + Vector2.one * Box * 0.5f;
                    float d = Mathf.Abs(Vector2.Distance(p, tip) - TipRadius);
                    for (int i = 0; i + 1 < line.Count; i++) d = Mathf.Min(d, ToSegment(p, line[i], line[i + 1]));
                    var c = Color.Lerp(Stroke, Pink, Mathf.Clamp01((d - Half) / unit + 0.5f));
                    c.a = Mathf.Clamp01((Shown * 0.5f - fromCenter.magnitude) / unit);
                    pixels[y * LogoPixels + x] = c;
                }
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0f, 0f, LogoPixels, LogoPixels), new Vector2(0.5f, 0.5f), 100f);
        }

        static void Curve(List<Vector2> into, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            const int Parts = 12;
            for (int i = 0; i <= Parts; i++)
            {
                float t = i / (float)Parts, u = 1f - t;
                into.Add(u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d);
            }
        }

        static float ToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float k = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * k);
        }

        /// <summary>Sur un téléphone, le logo suffit ; au clavier et à la manette, la touche est écrite en plus.</summary>
        public static string Label(ChameleonCharacter c)
        {
            bool key = c.ActiveKind == ControllerKind.Keyboard || c.ActiveKind == ControllerKind.Gamepad;
            return key ? $"Utiliser la langue ({CaleaGuide.ControlName(c, CaleaGuide.Control.Tongue)})" : "Utiliser la langue";
        }

        public static string JumpLabel(ChameleonCharacter c)
        {
            bool key = c.ActiveKind == ControllerKind.Keyboard || c.ActiveKind == ControllerKind.Gamepad;
            return key ? $"Sauter ici ({CaleaGuide.ControlName(c, CaleaGuide.Control.Jump)})" : "Sauter ici";
        }

        /// <summary>L'accroche est devant lui sur le chemin de l'épreuve en cours : debout au bord, il ne passera pas sans sa langue.</summary>
        public static bool NeededToPass(ChameleonCharacter c, Vector3 at)
        {
            if (c.State != CharacterState.Normal || !c.Motor.IsGrounded || c.Tongue.IsBusy) return false;
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            if (!zone) return true;
            return !zone.IsComplete && !zone.IsPastExit(c) && Vector3.Dot(at - c.Feet, zone.exitLine ? zone.exitLine.forward : Vector3.forward) > Behind;
        }

        static bool Reaches(ChameleonCharacter c, Vector3 at) => Vector3.Distance(c.Mouth, at) <= c.Stats.tongueRange;

        bool Find(out ChameleonCharacter who, out Vector3 at, out bool jump)
        {
            jump = false;
            who = null;
            at = default;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || !c.IsHuman || c.IsRespawning || c.State != CharacterState.Normal || c.Tongue.IsBusy) continue;
                who = c;
                foreach (var friend in ChameleonCharacter.All)
                    if (friend && friend.State == CharacterState.InWater && friend.CanBeTargetedBy(c) && Reaches(c, at = friend.AttachPoint)) return true;
                foreach (var z in ziplines)
                {
                    if (!z || !z.isActiveAndEnabled) continue;
                    if (z.CanBeTargetedBy(c) && Reaches(c, at = z.AttachPoint)) return true;
                    if (z.LineReady && !z.Rider && z.Holder.Owner != c && Vector3.Distance(c.Feet, at = z.BoardPoint) < BoardNear) return jump = true;
                }
                if (c.Id != CharacterId.Caleo) continue;
                foreach (var b in branches)
                    if (b && b.isActiveAndEnabled && b.CanBeTargetedBy(c) && Reaches(c, at = b.AttachPoint)) return true;
            }
            return false;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            ChameleonCharacter who = null;
            Vector3 at = default;
            bool jump = false;
            bool on = cam && !TrailerCamera.Active && !(LevelDirector.Current && LevelDirector.Current.LevelFinished) && Find(out who, out at, out jump);
            var sp = on ? cam.WorldToScreenPoint(at) : Vector3.back;
            on &= sp.z > 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, on ? Discreet : 0f, Time.unscaledDeltaTime * ShowSpeed);
            if (!on) return;
            string label = jump ? JumpLabel(who) : Label(who);
            if (text.text != label) Fit(chip, text, logo, label, !jump);
            float scale = layer.lossyScale.x > 0f ? 1f / layer.lossyScale.x : 1f;
            chip.anchoredPosition = new Vector2(sp.x * scale, sp.y * scale - Below);
        }
    }
}
