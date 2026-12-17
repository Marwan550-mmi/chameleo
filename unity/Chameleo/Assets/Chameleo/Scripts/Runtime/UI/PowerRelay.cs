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
    /// dernière étape (la réussite se voit). Sans texte : la consigne reste dans l'objectif. Place fixe, et non au-dessus du
    /// mécanisme : vue dans Chrome, une frise ancrée au décor tombait au milieu de l'équipe et sous le message central.
    /// </summary>
    public class PowerRelay : MonoBehaviour
    {
        const float Pip = 58f, Gap = 30f, Pad = 14f, ShowSpeed = 4f, Linger = 2f, Future = 0.38f, Veiled = 0.25f;

        public static PowerRelay Instance { get; private set; }

        class Step
        {
            public RectTransform root;
            public Image disc;
            public TMP_Text icon;
            public CanvasGroup check, group;
        }

        RectTransform layer, card;
        CanvasGroup cardGroup;
        readonly List<Step> steps = new List<Step>();
        readonly List<TMP_Text> chevrons = new List<TMP_Text>();
        IPowerRelay shown;
        CharacterId[] shownSteps;
        float doneSince = -1f;
        bool wanted;
        readonly Vector3[] corners = new Vector3[4];

        /// <summary>État de la frise (tests) : visible, nombre de pastilles et nombre de pastilles cochées.</summary>
        public bool Showing(out int count, out int done)
        {
            count = shownSteps != null ? shownSteps.Length : 0;
            done = 0;
            for (int i = 0; i < count && i < steps.Count; i++) if (steps[i].check.alpha > 0.5f) done++;
            return wanted && cardGroup && cardGroup.alpha > Veiled * 0.8f;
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

        void BuildCard()
        {
            card = UIFactory.Node(layer, "Frise", new Vector2(0.5f, 1f), new Vector2(0f, -UITheme.SafeMargin), new Vector2(Pip + Pad * 2f, Pip + Pad * 2f));
            card.pivot = new Vector2(0.5f, 1f);                                // en haut au centre, dans la marge de sécurité de la télé
            var back = card.gameObject.AddComponent<Image>();
            back.sprite = UISprites.Rounded(28f);
            back.type = Image.Type.Sliced;
            back.color = UITheme.WithAlpha(UITheme.Paper, 0.9f);
            back.raycastTarget = false;
            cardGroup = UIFactory.Group(card);
            cardGroup.alpha = 0f;
        }

        void Layout(CharacterId[] ids)
        {
            shownSteps = ids;
            while (steps.Count < ids.Length) steps.Add(MakeStep(steps.Count));
            while (chevrons.Count < Mathf.Max(0, ids.Length - 1))
                chevrons.Add(UIFactory.Icon(card, "Chevron_" + chevrons.Count, UIIcon.CaretRight, 26f, UITheme.Ink, new Vector2(0f, 0.5f), Vector2.zero));
            float width = ids.Length * Pip + (ids.Length - 1) * Gap + Pad * 2f;
            card.sizeDelta = new Vector2(width, Pip + Pad * 2f);
            for (int i = 0; i < steps.Count; i++)
            {
                bool used = i < ids.Length;
                steps[i].root.gameObject.SetActive(used);
                if (!used) continue;
                var who = ChameleonCharacter.Find(ids[i]);
                steps[i].disc.color = who ? who.Definition.color : UITheme.Ink;
                steps[i].icon.text = GameText.PowerIcon(ids[i]);
                steps[i].check.alpha = 0f;
                steps[i].root.anchoredPosition = new Vector2(Pad + Pip * 0.5f + i * (Pip + Gap), 0f);
            }
            for (int i = 0; i < chevrons.Count; i++)
            {
                bool used = i < ids.Length - 1;
                chevrons[i].gameObject.SetActive(used);
                if (used) chevrons[i].rectTransform.anchoredPosition = new Vector2(Pad + Pip + i * (Pip + Gap) + Gap * 0.5f, 0f);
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

        Step MakeStep(int index)
        {
            var s = new Step();
            s.root = UIFactory.Node(card, "Pouvoir_" + index, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Pip, Pip));
            s.group = UIFactory.Group(s.root);
            s.disc = UIFactory.Disc(s.root, "Pastille", Pip, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero);
            s.icon = UIFactory.Icon(s.root, "Pictogramme", UIIcon.Star, Pip * 0.5f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            var badge = UIFactory.Disc(s.root, "Coche", Pip * 0.46f, UITheme.Ink, new Vector2(1f, 0f), new Vector2(-4f, 4f));
            UIFactory.Icon(badge.transform, "Signe", UIIcon.CheckFat, Pip * 0.28f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            s.check = UIFactory.Group(badge);
            s.check.alpha = 0f;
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
            wanted = active && (finished ? lingering : !zone.IsComplete);
            if (!wanted)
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
                s.root.localScale = Vector3.one * (current ? 1f + 0.08f * beat : 1f);
            }
        }
    }
}
