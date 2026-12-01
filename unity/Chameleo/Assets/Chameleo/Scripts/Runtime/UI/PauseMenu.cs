using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Pause (Échap, P ou Start) : le jeu s'arrête, le décor se floute et s'assombrit. Quatre actions réelles — reprendre,
    /// recommencer le monde (confirmation par un second appui), paramètres, retour à l'accueil — et, à côté, l'équipe
    /// (qui joue quel caméléon) avec le QR pour qu'un joueur rejoigne en cours de partie.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool Paused { get; private set; }

        RectTransform root, column, side;
        CanvasGroup group;
        Image scrim;
        readonly List<UIButton> buttons = new List<UIButton>();
        readonly List<(TMP_Text owner, TMP_Text device)> team = new List<(TMP_Text, TMP_Text)>();
        SettingsPanel settings;
        int focus, confirming = -1;
        bool leaving;

        void Start()
        {
            var canvas = UIFactory.ScreenCanvas("Pause", 40, transform);
            root = (RectTransform)canvas.transform;
            group = UIFactory.Group(root);
            group.blocksRaycasts = true;
            scrim = UIFactory.Panel(root, "Voile", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.WithAlpha(UITheme.JungleDeep, 0.55f), false);
            scrim.raycastTarget = true;

            column = UIFactory.Node(root, "Actions", new Vector2(0.5f, 0.5f), new Vector2(-250f, 0f), new Vector2(520f, 620f));
            UIFactory.Text(column, "Titre", "Pause", TextRole.Display, UITheme.Paper, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(520f, 100f), TextFx.Shadow);
            var scene = SceneManager.GetActiveScene().name;
            UIFactory.Text(column, "Monde", GameText.MapName(scene), TextRole.Body, UITheme.PaperSoft, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(4f, -96f), new Vector2(520f, 40f), TextFx.Shadow);
            AddButton("Reprendre", UIIcon.Play, UIButton.Kind.Primary, 0, Resume);
            AddButton("Recommencer le monde", UIIcon.ArrowCounterClockwise, UIButton.Kind.Secondary, 1, () => Confirm(1, Restart));
            AddButton("Paramètres", UIIcon.GearSix, UIButton.Kind.Secondary, 2, OpenSettings);
            AddButton("Retour à l'accueil", UIIcon.House, UIButton.Kind.Secondary, 3, () => Confirm(3, Home));
            UIFactory.Text(column, "Aide", "↑ ↓ choisir · Entrée valider · Échap reprendre", TextRole.Caption, UITheme.PaperSoft, TextAlignmentOptions.Left,
                new Vector2(0f, 0f), new Vector2(4f, 0f), new Vector2(520f, 30f), TextFx.Shadow);

            BuildSide();
            settings = new SettingsPanel(root);
            settings.Closed += () => SetFocus(2);
            root.gameObject.SetActive(false);
        }

        void AddButton(string label, string icon, UIButton.Kind kind, int index, System.Action action)
        {
            var b = UIButton.Create(column, "Bouton_" + index, label, icon, kind, new Vector2(0f, 1f), new Vector2(0f, -170f - index * 100f), new Vector2(480f, 84f));
            b.Clicked += action;
            b.Hovered += () => SetFocus(index, false);
            buttons.Add(b);
        }

        /// <summary>Équipe et QR : qui joue quel caméléon, et comment rejoindre en cours de partie.</summary>
        void BuildSide()
        {
            side = UIFactory.Node(root, "Equipe", new Vector2(0.5f, 0.5f), new Vector2(330f, 0f), new Vector2(560f, 620f));
            var body = UIFactory.Surface(side, "Carte", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(560f, 420f), UITheme.Cream, UITheme.RadiusL);
            UIFactory.Text(body.transform, "Titre", "L'équipe", TextRole.Heading, UITheme.Ink, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(32f, -24f), new Vector2(400f, 50f));
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++)
            {
                var def = roster.characters[i];
                float y = -96f - i * 78f;
                UIFactory.Portrait(body.transform, "Portrait_" + i, def, 60f, new Vector2(0f, 1f), new Vector2(30f, y), 3f);
                UIFactory.Text(body.transform, "Nom_" + i, def.displayName, TextRole.Body, UITheme.Deep(def.color, 0.3f), TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(106f, y - 2f), new Vector2(180f, 56f)).font = UITheme.DisplayFont;
                var device = UIFactory.Icon(body.transform, "Manette_" + i, UIIcon.Robot, 26f, UITheme.InkSoft, new Vector2(0f, 1f), new Vector2(286f, y - 10f));
                var owner = UIFactory.Text(body.transform, "Joueur_" + i, "", TextRole.Label, UITheme.InkSoft, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(330f, y - 2f), new Vector2(210f, 56f));
                team.Add((owner, device));
            }
            JoinQrPanel.Create(side, new Vector2(0.5f, 0f), new Vector2(0f, 12f), 150f, "Rejoindre la partie");
        }

        void RefreshTeam()
        {
            var session = GameSession.Instance;
            for (int i = 0; i < team.Count; i++)
            {
                var slot = session ? session.Slots[i] : null;
                bool human = slot != null && slot.IsHuman;
                bool away = slot != null && slot.IsReserved && !slot.IsHuman;
                team[i].owner.text = human ? slot.owner : away ? $"{slot.owner} (reconnexion…)" : "Bot";
                team[i].owner.color = human ? UITheme.Ink : UITheme.InkSoft;
                team[i].device.text = away ? UIIcon.WifiSlash : GameText.DeviceIcon(human ? slot.kind : ControllerKind.Bot);
                team[i].device.color = human ? UITheme.Ink : away ? UITheme.Alert : UITheme.InkSoft;
            }
        }

        void Update()
        {
            if (!root || leaving) return;
            bool finished = LevelDirector.Current && LevelDirector.Current.LevelFinished;
            if (!Paused)
            {
                if (!finished && MenuInput.Pause) Open();
                return;
            }
            if (settings.IsOpen) { settings.Tick(); return; }
            if (MenuInput.Pause || MenuInput.Back) { Resume(); return; }
            if (MenuInput.Up) SetFocus((focus + buttons.Count - 1) % buttons.Count);
            if (MenuInput.Down) SetFocus((focus + 1) % buttons.Count);
            if (MenuInput.Confirm) buttons[focus].Press();
        }

        void SetFocus(int index, bool sound = true)
        {
            if (index != confirming && confirming >= 0) ResetConfirm();
            focus = index;
            for (int i = 0; i < buttons.Count; i++) buttons[i].SetFocused(i == focus, sound && i == focus);
        }

        /// <summary>Ouvre la pause (touche Échap, P, Start — ou la visite automatique des écrans).</summary>
        public void Open()
        {
            Paused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            root.gameObject.SetActive(true);
            RefreshTeam();
            group.alpha = 0f;
            UIMotion.Fade(group, 1f, UITheme.Base);
            UIMotion.Enter(UIFactory.Group(column), new Vector2(-50f, 0f), new Vector2(-250f, 0f), UITheme.Slow);
            UIMotion.Enter(UIFactory.Group(side), new Vector2(50f, 0f), new Vector2(330f, 0f), UITheme.Slow, 0.05f);
            UIBlur.Set(1f, UITheme.Slow);
            AudioManager.PlayUI(Sfx.UiSelect);
            confirming = -1;
            SetFocus(0, false);
        }

        public void Resume()
        {
            if (settings.IsOpen) settings.Close();
            Paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioManager.PlayUI(Sfx.UiBack);
            UIBlur.Set(0f, UITheme.Base);
            UIMotion.Fade(group, 0f, UITheme.Fast, Ease.InCubic, 0f, () => { if (!Paused && root) root.gameObject.SetActive(false); });
        }

        void OpenSettings() => settings.Open();

        /// <summary>Action qui fait perdre la progression : un premier appui demande confirmation, le second l'exécute.</summary>
        void Confirm(int index, System.Action action)
        {
            if (confirming == index) { action(); return; }
            ResetConfirm();
            confirming = index;
            buttons[index].SetLabel(index == 1 ? "Sûr ? La progression repart à zéro" : "Sûr ? La partie s'arrête");
            UIMotion.Punch(buttons[index].transform, 0.05f);
        }

        void ResetConfirm()
        {
            if (confirming == 1) buttons[1].SetLabel("Recommencer le monde");
            if (confirming == 3) buttons[3].SetLabel("Retour à l'accueil");
            confirming = -1;
        }

        void Restart() => StartCoroutine(Leave(SceneManager.GetActiveScene().name));
        void Home() => StartCoroutine(Leave("Accueil"));

        IEnumerator Leave(string scene)
        {
            leaving = true;
            Paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(1f, 0.5f);
            UIBlur.Set(0f, 0f);
            SceneManager.LoadScene(scene);
        }

        void OnDestroy()
        {
            if (!Paused) return;
            Paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }
}
