using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Accueil et sélection : connexion des téléphones, clavier pour tester, cartes des personnages, lancement.</summary>
    public class TitleScreen : MonoBehaviour
    {
        public string firstLevel = "Niveau02_ChutesEmeraude";
        Text mapLabel;
        readonly Text[] owners = new Text[4];
        Text url;
        int keyboardChoice = -1, keyboardScheme = -1;
        bool starting;
        float nextUrl;

        void Start()
        {
            var session = GameSession.Ensure();
            if (session.Phones) session.Phones.StartRequested += Launch;
            var canvas = UIFactory.ScreenCanvas("Accueil", 5, transform);
            var root = canvas.transform;
            UIFactory.Panel(root, "Voile_Haut", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 250f), new Color(0.02f, 0.06f, 0.06f, 0.55f), false);
            UIFactory.Panel(root, "Voile_Bas", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 470f), new Color(0.02f, 0.05f, 0.06f, 0.6f), false);
            var logo = UIFactory.Label(root, "Titre", "Chaméléo", 132, new Color(0.62f, 1f, 0.62f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1200f, 160f), FontStyle.Bold);
            var glow = logo.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(0.05f, 0.25f, 0.12f, 0.9f);
            glow.effectDistance = new Vector2(4f, -4f);
            UIFactory.Label(root, "Sous_titre", "Jouez ensemble sur la télévision, chacun avec son téléphone comme manette.", 28, UITheme.TextSoft, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1300f, 44f));
            url = UIFactory.Label(root, "Adresse", "", 26, UITheme.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -232f), new Vector2(1300f, 40f), FontStyle.Bold);
            JoinQrPanel.Create(root, new Vector2(1f, 1f), new Vector2(-UITheme.SafeMargin, -UITheme.SafeMargin), 210f, "Scanne pour jouer");
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++) BuildCard(root, roster.characters[i], i);
            var stage = GameObject.Find("Vitrine_Personnages");
            for (int i = 0; i < 4; i++)
            {
                var slot = stage ? stage.transform.Find("Socle_" + roster.characters[i].displayName) : null;
                if (slot) { foreach (var spin in slot.GetComponents<Spin>()) spin.enabled = false; podiums[i] = slot.gameObject.AddComponent<MenuCharacter>(); }
            }
            var pill = UITheme.Card(root, "Choix_Map", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(820f, 74f), UITheme.Night, 4f);
            mapLabel = UIFactory.Label(pill.transform, "Map", "", 36, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
            UIFactory.Label(root, "Jouer", "Entrée : jouer", 30, UITheme.Gold, TextAnchor.MiddleRight, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-UITheme.SafeMargin - 150f, 77f), new Vector2(300f, 40f), FontStyle.Bold);
            UIFactory.Label(root, "Aide", "Clavier : Espace ou J pour rejoindre · ← → choisir son caméléon · ↑ ↓ changer de monde", 19, new Color(1f, 1f, 1f, 0.55f), TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(UITheme.SafeMargin + 260f, -UITheme.SafeMargin - 10f), new Vector2(520f, 50f));
        }

        void OnDestroy()
        {
            var session = GameSession.Instance;
            if (session && session.Phones) session.Phones.StartRequested -= Launch;
        }

        readonly MenuCharacter[] podiums = new MenuCharacter[4];
        readonly Image[] borders = new Image[4];
        readonly Image[] checks = new Image[4];

        /// <summary>Carte de présentation sous chaque caméléon : nom, rôle, pouvoir en une phrase, cinq caractéristiques, joueur.</summary>
        void BuildCard(Transform root, CharacterDefinition d, int i)
        {
            var card = UITheme.Card(root, "Carte_" + d.displayName, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2((i - 1.5f) * 440f, 138f), new Vector2(410f, 310f), UITheme.Night, 6f);
            borders[i] = card;
            UIFactory.Panel(card.transform, "Couleur", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 10f), d.color);
            UIFactory.Label(card.transform, "Nom", d.displayName, 42, d.color, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -40f), new Vector2(-40f, 50f), FontStyle.Bold);
            UIFactory.Label(card.transform, "Role", d.title, 22, UITheme.TextSoft, TextAnchor.UpperRight, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -46f), new Vector2(-40f, 30f));
            UIFactory.Label(card.transform, "Pouvoir", $"<b>{d.power.name}</b> — {FirstSentence(d.power.description)}", 21, UITheme.Text, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -104f), new Vector2(-40f, 58f));
            string[] labels = { "Puissance", "Protection", "Vigilance", "Intuition", "Entraide" };
            int[] values = { d.profile.puissance, d.profile.protection, d.profile.vigilance, d.profile.intuition, d.profile.entraide };
            for (int k = 0; k < 5; k++)
            {
                float y = 150f - k * 22f;
                UIFactory.Label(card.transform, labels[k], labels[k], 17, UITheme.TextSoft, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(90f, y), new Vector2(160f, 22f));
                for (int pip = 0; pip < 5; pip++)
                    UITheme.Icon(card.transform, "Pip", UITheme.IconDot, pip < values[k] ? d.color : new Color(1f, 1f, 1f, 0.14f), new Vector2(0f, 0f), new Vector2(200f + pip * 24f, y), 15f);
            }
            owners[i] = UIFactory.Label(card.transform, "Joueur", "", 23, UITheme.Gold, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(54f, 24f), new Vector2(-80f, 30f), FontStyle.Bold);
            checks[i] = UITheme.Icon(card.transform, "Choisi", UITheme.IconCheck, UITheme.Success, new Vector2(0f, 0f), new Vector2(30f, 24f), 28f);
        }

        static string FirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int dot = text.IndexOf(". ");                    // fin de phrase réelle (pas le « ! » d'une bulle « ! »)
            string first = dot > 0 ? text.Substring(0, dot + 1) : text;
            return first.Length > 96 ? first.Substring(0, 94).TrimEnd() + "…" : first;
        }

        void Update()
        {
            var session = GameSession.Instance;
            if (!session || !url) return;
            if (Time.unscaledTime >= nextUrl)
            {
                url.text = session.Phones && session.Phones.IsRunning ? $"Même Wi-Fi que la télévision, puis ouvrez {session.JoinUrl}" : "Téléphones indisponibles : jouez au clavier ou à la manette";
                nextUrl = Time.unscaledTime + 2f;
            }
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++)
            {
                var s = session.Slots[i];
                bool human = s.IsHuman;
                owners[i].text = human ? $"{s.owner}" : "Libre · joué par un bot";
                owners[i].color = human ? UITheme.Gold : UITheme.TextSoft;
                checks[i].enabled = human;
                var outline = borders[i].GetComponent<Outline>();
                if (outline)
                {
                    outline.effectColor = human ? roster.characters[i].color : UITheme.Line;
                    outline.effectDistance = human ? new Vector2(4f, -4f) : new Vector2(1.5f, -1.5f);
                }
                if (podiums[i]) podiums[i].SetSelected(human);
            }
            var k = Keyboard.current;
            if (k == null) return;
            if (k.spaceKey.wasPressedThisFrame) Join(session, 0);
            if (k.jKey.wasPressedThisFrame) Join(session, 1);
            if (keyboardChoice >= 0 && (k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame))
                Move(session, k.rightArrowKey.wasPressedThisFrame ? 1 : -1);
            if (k.upArrowKey.wasPressedThisFrame) MapCatalog.Step(-1);
            if (k.downArrowKey.wasPressedThisFrame) MapCatalog.Step(1);
            if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) MapCatalog.Select(0);
            if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) MapCatalog.Select(1);
            if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) MapCatalog.Select(2);
            RefreshMap();
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Launch();
        }

        int shownMap = -1;

        /// <summary>Le sélecteur de map : télévision (↑ ↓, 2 / 3 / 4) ou téléphones (◀ ▶ dans le salon).</summary>
        void RefreshMap()
        {
            if (!mapLabel || shownMap == MapCatalog.Selected) return;
            shownMap = MapCatalog.Selected;
            var m = MapCatalog.Current;
            mapLabel.text = $"◀   {m.title}   ▶";
            mapLabel.color = m.color;
            AudioManager.Play(Sfx.Click, Vector3.zero);
        }

        void Join(GameSession session, int scheme)
        {
            if (keyboardScheme == scheme) return;
            for (int i = 0; i < 4; i++)
                if (!session.Slots[i].IsReserved)
                {
                    keyboardChoice = i;
                    keyboardScheme = scheme;
                    session.Assign((CharacterId)i, new KeyboardInputSource(scheme), scheme == 0 ? "Clavier ZQSD" : "Clavier flèches");
                    return;
                }
        }

        void Move(GameSession session, int step)
        {
            for (int n = 1; n <= 4; n++)
            {
                int next = (keyboardChoice + step * n + 8) % 4;
                if (session.Slots[next].IsReserved) continue;
                var src = session.Slots[keyboardChoice].source;
                session.Unassign((CharacterId)keyboardChoice);
                session.Assign((CharacterId)next, src, keyboardScheme == 0 ? "Clavier ZQSD" : "Clavier flèches");
                keyboardChoice = next;
                AudioManager.Play(Sfx.Click, Vector3.zero);
                return;
            }
        }

        public void Launch()
        {
            if (starting) return;
            starting = true;
            ScreenFader.Instance.StartCoroutine(LoadLevel());   // le fondu survit au changement de scène
        }

        IEnumerator LoadLevel()
        {
            AudioManager.Play(Sfx.Success, Vector3.zero);
            yield return ScreenFader.Instance.Fade(1f, 0.8f);
            string scene = MapCatalog.Current.scene;
            SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(scene) ? scene : firstLevel);
            yield return null;
            yield return ScreenFader.Instance.Fade(0f, 0.8f);
        }
    }
}
