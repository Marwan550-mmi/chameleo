using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Épreuve qui demande plusieurs pouvoirs l'un après l'autre (le relais montré par <see cref="PowerRelay"/>).</summary>
    public interface IPowerRelay
    {
        /// <summary>Les caméléons dont le pouvoir sert, dans l'ordre.</summary>
        CharacterId[] RelaySteps { get; }
        /// <summary>Nombre d'étapes déjà réussies (0 à la longueur de <see cref="RelaySteps"/>).</summary>
        int RelayDone { get; }
    }

    /// <summary>
    /// Frise des relais de pouvoirs (map 1, décembre 2026) : en haut au centre de la télé, une pastille par pouvoir de l'épreuve en
    /// cours, dans l'ordre (couleur et pictogramme du caméléon : jamais la couleur seule), reliées par des chevrons. Faite : coche ;
    /// en cours : elle bat lentement ; à venir : estompée. Sur une carte crème, pendant l'épreuve et un court instant après la
    /// dernière étape (la réussite se voit). Place fixe, et non au-dessus du mécanisme : vue dans Chrome, une frise ancrée au décor
    /// tombait au milieu de l'équipe et sous le message central.
    /// Retour de la professeure (décembre 2026) : on ne comprenait pas à quoi elle servait. Elle porte désormais un titre
    /// (« Pouvoirs à utiliser, dans l'ordre ») et, sous chaque pastille, le prénom du caméléon et le nom de son pouvoir ; chaque
    /// pastille est centrée dans sa colonne (l'ancien pivot à gauche décalait tout d'une demi-pastille : chevron sur la première,
    /// coches débordant de la carte). Sur la map 1, carte et coches prennent les formes du kit HUD Forêt.
    /// </summary>
    public class PowerRelay : MonoBehaviour
    {
        const float Pip = 56f, Col = 116f, Pad = 16f, KickerH = 22f, NameH = 24f, PowerH = 20f, Space = 6f;
        const float ShowSpeed = 4f, Linger = 2f, Future = 0.38f, Veiled = 0.25f;
        const string Kicker = "Pouvoirs à utiliser, dans l'ordre";

        public static PowerRelay Instance { get; private set; }

        class Step
        {
            public RectTransform root, pip;
            public Image disc;
            public TMP_Text icon, name, power;
            public CanvasGroup check, group;
        }

        RectTransform layer, card;
        CanvasGroup cardGroup;
        TMP_Text kicker;
        bool forest;
        readonly List<Step> steps = new List<Step>();
        readonly List<TMP_Text> chevrons = new List<TMP_Text>();
        IPowerRelay shown;
        CharacterId[] shownSteps;
        float doneSince = -1f;
        bool wanted;
        const float Glimpse = 6f;
        float glimpseUntil = -1f;
        int glimpsedDone = -1;
        IPowerRelay glimpsed;
        readonly Vector3[] corners = new Vector3[4];

        /// <summary>État de la frise (tests) : visible, nombre de pastilles et nombre de pastilles cochées.</summary>
        public bool Showing(out int count, out int done)
        {
            count = shownSteps != null ? shownSteps.Length : 0;
            done = 0;
            for (int i = 0; i < count && i < steps.Count; i++) if (steps[i].check.alpha > 0.5f) done++;
            return wanted && cardGroup && cardGroup.alpha > Veiled * 0.8f;
        }

        /// <summary>Carte de la frise (tests de mise en page).</summary>
        public RectTransform Card => card;

        /// <summary>Nom du pouvoir tel que la légende des couleurs le dit (Force, Vigilance, Protection, Révélation).</summary>
        public static string PowerWord(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Caleo: return "Force";
                case CharacterId.Calea: return "Vigilance";
                case CharacterId.Caleon: return "Protection";
                default: return "Révélation";
            }
        }

        public static PowerRelay Ensure()
        {
            if (Instance) return Instance;
            var canvas = UIFactory.ScreenCanvas("Relais_Pouvoirs", 7);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            Instance = canvas.gameObject.AddComponent<PowerRelay>();
            Instance.layer = (RectTransform)canvas.transform;
            Instance.BuildCard();
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        static float CardHeight => Pad + KickerH + Space + Pip + Space + NameH + PowerH + Pad;
        static float PipY => -(Pad + KickerH + Space + Pip * 0.5f);            // centre des pastilles, depuis le haut de la carte

        void BuildCard()
        {
            forest = HudKit.Dressed;
            card = UIFactory.Node(layer, "Frise", new Vector2(0.5f, 1f), new Vector2(0f, -UITheme.SafeMargin), new Vector2(Col + Pad * 2f, CardHeight));
            if (forest)                                                        // carte du kit Forêt : crème, contour vert foncé, ombre
            {
                var shape = new Rect(842f, 272f, 296f, 82f);
                HudKit.Fill(card, "bulle", HudKit.Outset("bulle", shape));
            }
            else
            {
                var back = card.gameObject.AddComponent<Image>();
                back.sprite = UISprites.Rounded(28f);
                back.type = Image.Type.Sliced;
                back.color = UITheme.WithAlpha(UITheme.Paper, 0.9f);
                back.raycastTarget = false;
            }
            kicker = UIFactory.Text(card, "Titre", Kicker, TextRole.Kicker, forest ? HudKit.Ink : UITheme.Ink, TextAlignmentOptions.Center,
                                    new Vector2(0.5f, 1f), new Vector2(0f, -Pad), new Vector2(Col * 4f, KickerH));
            kicker.fontSize = 17f;
            kicker.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            kicker.characterSpacing = 4f;
            kicker.textWrappingMode = TextWrappingModes.NoWrap;
            kicker.raycastTarget = false;
            cardGroup = UIFactory.Group(card);
            cardGroup.alpha = 0f;
        }

        void Layout(CharacterId[] ids)
        {
            shownSteps = ids;
            while (steps.Count < ids.Length) steps.Add(MakeStep(steps.Count));
            while (chevrons.Count < Mathf.Max(0, ids.Length - 1))
            {
                var chevron = UIFactory.Icon(card, "Chevron_" + chevrons.Count, UIIcon.CaretRight, 24f, forest ? HudKit.Ink : UITheme.Ink, new Vector2(0f, 1f), Vector2.zero);
                chevron.rectTransform.pivot = new Vector2(0.5f, 0.5f);           // centré entre deux pastilles
                chevrons.Add(chevron);
            }
            float content = ids.Length * Col;
            float title = kicker.GetPreferredValues(Kicker).x + 12f;
            float width = Mathf.Max(content, title) + Pad * 2f;
            float left = (width - content) * 0.5f;                             // colonnes centrées dans la carte
            card.sizeDelta = new Vector2(width, CardHeight);
            for (int i = 0; i < steps.Count; i++)
            {
                bool used = i < ids.Length;
                steps[i].root.gameObject.SetActive(used);
                if (!used) continue;
                var s = steps[i];
                var who = ChameleonCharacter.Find(ids[i]);
                Color color = forest ? HudKit.Of(ids[i]) : who ? who.Definition.color : UITheme.Ink;
                s.disc.color = color;
                s.icon.text = GameText.PowerIcon(ids[i]);
                s.name.text = who ? who.DisplayName : ids[i].ToString();
                s.name.color = UITheme.Deep(color, 0.3f);                       // lisible sur le crème, toujours à la couleur du caméléon
                s.power.text = PowerWord(ids[i]);
                s.check.alpha = 0f;
                s.root.anchoredPosition = new Vector2(left + Col * (i + 0.5f), 0f);
            }
            for (int i = 0; i < chevrons.Count; i++)
            {
                bool used = i < ids.Length - 1;
                chevrons[i].gameObject.SetActive(used);
                if (used) chevrons[i].rectTransform.anchoredPosition = new Vector2(left + Col * (i + 1f), PipY);
            }
        }

        bool HidesTeam(Camera cam)
        {
            card.GetWorldCorners(corners);                                    // canevas en superposition : coins en pixels d'écran
            var area = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                var p = cam.WorldToScreenPoint(c.Center);
                if (p.z > 0f && area.Contains(new Vector2(p.x, p.y))) return true;
            }
            return false;
        }

        /// <summary>Une colonne : pastille (couleur + pictogramme), coche dans son coin bas droit, prénom et pouvoir dessous.</summary>
        Step MakeStep(int index)
        {
            var s = new Step();
            s.root = UIFactory.Rect(card, "Pouvoir_" + index, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Col, CardHeight));
            s.group = UIFactory.Group(s.root);
            s.pip = UIFactory.Rect(s.root, "Pastille_Pouvoir", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, PipY), new Vector2(Pip, Pip));
            s.disc = UIFactory.Disc(s.pip, "Pastille", Pip, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero);
            s.icon = UIFactory.Icon(s.pip, "Pictogramme", UIIcon.Star, Pip * 0.5f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            // coche : posée sur le bord bas droit de la pastille, tout entière dans la colonne (jamais sur le chevron ni hors de la carte)
            const float Badge = 26f;
            var at = new Vector2(Pip * 0.36f, -Pip * 0.36f);
            RectTransform badge;
            if (forest)
            {
                var img = HudKit.Pose(s.pip, "badge_point", new Vector2(0.5f, 0.5f), at, Vector2.one * Badge * 38f / 30f);   // l'image a 4 unités de marge autour du disque de 30
                badge = img.rectTransform;
            }
            else badge = UIFactory.Disc(s.pip, "Coche", Badge, UITheme.Ink, new Vector2(0.5f, 0.5f), at).rectTransform;
            badge.name = "Coche";
            UIFactory.Icon(badge, "Signe", UIIcon.CheckFat, Badge * 0.58f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            s.check = UIFactory.Group(badge);
            s.check.alpha = 0f;
            float y = -(Pad + KickerH + Space + Pip + Space);
            s.name = UIFactory.Text(s.root, "Prenom", "", TextRole.Caption, UITheme.Ink, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(Col, NameH));
            s.name.fontStyle = FontStyles.Bold;
            s.name.textWrappingMode = TextWrappingModes.NoWrap;
            s.power = UIFactory.Text(s.root, "Pouvoir", "", TextRole.Caption, forest ? HudKit.Ink : UITheme.Ink, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, y - NameH), new Vector2(Col, PowerH));
            s.power.fontSize = 17f;
            s.power.textWrappingMode = TextWrappingModes.NoWrap;
            return s;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var director = LevelDirector.Current;
            var zone = director ? director.CurrentZone : null;
            var relay = zone as IPowerRelay;
            bool active = relay != null && zone.IsStarted && cam && !TrailerCamera.Active && !director.LevelFinished;
            float dt = Time.unscaledDeltaTime;
            if (active && (relay != shown || shownSteps == null))
            {
                shown = relay;
                doneSince = -1f;
                Layout(relay.RelaySteps);
            }
            int done = active ? Mathf.Clamp(relay.RelayDone, 0, shownSteps.Length) : 0;
            bool finished = active && done >= shownSteps.Length;
            if (finished && doneSince < 0f) doneSince = Time.unscaledTime;
            if (!finished) doneSince = -1f;
            bool lingering = finished && Time.unscaledTime - doneSince < Linger;
            // titre du palier à l'écran (3 s) : rien d'autre au centre, la frise revient ensuite (vu dans Chrome le 17/12 : le bandeau
            // de la map 1 recouvrait le bas de la frise)
            // ni avant le titre de son palier : pendant la réussite du palier d'avant, le HUD montre encore l'ancien titre (audit UX du
            // 18/12 : « Caléane › Caléo » déjà à l'écran sous « Palier 5/7 · Le gué invisible ») ; la frise attend, comme pour l'annonce
            string title = ObjectiveTracker.Text.title;
            bool stale = active && HUD.Current && !string.IsNullOrEmpty(title) && HUD.Current.ObjectiveShown != title;
            bool announcing = HUD.AnnounceArea.width > 0f || stale;
            // plus de panneau permanent pendant les épreuves (18/12/2026) : la frise se montre quelques secondes au début et à chaque
            // pouvoir réussi, puis laisse la place au jeu ; le repère au sol (PowerFloorSign) garde l'ordre des pouvoirs dans le décor
            float now = Time.unscaledTime;
            if (active && (done != glimpsedDone || relay != glimpsed)) { glimpsedDone = done; glimpsed = relay; glimpseUntil = now + Glimpse; }
            if (announcing && glimpseUntil > now) glimpseUntil = now + Glimpse;      // le temps de l'annonce ne compte pas
            wanted = active && (finished ? lingering : !zone.IsComplete && now < glimpseUntil);
            if (!wanted || announcing)
            {
                cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, 0f, dt * ShowSpeed);   // fondu sur place, sans déplacer la frise
                return;
            }

            // jamais devant un caméléon : la frise s'estompe tant qu'un corps est à l'écran derrière elle
            cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, HidesTeam(cam) ? Veiled : 1f, dt * ShowSpeed);

            float beat = UIMotion.Reduced ? 0f : Mathf.Sin(Time.unscaledTime * 3f);            // battement lent : moins d'une fois par seconde
            for (int i = 0; i < shownSteps.Length; i++)
            {
                var s = steps[i];
                bool isDone = i < done, current = i == done;
                s.group.alpha = Mathf.MoveTowards(s.group.alpha, isDone || current ? 1f : Future, dt * ShowSpeed);
                s.check.alpha = Mathf.MoveTowards(s.check.alpha, isDone ? 1f : 0f, dt * ShowSpeed * 1.5f);
                s.pip.localScale = Vector3.one * (current ? 1f + 0.08f * beat : 1f);
            }
        }
    }
}
