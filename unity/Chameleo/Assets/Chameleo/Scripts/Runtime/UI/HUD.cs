using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Interface en jeu pour la télévision (1920 × 1080, marges de 48 px) :
    /// — en haut à gauche, l'objectif du groupe, unique (ObjectiveTracker) ;
    /// — en haut au centre, la bannière de réussite d'un palier ;
    /// — en haut à droite, le QR code pour rejoindre et la jauge d'affection ;
    /// — à droite, au plus trois messages (NotificationCenter), anti-doublon ;
    /// — en bas, les quatre caméléons (pouvoir, recharge, manette, état lisible) et, au-dessus, une indication courte pour les
    ///   joueurs humains quand elle apporte quelque chose de plus que l'objectif ;
    /// — l'écran de victoire de la map.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        class Chip
        {
            public ChameleonCharacter c;
            public Text controller, power, state;
            public Image ring, readyDot;
        }

        Transform root;
        RectTransform objectivePanel, banner, toasts, hintPanel;
        Text objectiveStep, objectiveTitle, objectiveText, bannerTitle, bannerLine, hintText;
        Image objectiveCheck, affectionFill;
        UIPop objectivePop, bannerPop, hintPop;
        float bannerUntil, hintSince;
        string shownHint = "";
        readonly List<Chip> chips = new List<Chip>();
        readonly List<(RectTransform rt, float until)> live = new List<(RectTransform, float)>();
        VictoryScreen victory;

        public int ObjectivePanelCount => objectivePanel ? 1 : 0;
        public string ObjectiveShown => objectiveTitle ? objectiveTitle.text : "";
        public bool VictoryShown => victory && victory.Shown;
        public int BannerCount { get; private set; }

        void Start()
        {
            var canvas = UIFactory.ScreenCanvas("HUD", 10, transform);
            root = canvas.transform;
            BuildObjective();
            BuildBanner();
            BuildCorner();
            toasts = UIFactory.Rect(root, "Messages", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-UITheme.SafeMargin, -340f), new Vector2(520f, 400f));
            BuildHint();
            gameObject.AddComponent<PauseMenu>();
            victory = gameObject.AddComponent<VictoryScreen>();
            victory.Build(root);
            ObjectiveTracker.Changed += OnObjective;
            ObjectiveTracker.Celebrated += OnCelebrated;
            NotificationCenter.Posted += OnNotice;
            GameEvents.LevelCompleted += OnLevelCompleted;
            GameEvents.CharacterFell += OnFell;
            GameEvents.CharacterRescued += OnRescued;
            if (ObjectiveTracker.Current == ObjectiveTracker.State.Active) OnObjective();
        }

        void OnDestroy()
        {
            ObjectiveTracker.Changed -= OnObjective;
            ObjectiveTracker.Celebrated -= OnCelebrated;
            NotificationCenter.Posted -= OnNotice;
            GameEvents.LevelCompleted -= OnLevelCompleted;
            GameEvents.CharacterFell -= OnFell;
            GameEvents.CharacterRescued -= OnRescued;
        }

        // ------------------------------------------------------------------ construction

        void BuildObjective()
        {
            var card = UITheme.Card(root, "Objectif", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(UITheme.SafeMargin, -UITheme.SafeMargin), new Vector2(780f, 150f));
            objectivePanel = (RectTransform)card.transform.parent;
            UIFactory.Panel(card.transform, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(8f, -28f), UITheme.Gold);
            objectiveStep = UIFactory.Label(card.transform, "Etape", "", 22, UITheme.Gold, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -26f), new Vector2(-60f, 30f), FontStyle.Bold);
            objectiveTitle = UIFactory.Label(card.transform, "Titre", "", 38, UITheme.Text, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -62f), new Vector2(-60f, 46f), FontStyle.Bold);
            objectiveText = UIFactory.Label(card.transform, "Consigne", "", 25, UITheme.TextSoft, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -110f), new Vector2(-60f, 60f));
            objectiveCheck = UITheme.Icon(card.transform, "Coche", UITheme.IconCheck, UITheme.Success, new Vector2(1f, 1f), new Vector2(-40f, -40f), 46f);
            objectiveCheck.enabled = false;
            objectivePop = UIPop.On(objectivePanel.gameObject);
            objectivePanel.gameObject.SetActive(false);
        }

        void BuildBanner()
        {
            var card = UITheme.Card(root, "Reussite", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(820f, 150f), new Color(0.08f, 0.14f, 0.1f, 0.92f));
            banner = (RectTransform)card.transform.parent;
            UITheme.Icon(card.transform, "Etoile", UITheme.IconStar, UITheme.Gold, new Vector2(0f, 0.5f), new Vector2(84f, 0f), 96f);
            bannerTitle = UIFactory.Label(card.transform, "Titre", "", 52, UITheme.Gold, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(76f, -6f), new Vector2(-170f, 0f), FontStyle.Bold);
            bannerLine = UIFactory.Label(card.transform, "Detail", "", 28, UITheme.Text, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(76f, 8f), new Vector2(-170f, 0f));
            bannerPop = UIPop.On(banner.gameObject);
            banner.gameObject.SetActive(false);
        }

        void BuildCorner()
        {
            JoinQrPanel.Create(root, new Vector2(1f, 1f), new Vector2(-UITheme.SafeMargin, -UITheme.SafeMargin), 130f, "Rejoindre");
            var aff = UITheme.Card(root, "Affection", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-UITheme.SafeMargin, -268f), new Vector2(300f, 52f), UITheme.NightSoft, 3f);
            UITheme.Icon(aff.transform, "Coeur", UITheme.IconHeart, new Color(1f, 0.45f, 0.6f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), 34f);
            UIFactory.Bar(aff.transform, "Jauge", new Vector2(22f, 0f), new Vector2(210f, 14f), new Color(1f, 1f, 1f, 0.12f), new Color(1f, 0.45f, 0.6f), out affectionFill);
        }

        void BuildHint()
        {
            var card = UITheme.Card(root, "Indication", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 178f), new Vector2(980f, 60f), UITheme.NightSoft, 3f);
            hintPanel = (RectTransform)card.transform.parent;
            UITheme.Icon(card.transform, "Info", UITheme.IconInfo, UITheme.Gold, new Vector2(0f, 0.5f), new Vector2(34f, 0f), 30f);
            hintText = UIFactory.Label(card.transform, "Texte", "", 26, new Color(1f, 0.93f, 0.7f), TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(30f, 0f), new Vector2(-80f, 0f));
            hintPop = UIPop.On(hintPanel.gameObject);
            hintPanel.gameObject.SetActive(false);
        }

        void BuildChips()
        {
            var list = new List<ChameleonCharacter>(ChameleonCharacter.All);
            list.Sort((a, b) => a.Id.CompareTo(b.Id));
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                var card = UITheme.Card(root, "Joueur_" + c.DisplayName, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2((i - 1.5f) * 440f, UITheme.SafeMargin - 12f), new Vector2(420f, 104f), UITheme.NightSoft, 4f);
                UIFactory.Panel(card.transform, "Couleur", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 6f), c.Definition.color);
                var chip = new Chip { c = c };
                var ringBack = UITheme.Icon(card.transform, "Pouvoir_Fond", UITheme.IconRing, new Color(1f, 1f, 1f, 0.15f), new Vector2(0f, 0.5f), new Vector2(52f, 3f), 72f);
                chip.ring = UITheme.Icon(card.transform, "Pouvoir_Recharge", UITheme.IconRing, c.Definition.color, new Vector2(0f, 0.5f), new Vector2(52f, 3f), 72f);
                chip.ring.type = Image.Type.Filled;
                chip.ring.fillMethod = Image.FillMethod.Radial360;
                chip.ring.fillOrigin = (int)Image.Origin360.Top;
                chip.readyDot = UITheme.Icon(card.transform, "Pret", UITheme.IconDot, c.Definition.color, new Vector2(0f, 0.5f), new Vector2(52f, 3f), 30f);
                // zones fixes, sans chevauchement : nom (haut gauche), manette (haut droite), pouvoir (bas gauche), état (bas droite)
                UIFactory.Label(card.transform, "Nom", c.DisplayName, 31, c.Definition.color, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(100f + 95f, -30f), new Vector2(190f, 40f), FontStyle.Bold);
                chip.controller = UIFactory.Label(card.transform, "Manette", "", 18, UITheme.TextSoft, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f - 65f, -26f), new Vector2(130f, 26f));
                chip.power = UIFactory.Label(card.transform, "Pouvoir", "", 20, UITheme.Text, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(100f + 105f, 26f), new Vector2(210f, 30f));
                chip.power.horizontalOverflow = HorizontalWrapMode.Overflow;
                chip.state = UIFactory.Label(card.transform, "Etat", "", 19, UITheme.Gold, TextAnchor.MiddleRight, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f - 55f, 26f), new Vector2(110f, 30f), FontStyle.Bold);
                chip.state.resizeTextForBestFit = true;
                chip.state.resizeTextMinSize = 13;
                chip.state.resizeTextMaxSize = 19;
                chips.Add(chip);
            }
        }

        // ------------------------------------------------------------------ objectif unique

        void OnObjective()
        {
            var t = ObjectiveTracker.Text;
            objectiveStep.text = ObjectiveTracker.IsFinale ? "FINALE" : $"PALIER {ObjectiveTracker.Index} / {ObjectiveTracker.Total}";
            objectiveTitle.text = t.title;
            objectiveText.text = t.instruction;
            objectiveCheck.enabled = false;
            objectivePanel.gameObject.SetActive(true);
            objectivePop.Show(0.85f, 0.4f);
            shownHint = "";
            hintPanel.gameObject.SetActive(false);
        }

        void OnCelebrated(string cheer)
        {
            objectiveCheck.enabled = true;
            if (ObjectiveTracker.IsFinale) return;                  // la finale a son propre écran de victoire
            bannerTitle.text = GameText.Cheer();
            bannerLine.text = string.IsNullOrEmpty(cheer) ? ObjectiveTracker.Text.title + " : réussi !" : cheer;
            banner.gameObject.SetActive(true);
            bannerPop.Show(0.6f, 0.45f);
            bannerUntil = Time.unscaledTime + 3.2f;
            BannerCount++;
            UIBurst.Spawn(banner, UITheme.Gold, 14);
        }

        // ------------------------------------------------------------------ messages

        void OnNotice(NotificationCenter.Notice n)
        {
            if (!toasts) return;
            var card = UITheme.Card(toasts, "Message", new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(520f, 78f), UITheme.Night, 3f);
            var rt = (RectTransform)card.transform.parent;
            UIFactory.Panel(card.transform, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(6f, 0f), n.color, false);
            var icon = n.kind == NoticeKind.Success ? UITheme.IconCheck : n.kind == NoticeKind.Alert || n.kind == NoticeKind.Failure ? UITheme.IconAlert : UITheme.IconInfo;
            UITheme.Icon(card.transform, "Icone", icon, n.color, new Vector2(0f, 0.5f), new Vector2(38f, 0f), 34f);
            var t = UIFactory.Label(card.transform, "Texte", n.text, 23, UITheme.Text, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(34f, 0f), new Vector2(-90f, -10f));
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 17;
            t.resizeTextMaxSize = 23;
            UIPop.On(rt.gameObject).Show(0.9f, 0.3f);
            live.Add((rt, Time.unscaledTime + (n.kind == NoticeKind.Alert ? 4f : 5f)));
            while (live.Count > 3) { if (live[0].rt) Destroy(live[0].rt.gameObject); live.RemoveAt(0); }
            Layout();
        }

        void Layout()
        {
            for (int i = 0; i < live.Count; i++)
                if (live[i].rt) live[i].rt.anchoredPosition = new Vector2(0f, -(live.Count - 1 - i) * 88f);
        }

        void OnFell(ChameleonCharacter c) =>
            NotificationCenter.Post(NoticeKind.Failure, $"{c.DisplayName} est tombé… {GameText.Retry()}", c.Definition.color, "chute:" + c.Id, 6f);

        void OnRescued(ChameleonCharacter saved, ChameleonCharacter rescuer) =>
            NotificationCenter.Post(NoticeKind.Success, rescuer ? $"{rescuer.DisplayName} a sauvé {saved.DisplayName} !" : $"{saved.DisplayName} est sauvé !", UITheme.Success, "sauvetage:" + saved.Id, 3f);

        void OnLevelCompleted()
        {
            banner.gameObject.SetActive(false);
            hintPanel.gameObject.SetActive(false);
            objectivePanel.gameObject.SetActive(false);
            victory.Show();
        }

        // ------------------------------------------------------------------ mise à jour

        void Update()
        {
            if (chips.Count == 0 && ChameleonCharacter.All.Count > 0 && root) BuildChips();
            foreach (var chip in chips) UpdateChip(chip);
            if (affectionFill) affectionFill.fillAmount = AffectionGauge.Value / AffectionGauge.Max;
            if (banner && banner.gameObject.activeSelf && Time.unscaledTime > bannerUntil)
            {
                var pop = banner.GetComponent<UIPop>();
                if (pop.Visible) pop.Hide(0.4f); else if (!pop.enabled) banner.gameObject.SetActive(false);
            }
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (!live[i].rt) { live.RemoveAt(i); continue; }
                if (Time.unscaledTime > live[i].until) { Destroy(live[i].rt.gameObject); live.RemoveAt(i); Layout(); }
            }
            UpdateHint();
        }

        void UpdateChip(Chip chip)
        {
            var c = chip.c;
            if (!c) return;
            chip.controller.text = GameText.Controller(c);
            var p = c.Power;
            chip.ring.fillAmount = p.IsActive ? p.ActiveRemaining / Mathf.Max(0.01f, p.Settings.duration) : 1f - p.CooldownNormalized;
            chip.readyDot.enabled = p.IsReady;
            string power = p.Settings.name.Length > 12 ? p.Settings.name.Split(' ')[0] : p.Settings.name;   // « Anticiper le danger » → « Anticiper »
            chip.power.text = p.IsActive ? $"{power} · actif" : p.IsReady ? $"{power} · prêt" : $"{power} · {p.CooldownRemaining:0} s";
            string state = GameText.StateLabel(c);
            chip.state.text = state;
            chip.state.color = c.State == CharacterState.InWater || c.IsRespawning ? UITheme.Danger : UITheme.Gold;
        }

        /// <summary>Indication pour les joueurs humains seulement, quand elle dit autre chose que l'objectif ; elle s'efface après 9 s.</summary>
        void UpdateHint()
        {
            var dir = LevelDirector.Current;
            var zone = dir ? dir.CurrentZone : null;
            string h = "";
            if (zone && ObjectiveTracker.Current == ObjectiveTracker.State.Active)
                foreach (var c in ChameleonCharacter.All)
                    if (c.IsHuman) { h = zone.HintFor(c) ?? ""; if (h.Length > 0) break; }
            if (h == ObjectiveTracker.Text.instruction) h = "";
            if (h != shownHint)
            {
                shownHint = h;
                hintSince = Time.unscaledTime;
                hintText.text = h;
                hintPanel.gameObject.SetActive(h.Length > 0);
                if (h.Length > 0) hintPop.Show(0.95f, 0.25f);
            }
            else if (h.Length > 0 && Time.unscaledTime - hintSince > 9f && hintPop.Visible) hintPop.Hide(0.5f);
        }
    }
}
