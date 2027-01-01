using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Jauges au-dessus de chaque caméléon (retour des tests joueurs de décembre 2026 : la jauge du camouflage, en bas près du
    /// portrait, passait inaperçue). L'information apparaît là où le joueur regarde, au moment où elle sert, puis s'efface :
    /// - camouflage : pastille œil barré + barre d'énergie qui se vide en temps réel ; blanche quand il est actif, orange qui clignote
    ///   quand l'énergie est faible, rouge avec un cadenas quand elle est épuisée ; invisible quand l'énergie est pleine et inutilisée ;
    /// - pouvoir : anneau de recharge à la couleur du caméléon, avec l'icône du pouvoir ; il pulse pendant l'effet, se remplit pendant
    ///   la recharge, puis s'allume « prêt » une seconde avant de disparaître.
    /// Sous les bulles de dialogue (calque inférieur), jamais sur les téléphones.
    /// </summary>
    public class CharacterGauges : MonoBehaviour
    {
        const float HeadHeight = 1.32f, Lift = 18f, BarWidth = 104f, BarHeight = 14f, Badge = 34f, Ring = 46f;
        const float ShowSpeed = 6f, ReadyHold = 1.3f, LowBlink = 3.2f, CallSize = 58f, CallBounce = 9f;

        public static CharacterGauges Instance { get; private set; }

        /// <summary>Fond des pastilles : vert profond, ou la teinte sombre du kit sur les maps 3 et 4 (nuit de cristal, bois).</summary>
        static Color Back => HudKit.Dressed && HudKit.DrawnBadges ? HudKit.Shade : UITheme.JungleDeep;

        class Widget
        {
            public ChameleonCharacter c;
            public RectTransform root, camo, power, call;
            public CanvasGroup group, camoGroup, powerGroup, callGroup;
            public float callUntil;
            public Image camoFill, camoBadge, ring;
            public TMP_Text camoIcon, powerIcon;
            public float readyUntil;
            public bool wasReady = true;
        }

        readonly List<Widget> widgets = new List<Widget>();
        RectTransform layer;

        /// <summary>Le caméléon a-t-il une jauge visible au-dessus de lui (tests) ?</summary>
        public bool Showing(ChameleonCharacter c, out bool camo, out bool power)
        {
            camo = power = false;
            foreach (var w in widgets)
            {
                if (w.c != c) continue;
                camo = w.camoGroup.alpha > 0.5f;
                power = w.powerGroup.alpha > 0.5f;
                return w.group.alpha > 0.5f;
            }
            return false;
        }

        public static CharacterGauges Ensure()
        {
            if (Instance) return Instance;
            var canvas = UIFactory.ScreenCanvas("Jauges_Personnages", 7);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            Instance = canvas.gameObject.AddComponent<CharacterGauges>();
            Instance.layer = (RectTransform)canvas.transform;
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Signale au-dessus du caméléon que la consigne s'adresse à lui (pastille de son pouvoir qui rebondit).</summary>
        public void Call(ChameleonCharacter c, float duration)
        {
            if (!c) return;
            if (Of(c) == null) Build(c);
            var w = Of(c);
            w.callUntil = Time.unscaledTime + duration;
            UIMotion.Pop(w.call, 0.5f, 0.35f);
        }

        /// <summary>Le caméléon est-il appelé en ce moment (tests) ?</summary>
        public bool Calling(ChameleonCharacter c)
        {
            var w = Of(c);
            return w != null && Time.unscaledTime < w.callUntil;
        }

        Widget Of(ChameleonCharacter c)
        {
            foreach (var w in widgets) if (w.c == c) return w;
            return null;
        }

        void Build(ChameleonCharacter c)
        {
            var col = c.Definition ? c.Definition.color : UITheme.Sun;
            var w = new Widget { c = c };
            w.root = UIFactory.Node(layer, "Jauges_" + c.name, new Vector2(0f, 0f), Vector2.zero, new Vector2(BarWidth + Badge + Ring + 24f, Ring));
            w.root.pivot = new Vector2(0.5f, 0f);
            w.group = UIFactory.Group(w.root);
            w.group.alpha = 0f;

            // camouflage : pastille + barre (à gauche)
            w.camo = UIFactory.Node(w.root, "Camouflage", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(BarWidth + Badge, Badge));
            w.camo.pivot = new Vector2(0f, 0.5f);
            w.camoGroup = UIFactory.Group(w.camo);
            var track = UIFactory.Panel(w.camo, "Piste", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(Badge * 0.6f, 0f), new Vector2(BarWidth, BarHeight + 6f), UITheme.WithAlpha(Back, 0.85f));
            track.sprite = UISprites.Rounded((BarHeight + 6f) * 0.5f);
            var fillBox = UIFactory.Stretch(track.transform, "Zone", 3f);
            w.camoFill = UIFactory.Panel(fillBox, "Energie", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, UITheme.Success);
            w.camoFill.sprite = UISprites.Rounded(BarHeight * 0.5f);
            w.camoFill.rectTransform.offsetMin = Vector2.zero;
            w.camoFill.rectTransform.offsetMax = Vector2.zero;
            w.camoBadge = UIFactory.Disc(w.camo, "Pastille", Badge, Back, new Vector2(0f, 0.5f), Vector2.zero);   // pivot = ancre : bord gauche
            w.camoIcon = UIFactory.Icon(w.camoBadge.transform, "Icone", UIIcon.EyeSlash, Badge * 0.58f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);

            // pouvoir : anneau de recharge (à droite)
            w.power = UIFactory.Node(w.root, "Pouvoir", new Vector2(1f, 0.5f), Vector2.zero, new Vector2(Ring, Ring));          // bord droit de la jauge
            w.powerGroup = UIFactory.Group(w.power);
            UIFactory.Disc(w.power, "Fond", Ring - 4f, UITheme.WithAlpha(Back, 0.88f), new Vector2(0.5f, 0.5f), Vector2.zero);
            UIFactory.RadialGauge(w.power, "Piste", Ring, 0.14f, UITheme.WithAlpha(col, 0.25f), new Vector2(0.5f, 0.5f), Vector2.zero);
            w.ring = UIFactory.RadialGauge(w.power, "Recharge", Ring, 0.14f, col, new Vector2(0.5f, 0.5f), Vector2.zero);
            w.powerIcon = UIFactory.Icon(w.power, "Icone", GameText.PowerIcon(c.Id), Ring * 0.44f, col, new Vector2(0.5f, 0.5f), Vector2.zero);
            // appel : « c'est à toi » — pastille du pouvoir à la couleur du caméléon et flèche qui rebondit au-dessus de lui
            w.call = UIFactory.Node(w.root, "Appel", new Vector2(0.5f, 1f), new Vector2(0f, 16f), new Vector2(CallSize, CallSize + 26f));
            w.call.pivot = new Vector2(0.5f, 0f);
            w.callGroup = UIFactory.Group(w.call);
            UIFactory.Disc(w.call, "Halo", CallSize + 14f, UITheme.WithAlpha(col, 0.35f), new Vector2(0.5f, 1f), new Vector2(0f, 7f));   // centré sur la pastille
            var disc = UIFactory.Disc(w.call, "Pastille", CallSize, col, new Vector2(0.5f, 1f), Vector2.zero);                  // en haut, la flèche dessous
            UIFactory.Icon(disc.transform, "Icone", GameText.PowerIcon(c.Id), CallSize * 0.55f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            UIFactory.Icon(w.call, "Fleche", UIIcon.CaretDown, 34f, col, new Vector2(0.5f, 0f), new Vector2(0f, -8f));
            w.camoGroup.alpha = 0f;
            w.powerGroup.alpha = 0f;
            w.callGroup.alpha = 0f;
            widgets.Add(w);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            bool hidden = !cam || TrailerCamera.Active || LevelDirector.Current && LevelDirector.Current.LevelFinished;
            foreach (var c in ChameleonCharacter.All)
                if (c && Of(c) == null) Build(c);
            float dt = Time.unscaledDeltaTime;
            for (int i = widgets.Count - 1; i >= 0; i--)
            {
                var w = widgets[i];
                if (!w.c) { Destroy(w.root.gameObject); widgets.RemoveAt(i); continue; }
                bool camo = UpdateCamouflage(w, dt);
                bool power = UpdatePower(w, dt);
                bool calling = Time.unscaledTime < w.callUntil;
                w.callGroup.alpha = Mathf.MoveTowards(w.callGroup.alpha, calling ? 1f : 0f, dt * ShowSpeed);
                if (calling && !UIMotion.Reduced) w.call.anchoredPosition = new Vector2(0f, 16f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * CallBounce);
                bool show = !hidden && !w.c.IsRespawning && (camo || power || calling);
                w.group.alpha = Mathf.MoveTowards(w.group.alpha, show ? 1f : 0f, dt * ShowSpeed);
                if (w.group.alpha > 0f && !hidden) Place(w, cam);
            }
        }

        bool UpdateCamouflage(Widget w, float dt)
        {
            var camo = w.c.Camouflage;
            bool show = camo && (w.c.IsCamouflaged || camo.Energy < 0.995f || camo.Locked);
            w.camoGroup.alpha = Mathf.MoveTowards(w.camoGroup.alpha, show ? 1f : 0f, dt * ShowSpeed);
            if (!camo) return false;
            w.camoFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(camo.Energy), 1f);
            bool blink = Mathf.Repeat(Time.unscaledTime * LowBlink, 1f) > 0.5f;
            // couleurs neutres (crème) : l'orange, le bleu, le vert et le violet restent réservés aux quatre caméléons
            w.camoFill.color = camo.Locked ? UITheme.Danger : camo.IsLow ? (blink ? UITheme.Alert : UITheme.Danger) : w.c.IsCamouflaged ? UITheme.Paper : UITheme.WithAlpha(UITheme.PaperSoft, 0.7f);
            w.camoBadge.color = camo.Locked ? UITheme.Danger : w.c.IsCamouflaged ? UITheme.Paper : Back;   // actif : pastille claire
            w.camoIcon.color = w.c.IsCamouflaged && !camo.Locked ? UITheme.Ink : UITheme.Paper;
            string glyph = camo.Locked ? UIIcon.Lock : UIIcon.EyeSlash;
            if (w.camoIcon.text != glyph) w.camoIcon.text = glyph;
            float pulse = w.c.IsCamouflaged && !UIMotion.Reduced ? 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            w.camoBadge.rectTransform.localScale = Vector3.one * pulse;
            return show;
        }

        bool UpdatePower(Widget w, float dt)
        {
            var p = w.c.Power;
            if (!p) { w.powerGroup.alpha = 0f; return false; }
            var col = w.c.Definition ? w.c.Definition.color : UITheme.Sun;
            bool ready = p.IsReady;
            if (ready && !w.wasReady)
            {
                w.readyUntil = Time.unscaledTime + ReadyHold;
                UIMotion.Pop(w.power, 0.75f, 0.3f);
            }
            w.wasReady = ready;
            bool show = p.IsActive || !ready || Time.unscaledTime < w.readyUntil;
            w.powerGroup.alpha = Mathf.MoveTowards(w.powerGroup.alpha, show ? 1f : 0f, dt * ShowSpeed);
            w.ring.fillAmount = p.IsActive ? 1f : 1f - p.CooldownNormalized;
            w.ring.color = p.IsActive ? Color.Lerp(col, UITheme.Paper, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)) : ready ? col : UITheme.WithAlpha(col, 0.7f);
            w.powerIcon.color = ready || p.IsActive ? col : UITheme.WithAlpha(col, 0.5f);
            return show;
        }

        void Place(Widget w, Camera cam)
        {
            var sp = cam.WorldToScreenPoint(w.c.Feet + Vector3.up * HeadHeight);
            if (sp.z < 0f) { w.group.alpha = 0f; return; }
            float scale = layer.lossyScale.x > 0f ? 1f / layer.lossyScale.x : 1f;
            var local = new Vector2(sp.x * scale, sp.y * scale + Lift);
            var size = layer.rect.size;
            float half = w.root.sizeDelta.x * 0.5f;
            local.x = Mathf.Clamp(local.x, UITheme.SafeMargin + half, size.x - UITheme.SafeMargin - half);
            local.y = Mathf.Clamp(local.y, UITheme.SafeMargin, size.y - UITheme.SafeMargin - w.root.sizeDelta.y);
            w.root.anchoredPosition = local;
            // une seule jauge visible : elle se recentre sur le caméléon
            bool camo = w.camoGroup.alpha > 0.01f, power = w.powerGroup.alpha > 0.01f;
            float shift = camo && !power ? Ring * 0.5f + 12f : !camo && power ? -(BarWidth + Badge) * 0.5f - 12f : 0f;
            w.camo.anchoredPosition = new Vector2(shift, 0f);
            w.power.anchoredPosition = new Vector2(-Ring * 0.5f + shift, 0f);
        }
    }
}
