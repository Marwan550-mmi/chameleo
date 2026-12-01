using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Navigation des menus au clavier et à la manette : mêmes touches partout (flèches ou ZQSD, Entrée, Échap),
    /// stick et croix avec répétition douce.
    /// </summary>
    public static class MenuInput
    {
        static float repeatAt;
        static Vector2Int heldDir;

        static Keyboard K => Keyboard.current;
        static Gamepad G => Gamepad.current;

        public static bool Up => Key(k => k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.zKey.wasPressedThisFrame) || Pad(0, 1);
        public static bool Down => Key(k => k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) || Pad(0, -1);
        public static bool Left => Key(k => k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame || k.qKey.wasPressedThisFrame) || Pad(-1, 0);
        public static bool Right => Key(k => k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) || Pad(1, 0);
        public static bool Confirm => Key(k => k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) || (G != null && G.buttonSouth.wasPressedThisFrame);
        public static bool Back => Key(k => k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) || (G != null && G.buttonEast.wasPressedThisFrame);
        public static bool Pause => Key(k => k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || (G != null && G.startButton.wasPressedThisFrame);

        static bool Key(Func<Keyboard, bool> f) => K != null && f(K);

        static int frame = -1;
        static Vector2Int fired;

        /// <summary>Croix ou stick de la manette, lus une fois par image, avec répétition après un court maintien.</summary>
        static bool Pad(int x, int y)
        {
            var f = Fired();
            return f != Vector2Int.zero && f.x == x && f.y == y;
        }

        static Vector2Int Fired()
        {
            if (frame == Time.frameCount) return fired;
            frame = Time.frameCount;
            fired = Vector2Int.zero;
            var g = G;
            if (g == null) return fired;
            var v = g.dpad.ReadValue() + g.leftStick.ReadValue();
            var dir = new Vector2Int(Mathf.Abs(v.x) > 0.55f ? (int)Mathf.Sign(v.x) : 0, Mathf.Abs(v.y) > 0.55f ? (int)Mathf.Sign(v.y) : 0);
            if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) dir.y = 0; else dir.x = 0;
            if (dir != heldDir) { heldDir = dir; repeatAt = Time.unscaledTime + 0.4f; fired = dir; }
            else if (dir != Vector2Int.zero && Time.unscaledTime >= repeatAt) { repeatAt = Time.unscaledTime + 0.14f; fired = dir; }
            return fired;
        }
    }

    /// <summary>
    /// Panneau Paramètres (accueil et pause) : volume des effets, volume de la musique, animations réduites.
    /// Les réglages s'appliquent immédiatement et sont conservés.
    /// </summary>
    public sealed class SettingsPanel
    {
        sealed class Row
        {
            public RectTransform box;
            public Image highlight;
            public TMP_Text value;
            public Image[] pips;
            public UIButton minus, plus, toggle;
        }

        public bool IsOpen { get; private set; }
        public event Action Closed;

        readonly RectTransform root;
        readonly CanvasGroup group;
        readonly Row[] rows = new Row[3];
        readonly UIButton back;
        int focus;

        public SettingsPanel(Transform parent)
        {
            var body = UIFactory.Surface(parent, "Parametres", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 600f), UITheme.Cream, UITheme.RadiusL);
            root = (RectTransform)body.transform.parent;
            root.pivot = new Vector2(0.5f, 0.5f);
            group = UIFactory.Group(root);
            group.blocksRaycasts = true;
            UIFactory.IconBadge(body.transform, "Icone", UIIcon.GearSix, 60f, UITheme.Jungle, UITheme.Sun, new Vector2(0f, 1f), new Vector2(44f, -40f));
            UIFactory.Text(body.transform, "Titre", "Paramètres", TextRole.Title, UITheme.Ink, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(124f, -44f), new Vector2(600f, 60f));
            rows[0] = VolumeRow(body.transform, 0, UIIcon.SpeakerHigh, "Effets sonores", () => UISettings.SfxVolume, v => { UISettings.SfxVolume = v; AudioManager.PlayUI(Sfx.UiSelect); });
            rows[1] = VolumeRow(body.transform, 1, UIIcon.MusicNotes, "Musique", () => UISettings.MusicVolume, v => UISettings.MusicVolume = v);
            rows[2] = ToggleRow(body.transform, 2, UIIcon.SneakerMove, "Animations réduites");
            back = UIButton.Create(body.transform, "Retour", "Retour", UIIcon.CaretLeft, UIButton.Kind.Primary, new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(300f, 76f));
            back.Clicked += Close;
            UIFactory.Text(body.transform, "Aide", "↑ ↓ choisir · ← → régler · Échap retour", TextRole.Caption, UITheme.InkSoft, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(760f, 30f));
            root.gameObject.SetActive(false);
        }

        Row MakeRow(Transform parent, int index, string icon, string label)
        {
            var r = new Row();
            r.box = UIFactory.Node(parent, "Ligne_" + index, new Vector2(0.5f, 1f), new Vector2(0f, -132f - index * 100f), new Vector2(780f, 88f));
            r.highlight = UIFactory.Panel(r.box, "Focus", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.WithAlpha(UITheme.Sun, 0f));
            r.highlight.sprite = UISprites.Rounded(UITheme.RadiusM);
            UIFactory.Icon(r.box, "Icone", icon, 34f, UITheme.Ink, new Vector2(0f, 0.5f), new Vector2(18f, 0f));
            UIFactory.Text(r.box, "Nom", label, TextRole.Body, UITheme.Ink, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(78f, 0f), new Vector2(330f, 60f));
            return r;
        }

        Row VolumeRow(Transform parent, int index, string icon, string label, Func<float> get, Action<float> set)
        {
            var r = MakeRow(parent, index, icon, label);
            r.minus = UIButton.Create(r.box, "Moins", null, UIIcon.CaretLeft, UIButton.Kind.Secondary, new Vector2(1f, 0.5f), new Vector2(-340f, 0f), new Vector2(56f, 56f));
            r.plus = UIButton.Create(r.box, "Plus", null, UIIcon.CaretRight, UIButton.Kind.Secondary, new Vector2(1f, 0.5f), new Vector2(-116f, 0f), new Vector2(56f, 56f));
            r.pips = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                r.pips[i] = UIFactory.Panel(r.box, "Niveau_" + i, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-326f + i * 15.5f, 0f), new Vector2(11f, 26f), UITheme.Ink);
                r.pips[i].sprite = UISprites.Rounded(4f);
            }
            r.value = UIFactory.Text(r.box, "Valeur", "", TextRole.Label, UITheme.Ink, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(100f, 40f));
            r.minus.Clicked += () => { set(Mathf.Round((get() - 0.1f) * 10f) / 10f); Refresh(); };
            r.plus.Clicked += () => { set(Mathf.Round((get() + 0.1f) * 10f) / 10f); Refresh(); };
            return r;
        }

        Row ToggleRow(Transform parent, int index, string icon, string label)
        {
            var r = MakeRow(parent, index, icon, label);
            r.toggle = UIButton.Create(r.box, "Choix", "Non", null, UIButton.Kind.Secondary, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(180f, 60f));
            r.toggle.Clicked += () => { UISettings.ReducedMotion = !UISettings.ReducedMotion; Refresh(); };
            return r;
        }

        public void Open()
        {
            IsOpen = true;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            UIMotion.Enter(group, new Vector2(0f, -30f), Vector2.zero, UITheme.Base);
            UIMotion.Pop(root, 0.94f, 0.3f);
            focus = 0;
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            AudioManager.PlayUI(Sfx.UiBack);
            UIMotion.Exit(group, new Vector2(0f, -20f), Vector2.zero, UITheme.Fast, () => root.gameObject.SetActive(false));
            Closed?.Invoke();
        }

        /// <summary>À appeler chaque image tant que le panneau est ouvert.</summary>
        public void Tick()
        {
            if (!IsOpen) return;
            if (MenuInput.Back) { Close(); return; }
            if (MenuInput.Up) { focus = (focus + 3) % 4; AudioManager.PlayUI(Sfx.UiMove); Refresh(); }
            if (MenuInput.Down) { focus = (focus + 1) % 4; AudioManager.PlayUI(Sfx.UiMove); Refresh(); }
            if (focus < 2 && (MenuInput.Left || MenuInput.Right))
                (MenuInput.Right ? rows[focus].plus : rows[focus].minus).Press();
            if (focus == 2 && (MenuInput.Left || MenuInput.Right || MenuInput.Confirm)) rows[2].toggle.Press();
            if (focus == 3 && MenuInput.Confirm) back.Press();
        }

        void Refresh()
        {
            float[] values = { UISettings.SfxVolume, UISettings.MusicVolume };
            for (int i = 0; i < 2; i++)
            {
                int n = Mathf.RoundToInt(values[i] * 10f);
                for (int p = 0; p < 10; p++) rows[i].pips[p].color = p < n ? UITheme.Jungle : UITheme.CreamShade;
                rows[i].value.text = UISettings.Percent(values[i]);
            }
            rows[2].toggle.SetLabel(UISettings.ReducedMotion ? "Oui" : "Non");
            for (int i = 0; i < 3; i++)
                UIMotion.Tint(rows[i].highlight, UITheme.WithAlpha(UITheme.Sun, focus == i ? 0.35f : 0f), UITheme.Fast);
            back.SetFocused(focus == 3);
        }
    }
}
