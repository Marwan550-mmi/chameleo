using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Interface en jeu : cartes des quatre caméléons, palier et objectif, indication contextuelle, notifications, jauge d'affection, victoire.</summary>
    public class HUD : MonoBehaviour
    {
        class Card
        {
            public ChameleonCharacter c;
            public Text name, controller, power, state;
            public Image fill;
        }

        Text palier, objective, hint, url;
        Image affectionFill;
        RectTransform feed;
        GameObject victory;
        Text victoryStats;
        Transform canvasRoot;
        readonly List<Card> cards = new List<Card>();
        readonly List<(Text text, float until)> notes = new List<(Text, float)>();
        public string LastNotification { get; private set; }
        public bool VictoryShown => victory && victory.activeSelf;

        void Start()
        {
            var canvas = UIFactory.ScreenCanvas("HUD", 10, transform);
            canvasRoot = canvas.transform;
            var root = canvasRoot;
            var top = UIFactory.Panel(root, "Palier", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(900f, 118f), new Color(0.05f, 0.08f, 0.12f, 0.72f));
            palier = UIFactory.Label(top.transform, "Titre", "", 38, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 0.5f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, FontStyle.Bold);
            objective = UIFactory.Label(top.transform, "Objectif", "", 26, new Color(0.85f, 0.95f, 1f), TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(-30f, 0f));
            hint = UIFactory.Label(root, "Indication", "", 30, new Color(1f, 0.95f, 0.6f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(1300f, 60f), FontStyle.Bold);
            url = UIFactory.Label(root, "Adresse", "", 22, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(330f, -40f), new Vector2(300f, 60f));
            JoinQrPanel.Create(root, new Vector2(0f, 1f), new Vector2(16f, -16f), 150f, "Rejoindre");
            var aff = UIFactory.Bar(root, "Affection", Vector2.zero, new Vector2(320f, 22f), new Color(0f, 0f, 0f, 0.5f), new Color(1f, 0.45f, 0.6f), out affectionFill);
            var art = aff.rectTransform;
            art.anchorMin = art.anchorMax = new Vector2(1f, 1f);
            art.pivot = new Vector2(1f, 1f);
            art.anchoredPosition = new Vector2(-30f, -50f);
            UIFactory.Label(root, "Affection_Titre", "Jauge d'affection", 22, Color.white, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-190f, -28f), new Vector2(300f, 30f));
            feed = UIFactory.Rect(root, "Notifications", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 80f), new Vector2(560f, 400f));
            BuildVictory(root);
            GameEvents.Notification += OnNotify;
            GameEvents.PalierCompleted += OnPalierCompleted;
            GameEvents.LevelCompleted += ShowVictory;
        }

        void OnDestroy()
        {
            GameEvents.Notification -= OnNotify;
            GameEvents.PalierCompleted -= OnPalierCompleted;
            GameEvents.LevelCompleted -= ShowVictory;
        }

        void BuildCards()
        {
            var list = new List<ChameleonCharacter>(ChameleonCharacter.All);
            list.Sort((a, b) => a.Id.CompareTo(b.Id));
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                var p = UIFactory.Panel(canvasRoot, "Carte_" + c.DisplayName, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2((i - 1.5f) * 440f, 16f), new Vector2(420f, 128f), new Color(0.05f, 0.07f, 0.1f, 0.78f));
                var card = new Card { c = c };
                UIFactory.Panel(p.transform, "Couleur", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(14f, 0f), c.Definition.color);
                card.name = UIFactory.Label(p.transform, "Nom", c.DisplayName, 32, c.Definition.color, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -26f), new Vector2(-50f, 44f), FontStyle.Bold);
                card.controller = UIFactory.Label(p.transform, "Manette", "", 19, new Color(1f, 1f, 1f, 0.75f), TextAnchor.UpperRight, new Vector2(0.45f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -22f), new Vector2(-20f, 30f));
                card.power = UIFactory.Label(p.transform, "Pouvoir", c.Definition.power.name, 22, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(10f, -6f), new Vector2(-50f, 30f));
                UIFactory.Bar(p.transform, "Recharge", new Vector2(10f, -40f), new Vector2(380f, 14f), new Color(1f, 1f, 1f, 0.15f), c.Definition.color, out card.fill);
                card.state = UIFactory.Label(p.transform, "Etat", "", 20, new Color(0.8f, 1f, 0.85f), TextAnchor.MiddleRight, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, -6f), new Vector2(-40f, 30f));
                cards.Add(card);
            }
        }

        void Update()
        {
            if (cards.Count == 0 && ChameleonCharacter.All.Count > 0 && canvasRoot) BuildCards();
            var dir = LevelDirector.Current;
            var zone = dir ? dir.CurrentZone : null;
            if (zone && palier)
            {
                bool final = zone == dir.zones[dir.zones.Length - 1];
                palier.text = final ? $"Final — {zone.title}" : $"Palier {zone.index}/{dir.zones.Length - 1} — {zone.title}";
                objective.text = zone.objective;
                hint.text = HintText(zone);
            }
            var session = GameSession.Instance;
            if (url) url.text = session && session.Phones && session.Phones.IsRunning ? $"{session.Phones.ConnectedCount} téléphone(s)\nconnecté(s)" : "";
            if (affectionFill) affectionFill.fillAmount = AffectionGauge.Value / AffectionGauge.Max;
            foreach (var card in cards) UpdateCard(card);
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                var n = notes[i];
                if (!n.text) { notes.RemoveAt(i); continue; }
                float left = n.until - Time.time;
                n.text.color = new Color(n.text.color.r, n.text.color.g, n.text.color.b, Mathf.Clamp01(left));
                if (left <= 0f) { Destroy(n.text.transform.parent.gameObject); notes.RemoveAt(i); }
            }
        }

        static string HintText(PuzzleZone zone)
        {
            foreach (var c in ChameleonCharacter.All)
                if (c.IsHuman) { var h = zone.HintFor(c); if (!string.IsNullOrEmpty(h)) return h; }
            foreach (var c in ChameleonCharacter.All) { var h = zone.HintFor(c); if (!string.IsNullOrEmpty(h)) return h; }
            return "";
        }

        void UpdateCard(Card card)
        {
            var c = card.c;
            if (!c) return;
            string ctrl = c.IsHuman ? c.HumanInput.Label : "Bot";
            if (c.Visual && c.Visual.IsPlaceholder) ctrl += " · provisoire";
            card.controller.text = ctrl;
            var p = c.Power;
            card.fill.fillAmount = p.IsActive ? p.ActiveRemaining / Mathf.Max(0.01f, p.Settings.duration) : 1f - p.CooldownNormalized;
            card.power.text = p.IsActive ? $"{p.Settings.name} : actif" : p.IsReady ? $"{p.Settings.name} : prêt" : $"{p.Settings.name} : {p.CooldownRemaining:0.0} s";
            card.state.text = c.IsShielded ? "Bouclier" : c.IsCamouflaged ? "Camouflé" : c.State == CharacterState.InWater ? "Dans l'eau !" :
                c.State == CharacterState.Swinging ? "Balancement" : c.State == CharacterState.Ziplining ? "Tyrolienne" : c.State == CharacterState.Rooted ? "Langue tendue" :
                !c.IsHuman && c.Bot ? c.Bot.Status : "";
        }

        void OnNotify(string text, Color color)
        {
            LastNotification = text;
            if (!feed) return;
            var back = UIFactory.Panel(feed, "Note", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(560f, 70f), new Color(0.05f, 0.08f, 0.12f, 0.75f));
            var t = UIFactory.Fill(back.transform, "Texte", text, 24, Color.Lerp(color, Color.white, 0.4f), TextAnchor.MiddleLeft);
            t.rectTransform.offsetMin = new Vector2(16f, 4f);
            t.rectTransform.offsetMax = new Vector2(-12f, -4f);
            notes.Add((t, Time.time + 6f));
            if (notes.Count > 4) { var old = notes[0]; if (old.text) Destroy(old.text.transform.parent.gameObject); notes.RemoveAt(0); }
            for (int i = 0; i < notes.Count; i++)
                if (notes[i].text) ((RectTransform)notes[i].text.transform.parent).anchoredPosition = new Vector2(0f, -(notes.Count - 1 - i) * 78f);
        }

        void OnPalierCompleted(int index, string title) => OnNotify($"Palier réussi : {title} !", new Color(0.6f, 1f, 0.6f));

        void BuildVictory(Transform root)
        {
            var panel = UIFactory.Panel(root, "Victoire", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 520f), new Color(0.04f, 0.06f, 0.1f, 0.86f));
            UIFactory.Label(panel.transform, "Titre", "Map 2 terminée !", 76, new Color(1f, 0.9f, 0.45f), TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -90f), new Vector2(0f, 110f), FontStyle.Bold);
            UIFactory.Label(panel.transform, "Sous_titre", "La Source des couleurs a retrouvé son arc-en-ciel.", 32, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -175f), new Vector2(0f, 60f));
            victoryStats = UIFactory.Label(panel.transform, "Stats", "", 30, new Color(0.85f, 0.95f, 1f), TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0.6f), Vector2.zero, Vector2.zero);
            victory = panel.gameObject;
            victory.SetActive(false);
        }

        void ShowVictory()
        {
            var d = LevelDirector.Current;
            float t = d ? Time.time - d.StartTime : 0f;
            victoryStats.text = $"Temps : {(int)(t / 60f)} min {(int)(t % 60f):00} s\nChutes : {(d ? d.Falls : 0)} · Sauvetages : {(d ? d.Rescues : 0)}\n" +
                                $"Affection : {AffectionGauge.Value:0} / {AffectionGauge.Max:0}\n\nBravo à toute la famille Caléo !";
            if (d) victory.GetComponentInChildren<Text>().text = d.levelTitle.Split('—')[0].Trim() + " terminée !";
            victory.SetActive(true);
        }
    }
}
