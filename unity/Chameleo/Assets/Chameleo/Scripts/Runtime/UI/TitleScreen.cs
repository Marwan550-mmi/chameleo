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
            UIFactory.Panel(root, "Fond", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.12f, 0.1f, 0.55f), false);
            UIFactory.Label(root, "Titre", "Chaméléo", 150, new Color(0.55f, 1f, 0.6f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(1400f, 180f), FontStyle.Bold);
            UIFactory.Label(root, "Sous_titre", "Un jeu coopératif pour 1 à 4 caméléons — la télévision affiche, les téléphones servent de manettes", 28, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -235f), new Vector2(1250f, 50f));
            mapLabel = UIFactory.Label(root, "Map", "", 40, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 175f), new Vector2(1300f, 56f), FontStyle.Bold);
            UIFactory.Label(root, "Map_Aide", "Choisir le monde : ↑ ↓ ou 2 / 3 / 4 (ou ◀ ▶ sur un téléphone)", 22, new Color(0.85f, 0.95f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 135f), new Vector2(1300f, 30f));
            url = UIFactory.Label(root, "Adresse", "", 34, new Color(1f, 0.95f, 0.6f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -300f), new Vector2(1250f, 60f), FontStyle.Bold);
            JoinQrPanel.Create(root, new Vector2(1f, 1f), new Vector2(-30f, -30f), 300f, "Scanne pour jouer");
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++) BuildCard(root, roster.characters[i], i);
            UIFactory.Label(root, "Aide", "Clavier pour tester : Espace = rejoindre (ZQSD) · J = rejoindre (flèches) · ← → = changer de caméléon · Entrée = jouer\nLes places libres sont jouées par des bots.", 24, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1700f, 80f));
        }

        void OnDestroy()
        {
            var session = GameSession.Instance;
            if (session && session.Phones) session.Phones.StartRequested -= Launch;
        }

        void BuildCard(Transform root, CharacterDefinition d, int i)
        {
            var p = UIFactory.Panel(root, "Carte_" + d.displayName, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2((i - 1.5f) * 430f, -110f), new Vector2(400f, 470f), new Color(0.05f, 0.07f, 0.1f, 0.85f));
            UIFactory.Panel(p.transform, "Couleur", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 14f), d.color);
            UIFactory.Label(p.transform, "Nom", d.displayName, 44, d.color, TextAnchor.UpperCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -50f), new Vector2(0f, 56f), FontStyle.Bold);
            UIFactory.Label(p.transform, "Titre", d.title + (!d.modelPrefab ? " (modèle provisoire)" : ""), 22, Color.white, TextAnchor.UpperCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -92f), new Vector2(0f, 30f));
            UIFactory.Label(p.transform, "Pouvoir", $"Pouvoir : {d.power.name}\n{d.power.description}", 20, new Color(0.85f, 0.95f, 1f), TextAnchor.UpperCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -170f), new Vector2(-30f, 110f));
            string[] labels = { "Puissance", "Protection", "Vigilance", "Intuition", "Entraide" };
            int[] values = { d.profile.puissance, d.profile.protection, d.profile.vigilance, d.profile.intuition, d.profile.entraide };
            for (int k = 0; k < 5; k++)
            {
                float y = 190f - k * 28f;
                UIFactory.Label(p.transform, labels[k], labels[k], 18, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(110f, y), new Vector2(180f, 26f));
                UIFactory.Bar(p.transform, labels[k] + "_Barre", Vector2.zero, new Vector2(160f, 12f), new Color(1f, 1f, 1f, 0.12f), d.color, out var fill);
                var bar = (RectTransform)fill.transform.parent;
                bar.anchorMin = bar.anchorMax = new Vector2(0f, 0f);
                bar.anchoredPosition = new Vector2(290f, y);
                fill.fillAmount = values[k] / 5f;
            }
            owners[i] = UIFactory.Label(p.transform, "Joueur", "Bot", 26, new Color(1f, 0.95f, 0.6f), TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 30f), new Vector2(0f, 40f), FontStyle.Bold);
        }

        void Update()
        {
            var session = GameSession.Instance;
            if (!session || !url) return;
            if (Time.unscaledTime >= nextUrl) url.text = session.Phones && session.Phones.IsRunning ? $"Sur le même Wi-Fi, ouvrez {session.JoinUrl} sur chaque téléphone" : "Serveur des téléphones indisponible : jeu au clavier ou à la manette";
            if (Time.unscaledTime >= nextUrl) nextUrl = Time.unscaledTime + 2f;
            for (int i = 0; i < 4; i++)
            {
                var s = session.Slots[i];
                owners[i].text = s.IsHuman ? $"{s.owner} ({s.kind})" : "Bot";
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
            mapLabel.text = $"◀  {m.title}  ▶";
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
