using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// HUD en jeu, organisé en quatre zones. Règle : rien ne reste à l'écran s'il n'aide pas à jouer.
    /// 1. Objectif (haut gauche) : une phrase et une icône ; le nouveau palier est annoncé au centre puis rangé ; la réussite
    ///    est validée sur place (coche, éclat, phrase courte), sans bannière qui masque le jeu.
    /// 2. Groupe : un point par palier sous l'objectif ; l'affection du groupe n'apparaît que lorsqu'elle change.
    /// 3. Équipe (bas, centre) : portraits, recharge du pouvoir en anneau, manette ou bot, état seulement s'il compte.
    /// 4. Notifications (droite) : deux au plus, qui partent seules. Le QR « Rejoindre » ne s'affiche qu'au début ou après une déconnexion.
    /// 5. Guide (bas, gauche) : Caléa avertit des dangers, Caléane donne les pistes (CaleaGuide, CaleaTutor, CaleaGuidePanel).
    ///    L'objectif du palier porte le portrait de Caléane : c'est elle qui aide à progresser.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        const float ToastWidth = HudForet.AlertWidth, HintLife = 8f;                 // messages : petite carte sur le côté droit, sous la jauge
        /// <summary>Un message est affiché : les répliques des caméléons attendent (pas de superposition).</summary>
        public static bool CenterBusy => Current && Current.toasts.Count > 0;
        const float AnnounceHold = 1.9f, CelebrateHold = 1.7f, ToastLife = 2.6f, M = UITheme.SafeMargin;

        public int BannerCount { get; private set; }
        public bool VictoryShown => victory && victory.Shown;
        public string ObjectiveShown { get; private set; } = "";
        /// <summary>Carte des teasers d'épreuve (télé uniquement).</summary>
        public TrialTeaserCard Teaser { get; private set; }

        RectTransform root;
        VictoryScreen victory;

        // zone 1 — objectif
        RectTransform objectiveBox, announceBox;
        CanvasGroup objectiveGroup, announceGroup;
        Image objectiveBody, objectiveBadge, objectivePortrait;
        TMP_Text objectiveIcon, objectiveText, announceKicker, announceTitle;
        Coroutine sequence;
        bool celebrating, pendingObjective, objectiveVisible;
        static readonly Vector2 ObjectiveHome = new Vector2(M, -M), 
            AnnounceHome = new Vector2(0f, -(TopAxis - HudForet.BannerSize.y * 0.5f));
        /// <summary>
        /// Ligne commune du haut de l'écran, identique sur les quatre maps : progression (bord gauche à la marge), annonce du palier
        /// (centrée) et jauge d'attachement (bord droit à la marge) ont leur milieu à cette hauteur.
        /// </summary>
        const float TopAxis = M + HudForet.GaugeAxis, ProgressHeight = 28f;

        // zone 2 — groupe
        RectTransform progressBox;
        readonly List<Graphic> dots = new List<Graphic>();
        TMP_Text shardText;
        CanvasGroup progressGroup, affectionGroup;
        Image affectionFill;
        RectTransform affectionIcon;
        float affectionTurn;
        bool dressed;                                                       // l'une des quatre maps : pièces de son habillage (HudKit, HudForet)
        HudForet.Gauge kitGauge;
        const float AffectionLabelGap = 6f, AffectionLabelHeight = 22f, AffectionBlock = 98f;          // libellé « ATTACHEMENT » sous la jauge ; place réservée aux notifications

        // zone 3 — équipe
        RectTransform teamBox;
        CanvasGroup teamGroup;
        readonly Vector3[] teamCorners = new Vector3[4];

        /// <summary>Part de l'écran (0 à 1) couverte par les portraits de l'équipe, vide s'ils sont cachés : la limite de cadrage garde les caméléons au-dessus.</summary>
        public static Rect TeamArea { get; private set; }

        /// <summary>Part de l'écran (0 à 1) couverte par le titre du palier pendant son annonce, vide sinon : les bulles passent dessous.</summary>
        public static Rect AnnounceArea { get; private set; }
        /// <summary>Emprise à l'écran (0 à 1) du message affiché au milieu ; les bulles passent dessous (jamais texte sur texte).</summary>
        public static Rect ToastArea { get; private set; }
        readonly List<Chip> chips = new List<Chip>();

        // zone 4 — notifications
        RectTransform toastLayer;
        readonly List<Toast> toasts = new List<Toast>();
        CanvasGroup toastVeil;                                               // map 1 : estompe le message central devant l'esprit plongeant
        const float ToastVeiled = 0.3f, KeepMargin = 24f, ToastDropStep = 40f, MaxToastDrop = 480f;
        static readonly Vector2 ToastHome = new Vector2(-M, -(M + AffectionBlock + 24f));
        float toastDrop;                                                     // descente en cours (unités du calque)
        NotificationCenter.Notice? heldNotice;                             // dernier message arrivé pendant l'annonce d'un palier

        CaleaGuidePanel guide;
        RectTransform arrows;
        readonly Dictionary<ChameleonCharacter, RectTransform> arrowOf = new Dictionary<ChameleonCharacter, RectTransform>();
        bool finished;

        sealed class Chip
        {
            public ChameleonCharacter c;
            public RectTransform box;
            public Image gauge, glow, portrait, device, state, camoTrack, camoFill;
            public CanvasGroup camoGroup, veil;
            public Graphic[] backs;                                            // fonds empilés sous le portrait
            public float coveredUntil;                                         // un caméléon est derrière (avec un court maintien : pas de clignotement)
            public TMP_Text deviceIcon, stateIcon;
            public bool wasReady = true;
            public string shownState;
            public PlayerTag player;
            public ControllerKind shownKind = (ControllerKind)(-1);
        }

        sealed class Toast
        {
            public RectTransform box;
            public CanvasGroup group;
            public float dieAt;
            public float height;
            public bool hint;
        }

        // ------------------------------------------------------------------ construction

        /// <summary>HUD de la partie en cours (cinématique de fin : la jauge d'attachement l'accompagne).</summary>
        public static HUD Current { get; private set; }
        public RectTransform Root => root;
        public RectTransform AffectionBox => affectionGroup ? (RectTransform)affectionGroup.transform : null;
        public Image AffectionFill => affectionFill;
        public RectTransform AffectionIcon => affectionIcon;

        void Start()
        {
            Current = this;
            var canvas = UIFactory.ScreenCanvas("HUD", 10, transform);
            root = (RectTransform)canvas.transform;
            UIFactory.EnsureEventSystem();
            dressed = HudKit.Dressed;
            BuildObjective();
            BuildGroup();
            teamBox = UIFactory.Node(root, "Equipe", new Vector2(0.5f, 0f), new Vector2(0f, M - 14f),
                                     dressed ? new Vector2(HudForet.BadgeSpacing * 4f, HudForet.BadgeHeight) : new Vector2(HudForet.BadgeSpacing * 4f, 150f + PlayerTag.Row));
            teamGroup = UIFactory.Group(teamBox);
            // messages sur le côté droit, sous la jauge d'attachement : jamais au milieu ni en haut, un seul à la fois
            toastLayer = UIFactory.Node(root, "Notifications", new Vector2(1f, 1f), ToastHome, new Vector2(ToastWidth, 200f));
            // plus de carte QR « Rejoindre » en jeu (retour de l'équipe, 18/12/2026) : grosse bulle à droite qui gênait, inutile
            // pendant la partie. On rejoint depuis l'accueil ou le menu pause (leurs cartes QR restent) ; une place libre est jouée par un bot.

            gameObject.AddComponent<PauseMenu>();
            victory = gameObject.AddComponent<VictoryScreen>();
            gameObject.AddComponent<DialogueDirector>();
            guide = CaleaGuidePanel.Create(root);
            CharacterGauges.Ensure();                                      // jauges au-dessus des caméléons (camouflage, pouvoir)
            TonguePrompt.Ensure();
            AnchorMarkers.Ensure();                                        // repères dorés des points d'accroche de la langue
            PowerSigns.EnsureAll();                                        // l'ordre des pouvoirs ne se lit qu'au sol (plus de panneau en haut)
            gameObject.AddComponent<CaleaTutor>();
            gameObject.AddComponent<CoopFeedback>();
            Teaser = gameObject.AddComponent<TrialTeaserCard>();
            Teaser.Build(root);
            arrows = UIFactory.Node(root, "Eloignes", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));

            ObjectiveTracker.Changed += OnObjectiveChanged;
            ObjectiveTracker.Celebrated += OnCelebrated;
            NotificationCenter.Posted += OnNotice;
            GameEvents.CharacterRescued += OnRescued;
            GameEvents.AffectionChanged += OnAffection;
            GameEvents.LevelCompleted += OnLevelCompleted;
            CaleaGuide.Spoken += OnCaleaSpoke;
            if (ObjectiveTracker.Current == ObjectiveTracker.State.Active) OnObjectiveChanged();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            TeamArea = Rect.zero;
            ObjectiveTracker.Changed -= OnObjectiveChanged;
            ObjectiveTracker.Celebrated -= OnCelebrated;
            NotificationCenter.Posted -= OnNotice;
            ColorShard.Collected -= OnShardFound;
            GameEvents.CharacterRescued -= OnRescued;
            GameEvents.AffectionChanged -= OnAffection;
            GameEvents.LevelCompleted -= OnLevelCompleted;
            CaleaGuide.Spoken -= OnCaleaSpoke;
        }

        void BuildObjective()
        {
            objectiveBody = UIFactory.Surface(root, "Objectif", new Vector2(0f, 1f), ObjectiveHome, new Vector2(640f, 84f), UITheme.Cream, 42f);
            objectiveBox = (RectTransform)objectiveBody.transform.parent;
            objectiveGroup = UIFactory.Group(objectiveBox);
            objectiveBadge = UIFactory.Disc(objectiveBody.transform, "Pastille", 60f, UITheme.Sun, new Vector2(0f, 0.5f), new Vector2(12f, 0f));
            objectiveIcon = UIFactory.Icon(objectiveBadge.transform, "Icone", UIIcon.Target, 32f, UITheme.Ink, new Vector2(0.5f, 0.5f), Vector2.zero);
            var roster = CharacterRoster.Load();
            objectivePortrait = UIFactory.Portrait(objectiveBadge.transform, "Portrait_Caleane", roster ? roster.characters[(int)CharacterId.Caleane] : null, 64f,
                                                   new Vector2(0.5f, 0.5f), Vector2.zero, 4f);
            objectiveText = UIFactory.TextFill(objectiveBody.transform, "Texte", "", TextRole.Heading, UITheme.Ink, TextAlignmentOptions.Left, new Vector4(88f, 4f, 30f, 4f));
            objectiveText.fontSize = 33f;
            objectiveText.textWrappingMode = TextWrappingModes.NoWrap;
            objectiveBox.gameObject.SetActive(false);

            if (dressed)                                                    // bandeau de l'habillage, étiquette posée dessus
            {
                announceBox = HudForet.BuildBanner(root, AnnounceHome, out announceKicker, out announceTitle);
                announceGroup = UIFactory.Group(announceBox);
                announceBox.gameObject.SetActive(false);
                return;
            }
            announceBox = UIFactory.Node(root, "Annonce", new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1500f, 170f));
            announceGroup = UIFactory.Group(announceBox);
            announceKicker = UIFactory.Text(announceBox, "Etape", "", TextRole.Label, UITheme.Sun, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1500f, 36f), TextFx.Shadow);
            announceKicker.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            announceKicker.characterSpacing = 10f;
            announceTitle = UIFactory.Text(announceBox, "Titre", "", TextRole.Display, UITheme.Paper, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(1500f, 110f), TextFx.Shadow);
            announceBox.gameObject.SetActive(false);
        }

        void BuildGroup()
        {
            progressBox = UIFactory.Node(root, "Progression", new Vector2(0f, 1f), dressed ? new Vector2(M, -(TopAxis - ProgressHeight * 0.5f)) : new Vector2(M + 22f, -M - 100f),
                                           new Vector2(420f, ProgressHeight));
            progressGroup = UIFactory.Group(progressBox);
            progressGroup.alpha = 0f;

            if (dressed)                                                    // jauge de l'habillage : emblème, nœud, remplissage, étoile
            {
                kitGauge = HudForet.BuildGauge(root, new Vector2(-M, -M), AffectionGauge.Value / AffectionGauge.Max);
                affectionGroup = UIFactory.Group(kitGauge.box);
                affectionGroup.alpha = 1f;
                affectionFill = kitGauge.fill;
                affectionIcon = kitGauge.knot;
                return;
            }
            var aff = UIFactory.Surface(root, "Affection", new Vector2(1f, 1f), new Vector2(-M, -M), new Vector2(250f, 54f), UITheme.WithAlpha(UITheme.Jungle, 0.85f), 27f, false);
            affectionGroup = UIFactory.Group(aff.transform.parent);
            affectionGroup.alpha = 1f;                                       // jauge permanente pendant toute la partie
            // emblème du lien : quatre queues de caméléon enroulées autour d'un même nœud (plus de cœur)
            var bond = UIFactory.Panel(aff.transform, "Lien", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(32f, 0f), new Vector2(42f, 42f), Color.white, false);
            bond.sprite = UISprites.Bond;
            bond.preserveAspect = true;
            affectionIcon = bond.rectTransform;
            var track = UIFactory.Panel(aff.transform, "Piste", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(62f, 0f), new Vector2(166f, 14f), UITheme.WithAlpha(UITheme.Paper, 0.18f));
            track.sprite = UISprites.Rounded(7f);
            affectionFill = UIFactory.Panel(track.transform, "Jauge", Vector2.zero, new Vector2(Mathf.Clamp01(AffectionGauge.Value / AffectionGauge.Max), 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, UITheme.Sun);
            affectionFill.sprite = UISprites.Rounded(7f);
            var label = UIFactory.Text(aff.transform.parent, "Libelle", "ATTACHEMENT", TextRole.Kicker, UITheme.Paper, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0f, -(AffectionLabelGap + AffectionLabelHeight)), new Vector2(250f, AffectionLabelHeight), TextFx.Shadow);   // pivot en bas : le libellé commence sous la jauge
            label.raycastTarget = false;
        }

        void BuildDots()
        {
            var dir = LevelDirector.Current;
            if (!dir || dots.Count > 0 || dir.zones == null || dir.zones.Length == 0) return;
            if (dressed)
            {
                dots.AddRange(HudForet.BuildProgress(progressBox, dir.zones.Length, ColorShard.CountHere > 0, out shardText));
                if (shardText)
                {
                    shardText.text = ShardLabel();
                    ColorShard.Collected += OnShardFound;
                }
                UIMotion.Fade(progressGroup, 1f, UITheme.Slow);
                return;
            }
            var back = UIFactory.Panel(progressBox, "Fond", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-12f, 0f),
                new Vector2(dir.zones.Length * 28f + 14f + (ColorShard.CountHere > 0 ? 84f : 0f), 32f), UITheme.WithAlpha(UITheme.JungleDeep, 0.6f));
            back.sprite = UISprites.Rounded(16f);
            for (int i = 0; i < dir.zones.Length; i++)
            {
                bool last = i == dir.zones.Length - 1;
                Graphic g = last
                    ? (Graphic)UIFactory.Icon(progressBox, "Finale", UIIcon.FlagCheckered, 26f, UITheme.Paper, new Vector2(0f, 0.5f), new Vector2(i * 28f - 4f, 0f))
                    : UIFactory.Disc(progressBox, "Palier_" + (i + 1), 16f, UITheme.Paper, new Vector2(0f, 0.5f), new Vector2(i * 28f, 0f));
                dots.Add(g);
            }
            if (ColorShard.CountHere > 0)                                  // éclats de couleur de la map : ◆ trouvés / 3
            {
                float x = dir.zones.Length * 28f + 4f;
                UIFactory.Icon(progressBox, "Eclats_Icone", UIIcon.Diamond, 22f, new Color(0.85f, 0.66f, 1f), new Vector2(0f, 0.5f), new Vector2(x, 0f));
                shardText = UIFactory.Text(progressBox, "Eclats", ShardLabel(), TextRole.Label, UITheme.Paper, TextAlignmentOptions.Left,
                    new Vector2(0f, 0.5f), new Vector2(x + 26f, 0f), new Vector2(58f, 30f));
                ColorShard.Collected += OnShardFound;
            }
            UIMotion.Fade(progressGroup, 1f, UITheme.Slow);
        }

        static string ShardLabel() => $"{ColorShard.FoundHere}/{ColorShard.PerMap}";

        void OnShardFound(ColorShard shard, int found)
        {
            if (!shardText) return;
            shardText.text = ShardLabel();
            shardText.transform.localScale = Vector3.one * 1.35f;            // petit sursaut, puis retour à la taille normale
            UIMotion.Scale(shardText.transform, 1f, UITheme.Slow, Ease.OutBack);
        }

        void RefreshDots(int index)
        {
            if (dressed) { HudForet.RefreshProgress(dots, index); return; }
            for (int i = 0; i < dots.Count; i++)
            {
                var g = dots[i];
                int n = i + 1;
                Color c = n < index ? UITheme.Sun : n == index ? UITheme.Paper : UITheme.WithAlpha(UITheme.Paper, 0.35f);
                UIMotion.Tint(g, c, UITheme.Base);
                UIMotion.Scale(g.transform, n == index ? 1.35f : 1f, UITheme.Base, Ease.OutBack);
            }
        }

        void BuildChips()
        {
            if (chips.Count > 0 || ChameleonCharacter.All.Count < 4) return;
            var list = new List<ChameleonCharacter>(ChameleonCharacter.All);
            list.Sort((a, b) => a.Id.CompareTo(b.Id));
            for (int i = 0; i < list.Count; i++)
            {
                var chip = BuildChip(list[i], i, list.Count);
                chip.veil = chip.box.gameObject.AddComponent<CanvasGroup>();
                chip.state.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;      // l'alerte d'un joueur en danger reste pleine
                chip.backs = System.Array.FindAll(chip.box.GetComponentsInChildren<Graphic>(true), g => System.Array.IndexOf(VeiledBacks, g.name) >= 0);
                chips.Add(chip);
            }
            UIMotion.Enter(teamGroup, new Vector2(0f, -40f), UITheme.Slow);
        }

        Chip BuildChip(ChameleonCharacter c, int i, int count)
        {
            if (dressed) return BuildKitChip(c, i, count);
            var def = c.Definition;
            var chip = new Chip { c = c };
            chip.box = UIFactory.Node(teamBox, "Joueur_" + c.DisplayName, new Vector2(0.5f, 0f), new Vector2((i - (count - 1) * 0.5f) * HudForet.BadgeSpacing, 0f), new Vector2(128f, 150f + PlayerTag.Row));
            chip.box.pivot = new Vector2(0.5f, 0f);
            chip.glow = UIFactory.Picture(chip.box, "Lueur", UISprites.Glow, new Vector2(0.5f, 1f), new Vector2(0f, 30f), new Vector2(180f, 180f));
            chip.glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            chip.glow.rectTransform.anchoredPosition = new Vector2(0f, -56f);
            chip.glow.color = UITheme.WithAlpha(def.color, 0f);
            var track = UIFactory.RadialGauge(chip.box, "Piste", 112f, 0.11f, UITheme.WithAlpha(UITheme.JungleDeep, 0.55f), new Vector2(0.5f, 1f), Vector2.zero);
            track.rectTransform.pivot = new Vector2(0.5f, 1f);
            chip.gauge = UIFactory.RadialGauge(chip.box, "Pouvoir", 112f, 0.11f, def.color, new Vector2(0.5f, 1f), Vector2.zero);
            chip.gauge.rectTransform.pivot = new Vector2(0.5f, 1f);
            chip.portrait = UIFactory.Portrait(chip.box, "Portrait", def, 92f, new Vector2(0.5f, 1f), new Vector2(0f, -10f), 3f);
            chip.portrait.rectTransform.pivot = new Vector2(0.5f, 1f);
            chip.portrait.color = UITheme.JungleDeep;
            chip.device = UIFactory.Disc(chip.portrait.transform, "Manette", 36f, UITheme.JungleDeep, new Vector2(1f, 0f), new Vector2(8f, -6f));
            chip.deviceIcon = UIFactory.Icon(chip.device.transform, "Icone", UIIcon.Robot, 20f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            chip.state = UIFactory.Disc(chip.portrait.transform, "Etat", 40f, UITheme.Info, new Vector2(1f, 1f), new Vector2(10f, 8f));
            chip.stateIcon = UIFactory.Icon(chip.state.transform, "Icone", UIIcon.Drop, 22f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            chip.state.gameObject.SetActive(false);
            var nameBack = UIFactory.Panel(chip.box, "Nom_Fond", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, PlayerTag.Row + 1f), new Vector2(118f, 28f), UITheme.WithAlpha(UITheme.JungleDeep, 0.62f));
            nameBack.sprite = UISprites.Rounded(14f);
            var label = UIFactory.TextFill(nameBack.transform, "Nom", c.DisplayName, TextRole.Caption, UITheme.Paper, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            nameBack.rectTransform.sizeDelta = new Vector2(Mathf.Max(70f, label.GetPreferredValues(c.DisplayName).x + 24f), 28f);
            chip.player = new PlayerTag(chip.box, HudForet.BadgeSpacing);
            // jauge du camouflage : visible seulement quand elle sert (camouflé, ou en recharge)
            chip.camoTrack = UIFactory.Panel(chip.box, "Camouflage", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, PlayerTag.Row + 36f), new Vector2(84f, 8f), UITheme.WithAlpha(UITheme.JungleDeep, 0.7f));
            chip.camoTrack.sprite = UISprites.Rounded(4f);
            chip.camoFill = UIFactory.Panel(chip.camoTrack.transform, "Energie", Vector2.zero, new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, UITheme.Paper);
            chip.camoFill.sprite = UISprites.Rounded(4f);
            chip.camoGroup = UIFactory.Group(chip.camoTrack);
            chip.camoGroup.alpha = 0f;
            return chip;
        }

        /// <summary>
        /// Badge de l'habillage : anneau à la couleur du caméléon (sa jauge de pouvoir, 112), portrait (86), point cerclé (manette) en bas
        /// à droite, plaque du prénom dessous. Uni sur les maps 1 et 2, dessiné sur la 3 (hexagone de cristal) et la 4 (rondin).
        /// </summary>
        Chip BuildKitChip(ChameleonCharacter c, int i, int count)
        {
            var def = c.Definition;
            var color = HudKit.Of(c.Id);
            var chip = new Chip { c = c };
            float ring = HudForet.Ring, centerY = -ring * 0.5f, thickness = HudForet.RingWidth / (ring * 0.5f);
            chip.box = UIFactory.Node(teamBox, "Joueur_" + c.DisplayName, new Vector2(0.5f, 0f), new Vector2((i - (count - 1) * 0.5f) * HudForet.BadgeSpacing, 0f),
                                      new Vector2(HudForet.BadgeWidth, HudForet.BadgeHeight));
            chip.box.pivot = new Vector2(0.5f, 0f);
            chip.glow = UIFactory.Picture(chip.box, "Lueur", UISprites.Glow, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(180f, 180f));
            chip.glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            chip.glow.rectTransform.anchoredPosition = new Vector2(0f, centerY);
            chip.glow.color = UITheme.WithAlpha(color, 0f);
            if (HudKit.DrawnBadges) chip.gauge = HudForet.DrawnRing(chip.box, c.Id);
            else
            {
                var track = UIFactory.RadialGauge(chip.box, "Piste", ring, thickness, UITheme.WithAlpha(color, 0.3f), new Vector2(0.5f, 1f), Vector2.zero);
                track.rectTransform.pivot = new Vector2(0.5f, 1f);
                chip.gauge = UIFactory.RadialGauge(chip.box, "Pouvoir", ring, thickness, color, new Vector2(0.5f, 1f), Vector2.zero);
                chip.gauge.rectTransform.pivot = new Vector2(0.5f, 1f);
                HudForet.CreamDisc(chip.box);
            }
            chip.portrait = UIFactory.Portrait(chip.box, "Portrait", def, 86f, new Vector2(0.5f, 1f), new Vector2(0f, -(ring - 86f) * 0.5f), 0f);
            chip.portrait.rectTransform.pivot = new Vector2(0.5f, 1f);
            chip.portrait.color = HudKit.Line;
            var under = chip.portrait.transform.Find("Masque");                // fond du portrait, comme dans la maquette
            if (under) under.GetComponent<Image>().color = HudKit.Line;
            if (HudKit.Hexagonal) HudForet.HexagonalPortrait(chip.portrait);
            var dot = UIFactory.Disc(chip.portrait.transform, "Manette_Contour", 33f, HudKit.Cream, new Vector2(0.5f, 0.5f), new Vector2(38f, -40f));
            chip.device = UIFactory.Disc(dot.transform, "Manette", 27f, HudKit.Shade, new Vector2(0.5f, 0.5f), Vector2.zero);
            chip.deviceIcon = UIFactory.Icon(chip.device.transform, "Icone", UIIcon.Robot, 16f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            chip.state = UIFactory.Disc(chip.portrait.transform, "Etat", 40f, UITheme.Info, new Vector2(1f, 1f), new Vector2(10f, 8f));
            chip.stateIcon = UIFactory.Icon(chip.state.transform, "Icone", UIIcon.Drop, 22f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            chip.state.gameObject.SetActive(false);
            HudForet.NamePlate(chip.box, c.DisplayName);
            chip.player = new PlayerTag(chip.box, HudForet.BadgeSpacing);
            // jauge du camouflage, entre l'anneau et la plaque : visible seulement quand elle sert (camouflé, ou en recharge)
            chip.camoTrack = UIFactory.Panel(chip.box, "Camouflage", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, PlayerTag.Row + 40f), new Vector2(84f, 8f), UITheme.WithAlpha(HudKit.Shade, 0.8f));
            chip.camoTrack.sprite = UISprites.Rounded(4f);
            chip.camoFill = UIFactory.Panel(chip.camoTrack.transform, "Energie", Vector2.zero, new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, UITheme.Paper);
            chip.camoFill.sprite = UISprites.Rounded(4f);
            chip.camoGroup = UIFactory.Group(chip.camoTrack);
            chip.camoGroup.alpha = 0f;
            return chip;
        }

        // ------------------------------------------------------------------ zone 1 : objectif

        void OnObjectiveChanged()
        {
            if (finished) return;
            if (celebrating) { pendingObjective = true; return; }
            Restart(ShowObjective());
        }

        void Restart(IEnumerator routine)
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = StartCoroutine(routine);
        }

        IEnumerator ShowObjective()
        {
            var step = ObjectiveTracker.Text;
            int index = ObjectiveTracker.Index, total = ObjectiveTracker.Total;
            bool finale = ObjectiveTracker.IsFinale;
            if (objectiveVisible) { HideObjective(); yield return new WaitForSecondsRealtime(UITheme.Fast); }

            BuildDots();
            RefreshDots(index);
            ObjectiveShown = step.title;                       // le titre du palier est à l'écran dès l'annonce
            announceKicker.text = finale ? "Finale" : $"Palier {index} sur {total}";
            announceTitle.text = step.title;
            announceBox.gameObject.SetActive(true);
            var place = AnnouncePlace();
            UIMotion.Enter(announceGroup, new Vector2(0f, -24f), place, UITheme.Slow);
            AudioManager.PlayUI(Sfx.UiObjective);
            yield return new WaitForSecondsRealtime(UIMotion.Reduced ? 1.3f : AnnounceHold);
            UIMotion.Exit(announceGroup, new Vector2(0f, 16f), place, UITheme.Base, () => announceBox.gameObject.SetActive(false));

            // le titre suffit : plus de consigne écrite à l'entrée d'une épreuve (indice sur le côté si l'équipe bloque, CaleaTutor)
            sequence = null;
        }

        /// <summary>
        /// Place du titre : en haut au centre, ou à gauche sous la progression quand le palier le demande (map 3, « Les deux piliers » : vu
        /// dans Chrome le 24/12, il couvrait l'anneau à viser et la tête d'un caméléon). Même durée d'affichage.
        /// </summary>
        Vector2 AnnouncePlace()
        {
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            if (!dressed || !zone || !zone.titleAside) return AnnounceHome;
            float half = ((RectTransform)announceBox.parent).rect.width * 0.5f;
            return new Vector2(M + HudForet.BannerSize.x * 0.5f - half, AnnounceHome.y - AsideDrop);
        }
        const float AsideDrop = 124f;

        void SetObjectiveText(string text)
        {
            objectiveText.text = text;
            float w = objectiveText.GetPreferredValues(text, 4000f, 0f).x + 88f + 34f;
            objectiveBox.sizeDelta = new Vector2(Mathf.Clamp(w, 380f, 1100f), 84f);
        }

        void HideObjective()
        {
            objectiveVisible = false;
            UIMotion.Exit(objectiveGroup, new Vector2(-30f, 0f), ObjectiveHome, UITheme.Fast, () => { if (!objectiveVisible) objectiveBox.gameObject.SetActive(false); });
        }

        void OnCelebrated(string cheer)
        {
            if (finished || ObjectiveTracker.IsFinale) return;     // la finale a son propre moment : l'écran de victoire
            BannerCount++;
            Restart(Celebrate(string.IsNullOrEmpty(cheer) ? GameText.Cheer() : cheer));
        }

        IEnumerator Celebrate(string cheer)
        {
            celebrating = true;
            announceBox.gameObject.SetActive(false);
            // réussite fêtée dans le décor (une gerbe à la couleur de chacun) et par le son : pas de texte
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning) FxFactory.Burst(FxKind.Confetti, c.Center, c.Definition.color, 0.7f);
            AudioManager.PlayUI(Sfx.PalierComplete, 0.8f);
            yield return new WaitForSecondsRealtime(UIMotion.Reduced ? 1.2f : CelebrateHold);
            HideObjective();
            yield return new WaitForSecondsRealtime(UITheme.Base);
            celebrating = false;
            sequence = null;
            if (pendingObjective && !finished)
            {
                pendingObjective = false;
                Restart(ShowObjective());
            }
        }

        // ------------------------------------------------------------------ zone 4 : notifications

        bool AnnounceShowing => announceBox && announceBox.gameObject.activeInHierarchy;

        void OnNotice(NotificationCenter.Notice n)
        {
            if (finished || n.kind == NoticeKind.Dialogue || n.kind == NoticeKind.Advice) return;
            if (AnnounceShowing) { heldNotice = n; return; }               // titre du palier à l'écran : le message attend (un texte à la fois)
            string glyph; Color color; Sfx sound;
            switch (n.kind)
            {
                case NoticeKind.Success: glyph = UIIcon.CheckCircle; color = UITheme.Success; sound = Sfx.UiToast; break;
                case NoticeKind.Alert: glyph = UIIcon.Warning; color = UITheme.Alert; sound = Sfx.Alert; break;
                case NoticeKind.Failure: glyph = UIIcon.ArrowCounterClockwise; color = UITheme.Danger; sound = Sfx.UiBack; break;
                case NoticeKind.Joined: glyph = UIIcon.DeviceMobile; color = UITheme.Info; sound = Sfx.UiJoin; break;
                case NoticeKind.Left: glyph = UIIcon.WifiSlash; color = UITheme.Alert; sound = Sfx.UiLeave; break;
                default: glyph = UIIcon.Info; color = UITheme.Info; sound = Sfx.UiToast; break;
            }
            Push(n.text, glyph, color);
            AudioManager.PlayUI(sound, 0.7f);
        }

        /// <summary>L'indice du palier (équipe bloquée) : petite carte « i » sur le côté. Faux si l'écran est pris : à redemander.</summary>
        public bool ShowHint(string text, float life = HintLife)
        {
            if (finished || string.IsNullOrEmpty(text) || AnnounceShowing || toasts.Count > 0) return false;
            Push(text, UIIcon.Info, UITheme.Info, HudForet.HintFont);
            toasts[0].hint = true;
            toasts[0].dieAt = Time.unscaledTime + life;
            AudioManager.PlayUI(Sfx.UiToast, 0.5f);
            return true;
        }

        public bool HintShown => toasts.Exists(t => t.hint);
        /// <summary>Opacité réelle de l'indice affiché (il s'éclaircit devant ce qu'il cache) ; 0 sans indice.</summary>
        public float HintOpacity => HintShown ? toasts.Find(t => t.hint).group.alpha * (toastVeil ? toastVeil.alpha : 1f) : 0f;

        /// <summary>L'équipe avance : l'indice s'en va tout de suite.</summary>
        public void HideHint()
        {
            for (int i = toasts.Count - 1; i >= 0; i--) if (toasts[i].hint) Dismiss(toasts[i]);
        }

        void OnRescued(ChameleonCharacter saved, ChameleonCharacter rescuer)
        {
            if (!saved) return;
            NotificationCenter.Post(NoticeKind.Success, GameText.Rescued(saved.DisplayName, rescuer && rescuer != saved ? rescuer.DisplayName : null),
                saved.Definition.color, "sauvetage:" + saved.Id, 6f);
        }

        void Push(string text, string glyph, Color color, float font = HudForet.AlertFont)
        {
            text = GameText.TintNames(text, HudKit.LightCards);            // prénoms en gras à la couleur de leur caméléon
            while (toasts.Count >= 1) Dismiss(toasts[0]);                     // un seul message à la fois : le nouveau remplace l'ancien
            if (dressed)                                                    // alerte de l'habillage : carte, pastille d'icône
            {
                var alert = HudForet.BuildAlert(toastLayer, text, glyph, color, out float tall, font);
                var a = new Toast { box = alert, group = UIFactory.Group(alert), dieAt = Time.unscaledTime + ToastLife + (tall > 80f ? 1f : 0f), height = tall };
                toasts.Add(a);
                Layout(a);
                return;
            }
            var body = UIFactory.Surface(toastLayer, "Notification", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ToastWidth, 76f), UITheme.Cream, UITheme.RadiusM);
            var box = (RectTransform)body.transform.parent;
            UIFactory.IconBadge(body.transform, "Pastille", glyph, 50f, color, UITheme.Paper, new Vector2(0f, 0.5f), new Vector2(13f, 0f));
            var label = UIFactory.TextFill(body.transform, "Texte", text, TextRole.Label, UITheme.Ink, TextAlignmentOptions.Left, new Vector4(78f, 8f, 22f, 8f));
            label.fontSize = font;
            float h = Mathf.Max(76f, label.GetPreferredValues(text, ToastWidth - 100f, 0f).y + 26f);
            box.sizeDelta = new Vector2(ToastWidth, h);
            var t = new Toast { box = box, group = UIFactory.Group(box), dieAt = Time.unscaledTime + ToastLife + (h > 80f ? 1f : 0f), height = h };
            toasts.Add(t);
            Layout(t);
        }

        /// <summary>
        /// Range les notifications sous la jauge d'attachement (toujours affichée). Celle qui arrive entre directement à sa place :
        /// son entrée ne doit pas partir du coin haut, sinon elle s'arrête sur la jauge et la cache.
        /// </summary>
        void Layout(Toast entering = null)
        {
            float y = 0f;
            foreach (var t in toasts)
            {
                var slot = new Vector2(0f, y);
                if (t == entering) UIMotion.Enter(t.group, new Vector2(0f, -24f), slot, UITheme.Base);
                else UIMotion.Move(t.box, slot, UITheme.Base, Ease.OutCubic);
                y -= t.height + 12f;
            }
        }

        void Dismiss(Toast t)
        {
            toasts.Remove(t);
            var box = t.box;
            UIMotion.Exit(t.group, new Vector2(0f, 16f), UITheme.Fast, () => { if (box) Destroy(box.gameObject); });
            Layout();
        }

        // ------------------------------------------------------------------ zone 2 : affection, QR

        void OnAffection(float value)
        {
            if (finished) return;
            var fill = affectionFill.rectTransform;
            float from = fill.anchorMax.x, to = Mathf.Clamp01(value / AffectionGauge.Max);
            UIMotion.Run(fill, "jauge", UITheme.Slow, Ease.OutCubic, k => fill.anchorMax = new Vector2(Mathf.Lerp(from, to, k), 1f));
            UIMotion.Punch(affectionGroup.transform, 0.06f);
            kitGauge?.SetFull(to >= 0.999f);
            if (!affectionIcon) return;
            // le lien tourne d'un quart de tour quand l'attachement change (chaque queue passe à la place de la suivante)
            float fromTurn = affectionTurn, toTurn = affectionTurn + (to >= from ? -90f : 90f);
            affectionTurn = toTurn;
            var icon = affectionIcon;
            UIMotion.Run(icon, "lien", UITheme.Slow, Ease.OutCubic, k => icon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(fromTurn, toTurn, k)));
        }

        // ------------------------------------------------------------------ zone 5 : Caléa

        /// <summary>Quand Caléa (danger) ou Caléane (piste) parle, son portrait dans l'équipe s'illumine aussi : on sait qui guide.</summary>
        void OnCaleaSpoke(CaleaGuide.Line line)
        {
            foreach (var chip in chips)
            {
                if (!chip.c || chip.c.Id != line.speaker) continue;
                var col = chip.c.Definition.color;
                chip.glow.color = UITheme.WithAlpha(col, 0.9f);
                UIMotion.Tint(chip.glow, UITheme.WithAlpha(col, 0f), 1.2f, Ease.OutCubic, 0.3f);
                UIMotion.Punch(chip.portrait.transform, 0.08f);
            }
        }

        // ------------------------------------------------------------------ boucle

        void Update()
        {
            if (!root) return;
            if (heldNotice.HasValue && !AnnounceShowing) { var held = heldNotice.Value; heldNotice = null; OnNotice(held); }
            BuildChips();
            TrackTeamArea();
            TrackAnnounceArea();
            ClearViewForToasts();
            TrackToastArea();
            VeilToastsOverPredator();
            if (dots.Count == 0) BuildDots();
            if (!finished)
            {
                UpdateChips();
                UpdateArrows();
            }
            for (int i = toasts.Count - 1; i >= 0; i--)
                if (Time.unscaledTime > toasts[i].dieAt) Dismiss(toasts[i]);
        }

        void TrackTeamArea()
        {
            if (!teamBox || !teamGroup || teamGroup.alpha < 0.3f || chips.Count == 0 || Screen.width <= 0 || Screen.height <= 0) { TeamArea = Rect.zero; return; }
            teamBox.GetWorldCorners(teamCorners);                                       // canevas en superposition : coins en pixels d'écran
            TeamArea = Rect.MinMaxRect(teamCorners[0].x / Screen.width, teamCorners[0].y / Screen.height,
                                       teamCorners[2].x / Screen.width, teamCorners[2].y / Screen.height);
        }

        void TrackAnnounceArea()
        {
            if (!announceBox || !announceBox.gameObject.activeInHierarchy || !announceGroup || announceGroup.alpha < 0.05f
                || Screen.width <= 0 || Screen.height <= 0) { AnnounceArea = Rect.zero; return; }
            Rect kicker = TextArea(announceKicker), title = TextArea(announceTitle);
            AnnounceArea = Rect.MinMaxRect(Mathf.Min(kicker.xMin, title.xMin), Mathf.Min(kicker.yMin, title.yMin),
                                           Mathf.Max(kicker.xMax, title.xMax), Mathf.Max(kicker.yMax, title.yMax));
        }

        /// <summary>
        /// Map 1 : le message s'estompe tant que l'esprit plongeant passe derrière lui (voir HudForet.SpiritBehind), ou devant un repère
        /// à garder visible (cases du jeu de mémoire du gardien).
        /// </summary>
        void VeilToastsOverPredator()
        {
            if (!dressed || !toastLayer) return;
            if (!toastVeil) toastVeil = toastLayer.gameObject.AddComponent<CanvasGroup>();
            bool hides = toasts.Exists(t => t.box && (HudForet.SpiritBehind(t.box) || HudForet.KeptBehind(HudForet.ScreenArea(t.box, 0f, 20f))
                                             || HudForet.TeamBehind(HudForet.ScreenArea(t.box, 0f, 20f))));
            toastVeil.alpha = Mathf.MoveTowards(toastVeil.alpha, hides ? ToastVeiled : 1f, Time.unscaledDeltaTime * 4f);
        }

        /// <summary>
        /// Cases du jeu de mémoire du gardien derrière la place habituelle des messages : ils descendent le long du bord, juste assez pour
        /// les laisser visibles (ils remontent quand il n'y a plus de message).
        /// </summary>
        void ClearViewForToasts()
        {
            if (!toastLayer) return;
            if (toasts.Count == 0) { toastDrop = 0f; toastLayer.anchoredPosition = ToastHome; return; }
            if (!toasts[0].box || !HudForet.KeptBehind(HudForet.ScreenArea(toasts[0].box, 0f, KeepMargin))) return;
            float best = -1f;                                               // première place libre ; à défaut, une place devant un caméléon (la carte s'estompe)
            for (float drop = 0f; drop <= MaxToastDrop; drop += ToastDropStep)
            {
                var area = HudForet.ScreenArea(toasts[0].box, (toastDrop - drop) * toastLayer.lossyScale.y, KeepMargin);
                if (HudForet.KeptBehind(area)) continue;
                bool team = HudForet.TeamBehind(area);
                if (!team || best < 0f) best = drop;
                if (!team) break;
            }
            if (best < 0f) return;
            toastDrop = best;
            toastLayer.anchoredPosition = ToastHome + Vector2.down * best;
        }

        void TrackToastArea()
        {
            if (toasts.Count == 0 || !toasts[0].box || toasts[0].group.alpha < 0.05f || Screen.width <= 0 || Screen.height <= 0) { ToastArea = Rect.zero; return; }
            var corners = new Vector3[4];
            toasts[0].box.GetWorldCorners(corners);                          // calque en surimpression : coins en pixels d'écran
            ToastArea = Rect.MinMaxRect(corners[0].x / Screen.width, corners[0].y / Screen.height, corners[2].x / Screen.width, corners[2].y / Screen.height);
        }

        /// <summary>Emprise à l'écran (0 à 1) du texte réellement écrit (pas de toute la boîte, bien plus large que le titre).</summary>
        static Rect TextArea(TMP_Text t)
        {
            var bounds = t.textBounds;
            Vector3 lo = t.rectTransform.TransformPoint(bounds.min), hi = t.rectTransform.TransformPoint(bounds.max);   // pixels d'écran
            return Rect.MinMaxRect(lo.x / Screen.width, lo.y / Screen.height, hi.x / Screen.width, hi.y / Screen.height);
        }

        // ------------------------------------------------------------------ portraits transparents devant un caméléon

        /// <summary>Opacité d'un portrait (et de ses noms) devant un caméléon, marges d'entrée et de sortie (unités du calque), maintien (s).</summary>
        public const float VeiledChip = 0.25f;
        const float VeilIn = 6f, VeilOut = 22f, VeilHold = 0.3f, VeilFade = 3.2f, VeilReturn = 1.8f, BodyHeight = 1.5f, BodyHalfWidth = 0.45f, TagOverhang = 18f;
        readonly List<Rect> bodies = new List<Rect>();
        /// <summary>Fonds qui disparaissent tout à fait : empilés, quatre calques à 25 % cachaient encore le caméléon aux deux tiers.</summary>
        static readonly string[] VeiledBacks = { "Creme", "Coeur", "Piste", "Portrait", "Masque" };
        const float BackLeft = 0.04f;                                          // jamais zéro : la découpe ronde du portrait en dépend

        /// <summary>Dès qu'un caméléon passe derrière un portrait ou ses noms, ce bloc s'efface en douceur, puis revient quand la place est libre.</summary>
        void VeilChips()
        {
            bodies.Clear();
            var cam = GroupCamera.Main ? GroupCamera.Main.View : Camera.main;
            if (cam)
                foreach (var c in ChameleonCharacter.All)
                    if (c && BodyOnScreen(cam, c.Feet, out var body)) bodies.Add(body);
            foreach (var chip in chips)
            {
                if (!chip.veil) continue;
                float unit = chip.box.lossyScale.x;
                chip.box.GetWorldCorners(chipCorners);
                float margin = (chip.veil.alpha < 0.99f ? VeilOut : VeilIn) * unit, side = margin + TagOverhang * unit;
                var area = Rect.MinMaxRect(chipCorners[0].x - side, chipCorners[0].y - margin, chipCorners[2].x + side, chipCorners[2].y + margin);
                bool covered = false;
                foreach (var body in bodies) covered |= area.Overlaps(body);
                if (covered) chip.coveredUntil = Time.unscaledTime + VeilHold;
                bool veiled = Time.unscaledTime < chip.coveredUntil;
                chip.veil.alpha = Mathf.MoveTowards(chip.veil.alpha, veiled ? VeiledChip : 1f, Time.unscaledDeltaTime * (veiled ? VeilFade : VeilReturn));
                float back = Mathf.Lerp(BackLeft, 1f, Mathf.InverseLerp(VeiledChip, 1f, chip.veil.alpha));
                foreach (var g in chip.backs) if (g) g.canvasRenderer.SetAlpha(back);
                // sa réserve de camouflage presque vide est aussi une alerte
                var camo = chip.c ? chip.c.Camouflage : null;
                chip.camoGroup.ignoreParentGroups = camo && (camo.IsLow || camo.Locked);
            }
        }
        readonly Vector3[] chipCorners = new Vector3[4];

        /// <summary>Place du corps à l'écran (pixels) ; faux s'il est derrière la caméra.</summary>
        static bool BodyOnScreen(Camera cam, Vector3 feet, out Rect area)
        {
            Vector3 a = cam.WorldToScreenPoint(feet), b = cam.WorldToScreenPoint(feet + Vector3.up * BodyHeight);
            Vector3 side = cam.WorldToScreenPoint(feet + cam.transform.right * BodyHalfWidth);
            float half = Mathf.Abs(side.x - a.x);
            area = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - half, Mathf.Min(a.y, b.y) - half * 0.6f, Mathf.Max(a.x, b.x) + half, Mathf.Max(a.y, b.y));
            return a.z > 0f && b.z > 0f;
        }

        void UpdateChips()
        {
            VeilChips();
            foreach (var chip in chips)
            {
                var c = chip.c;
                if (!c) continue;
                chip.player.Show(GameSession.Instance ? GameSession.Instance.Slot(c.Id) : null);
                var p = c.Power;
                float fill = p ? 1f - p.CooldownNormalized : 1f;
                if (Mathf.Abs(chip.gauge.fillAmount - fill) > 0.004f) chip.gauge.fillAmount = fill;
                bool ready = !p || p.IsReady;
                bool active = p && p.IsActive;
                var col = dressed ? HudKit.Of(c.Id) : c.Definition.color;          // anneau aux couleurs de la maquette
                // anneau dessiné : la pièce porte déjà sa couleur, on ne fait que l'éclaircir ou l'atténuer
                if (dressed && HudKit.DrawnBadges) chip.gauge.color = active ? Color.Lerp(Color.white, col, 0.3f + 0.3f * Mathf.Sin(Time.unscaledTime * 10f)) : ready ? Color.white : UITheme.WithAlpha(Color.white, 0.7f);
                else chip.gauge.color = active ? Color.Lerp(col, UITheme.Paper, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)) : ready ? col : UITheme.WithAlpha(col, 0.55f);
                if (ready && !chip.wasReady && c.IsHuman)
                {
                    UIMotion.Punch(chip.portrait.transform, 0.12f);
                    chip.glow.color = UITheme.WithAlpha(col, 0.85f);
                    UIMotion.Tint(chip.glow, UITheme.WithAlpha(col, 0f), 0.8f, Ease.OutCubic, 0.1f);
                }
                chip.wasReady = ready;

                var camo = c.Camouflage;
                if (camo)
                {
                    bool show = c.IsCamouflaged || camo.Energy < 0.999f;
                    chip.camoGroup.alpha = Mathf.MoveTowards(chip.camoGroup.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 3f);
                    chip.camoFill.rectTransform.anchorMax = new Vector2(camo.Energy, 1f);
                    bool blink = (camo.IsLow || camo.Locked) && Mathf.Repeat(Time.unscaledTime * 3f, 1f) > 0.5f;
                    chip.camoFill.color = camo.Locked ? UITheme.Danger : blink ? UITheme.Alert : UITheme.Paper;
                }

                var kind = c.ActiveKind;
                if (kind != chip.shownKind)
                {
                    chip.shownKind = kind;
                    chip.deviceIcon.text = GameText.DeviceIcon(kind);
                    chip.device.color = kind == ControllerKind.Bot ? (dressed ? HudKit.Shade : UITheme.JungleDeep) : UITheme.Sun;
                    chip.deviceIcon.color = kind == ControllerKind.Bot ? UITheme.PaperSoft : UITheme.Ink;
                    UIMotion.Pop(chip.device.transform, 0.5f);
                }

                string icon = GameText.StateIcon(c);
                if (icon != chip.shownState)
                {
                    chip.shownState = icon;
                    chip.state.gameObject.SetActive(icon != null);
                    if (icon != null)
                    {
                        chip.stateIcon.text = icon;
                        chip.state.color = icon == UIIcon.Drop ? UITheme.Info : icon == UIIcon.Shield ? UITheme.Success : icon == UIIcon.EyeSlash ? UITheme.JungleSoft : UITheme.Alert;
                        UIMotion.Pop(chip.state.transform, 0.4f);
                    }
                }
                if (icon == UIIcon.Drop && !UIMotion.Reduced)
                    chip.state.transform.localScale = Vector3.one * (1f + 0.1f * Mathf.Sin(Time.unscaledTime * 8f));
            }
        }

        /// <summary>Caméléon éloigné du groupe (hors du cadrage) : une flèche à sa couleur au bord de l'écran, vers lui.</summary>
        const float ArrowGap = 74f;                                     // rayon de la pastille, plus sa flèche

        void UpdateArrows()
        {
            var cam = GroupCamera.Main;
            var camera = cam ? cam.GetComponent<Camera>() : null;
            foreach (var kv in arrowOf) if (kv.Value) kv.Value.gameObject.SetActive(false);
            if (!camera) return;
            foreach (var c in cam.Stragglers)
            {
                if (!c) continue;
                if (!arrowOf.TryGetValue(c, out var a) || !a)
                {
                    var disc = UIFactory.Disc(arrows, "Vers_" + c.DisplayName, 64f, c.Definition.color, new Vector2(0.5f, 0.5f), Vector2.zero);
                    a = (RectTransform)disc.transform;
                    UIFactory.Portrait(a, "Portrait", c.Definition, 54f, new Vector2(0.5f, 0.5f), Vector2.zero, 3f);
                    var tip = UIFactory.Icon(a, "Fleche", UIIcon.CaretRight, 30f, c.Definition.color, new Vector2(0.5f, 0.5f), new Vector2(44f, 0f));
                    tip.name = "Fleche";
                    arrowOf[c] = a;
                }
                Vector3 v = camera.WorldToViewportPoint(c.Center);
                if (cam.guests.Contains(c) && v.z > 0f && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f) continue;   // on le voit : pas de flèche
                Vector2 dir = new Vector2(v.x - 0.5f, v.y - 0.5f);
                if (v.z < 0f) dir = -dir;
                if (dir.sqrMagnitude < 1e-4f) dir = Vector2.up;
                dir.Normalize();
                // bords de l'écran réel (en 21:9 ou en 4:3, le canevas est plus large ou plus haut que 1920×1080)
                float unit = Mathf.Max(0.001f, arrows.lossyScale.x), halfW = Screen.width * 0.5f / unit, halfH = Screen.height * 0.5f / unit;
                float hx = halfW - 110f, hy = halfH - 120f;
                float k = Mathf.Min(hx / Mathf.Max(0.001f, Mathf.Abs(dir.x)), hy / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
                Vector2 at = dir * k;
                // jamais sur les portraits de l'équipe : la pastille d'un retardataire en bas de l'image cachait celui d'un autre joueur
                if (TeamArea.width > 0f && at.x > (TeamArea.xMin * 2f - 1f) * halfW - ArrowGap && at.x < (TeamArea.xMax * 2f - 1f) * halfW + ArrowGap)
                    at.y = Mathf.Max(at.y, (TeamArea.yMax * 2f - 1f) * halfH + ArrowGap);
                a.anchoredPosition = at;
                var arrow = a.Find("Fleche");
                if (arrow)
                {
                    arrow.localPosition = (Vector3)(dir * 44f);
                    arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                }
                a.gameObject.SetActive(true);
                if (!UIMotion.Reduced) a.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f));
            }
        }

        void OnLevelCompleted()
        {
            HideForEnd();
            UIMotion.Fade(affectionGroup, 0f, UITheme.Base);
        }

        /// <summary>
        /// Cinématique de fin : tout s'efface (objectif, équipe, notifications, guide, flèches), sauf la jauge d'attachement, qui
        /// accompagne la séquence jusqu'à la fin du niveau.
        /// </summary>
        public void EnterCinematic()
        {
            HideForEnd();
            if (arrows) arrows.gameObject.SetActive(false);
        }

        void HideForEnd()
        {
            finished = true;
            if (sequence != null) StopCoroutine(sequence);
            if (objectiveVisible) HideObjective();
            announceBox.gameObject.SetActive(false);
            UIMotion.Fade(progressGroup, 0f, UITheme.Base);
            UIMotion.Fade(teamGroup, 0f, UITheme.Base);
            for (int i = toasts.Count - 1; i >= 0; i--) Dismiss(toasts[i]);
            if (guide) guide.Hide();
        }
    }
}
