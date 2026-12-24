using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Victoire d'une map : un vrai moment de récompense, sans écran surchargé. Les quatre caméléons dansent sous les confettis,
    /// la caméra se rapproche lentement du groupe et tourne autour de lui, le nom du monde apparaît avec un éclat d'étoiles,
    /// puis un bilan court (portraits, temps, paliers, sauvetages) et la suite de l'aventure. Affichée une seule fois par map.
    /// </summary>
    public class VictoryScreen : MonoBehaviour
    {
        const float MinDuration = 11f;
        public bool Shown { get; private set; }
        public static int ShowCount { get; private set; }

        float startTime;
        int falls;
        readonly Dictionary<CharacterId, int> rescues = new Dictionary<CharacterId, int>();
        RectTransform root;

        void OnEnable()
        {
            startTime = Time.time;
            GameEvents.LevelCompleted += Show;
            GameEvents.CharacterFell += OnFell;
            GameEvents.CharacterRescued += OnRescued;
        }

        void OnDisable()
        {
            GameEvents.LevelCompleted -= Show;
            GameEvents.CharacterFell -= OnFell;
            GameEvents.CharacterRescued -= OnRescued;
        }

        void OnFell(ChameleonCharacter c) => falls++;

        void OnRescued(ChameleonCharacter saved, ChameleonCharacter rescuer)
        {
            if (!rescuer || rescuer == saved) return;
            rescues[rescuer.Id] = rescues.TryGetValue(rescuer.Id, out int n) ? n + 1 : 1;
        }

        void Show()
        {
            if (Shown) return;
            Shown = true;
            ShowCount++;
            var dir = LevelDirector.Current;
            if (dir) dir.victoryDuration = Mathf.Max(dir.victoryDuration, MinDuration);   // lu juste après, par la transition vers la suite
            StartCoroutine(Sequence(dir ? dir.victoryDuration : MinDuration, dir));
        }

        IEnumerator Sequence(float total, LevelDirector dir)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c) continue;
                c.Visual.PlayVictory(total + 2f);
                FxFactory.Burst(FxKind.Confetti, c.Center, c.Definition.color, 1f);
            }
            if (!AudioManager.MusicPlaying) AudioManager.PlayMusic(ProceduralAudio.VictoryMusic(), false);
            AudioManager.PlayUI(Sfx.PalierComplete);
            StartCoroutine(MoveCamera(total));

            var canvas = UIFactory.ScreenCanvas("Victoire", 30, transform);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            root = (RectTransform)canvas.transform;
            Shade(true);
            Shade(false);

            string scene = SceneManager.GetActiveScene().name;
            FeedbackQrPanel.Create(root, new Vector2(1f, 1f), new Vector2(-UITheme.SafeMargin, -UITheme.SafeMargin), 190f);   // avis des joueurs
            var ribbonBody = UIFactory.Surface(root, "Bandeau", new Vector2(0.5f, 1f), new Vector2(0f, -UITheme.SafeMargin), new Vector2(430f, 66f), UITheme.Sun, 33f);
            var ribbon = ribbonBody.transform.parent;
            UIFactory.Icon(ribbonBody.transform, "Trophee", UIIcon.Trophy, 34f, UITheme.Ink, new Vector2(0f, 0.5f), new Vector2(26f, 0f));
            UIFactory.TextFill(ribbonBody.transform, "Texte", "Monde réussi !", TextRole.Heading, UITheme.Ink, TextAlignmentOptions.Center, new Vector4(60f, 0f, 20f, 0f)).fontSize = 32f;
            // ombre douce derrière le nom du monde : devant des cristaux clairs, une bête ou un caméléon, il se perdait
            var veil = UIFactory.Panel(root, "Ombre_Titre", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -225f), new Vector2(1500f, 420f), UITheme.WithAlpha(UITheme.JungleDeep, 0.85f));
            veil.sprite = DesignKit.Radial;
            veil.type = Image.Type.Simple;
            var veilGroup = UIFactory.Group(veil);
            veilGroup.alpha = 0f;
            UIMotion.Fade(veilGroup, 1f, 0.6f);
            var title = UIFactory.Text(root, "Monde", GameText.MapName(scene), TextRole.Display, UITheme.Paper, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(720f, 110f), TextFx.Shadow);
            title.enableAutoSizing = true;                                  // jamais sous la carte d'avis, quel que soit le nom du monde
            title.fontSizeMin = 48f;
            title.fontSizeMax = 86f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            var line = UIFactory.Text(root, "Phrase", GameText.VictoryLine(scene), TextRole.Heading, UITheme.Paper, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(1600f, 56f), TextFx.Shadow);

            UIMotion.Pop(ribbon, 0.4f, 0.45f);
            UIBurst.Spawn((RectTransform)title.transform, UITheme.Sun, 22, 1.4f);
            UIMotion.Enter(UIFactory.Group(title), new Vector2(0f, -30f), UITheme.Slow, 0.15f);
            UIMotion.Enter(UIFactory.Group(line), new Vector2(0f, -20f), UITheme.Slow, 0.45f);

            yield return new WaitForSeconds(1.3f);
            BuildSummary(dir, total);
        }

        /// <summary>Voiles dégradés en haut et en bas : le texte reste lisible, le décor reste visible.</summary>
        void Shade(bool top)
        {
            var img = UIFactory.EdgeShade(root, top ? "Voile_Haut" : "Voile_Bas", top, 460f, UITheme.WithAlpha(UITheme.JungleDeep, 0.78f));
            var g = UIFactory.Group(img);
            g.alpha = 0f;
            UIMotion.Fade(g, 1f, 0.8f);
        }

        void BuildSummary(LevelDirector dir, float total)
        {
            bool shards = ColorShard.CountHere > 0;                     // maps de la campagne : une ligne de plus pour les éclats de couleur
            var body = UIFactory.Surface(root, "Bilan", new Vector2(0.5f, 0f), new Vector2(0f, UITheme.SafeMargin + 56f), new Vector2(1180f, shards ? 288f : 230f), UITheme.Cream, UITheme.RadiusL);
            var box = (RectTransform)body.transform.parent;
            UIMotion.Enter(UIFactory.Group(box), new Vector2(0f, -60f), UITheme.Slow);

            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++)
            {
                var def = roster.characters[i];
                float x = 54f + i * 148f;
                var portrait = UIFactory.Portrait(body.transform, "Portrait_" + i, def, 104f, new Vector2(0f, 1f), new Vector2(x - 6f, -26f), 5f);
                UIMotion.Pop(portrait.transform, 0.3f, 0.45f, 0.15f + i * 0.09f);
                UIFactory.Text(body.transform, "Nom_" + i, def.displayName, TextRole.Label, UITheme.Deep(def.color, 0.3f), TextAlignmentOptions.Center,
                    new Vector2(0f, 1f), new Vector2(x - 26f, -136f), new Vector2(144f, 34f)).font = UITheme.DisplayFont;
                if (rescues.TryGetValue(def.id, out int n) && n > 0)
                {
                    var tag = UIFactory.IconBadge(portrait.transform, "Sauvetages", UIIcon.Lifebuoy, 38f, UITheme.Success, UITheme.Paper, new Vector2(1f, 1f), new Vector2(8f, 6f));
                    UIFactory.Text(body.transform, "Sauvetages_" + i, n == 1 ? "1 sauvetage" : $"{n} sauvetages", TextRole.Caption, UITheme.InkSoft, TextAlignmentOptions.Center,
                        new Vector2(0f, 1f), new Vector2(x - 26f, -170f), new Vector2(144f, 28f));
                }
            }
            UIFactory.Panel(body.transform, "Separateur", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(650f, 4f), new Vector2(3f, 170f), UITheme.CreamShade, false);

            int zones = dir && dir.zones != null ? dir.zones.Length - 1 : 0;   // la finale n'est pas un palier : on annonce « Palier 6 sur 6 », puis « Finale »
            int totalRescues = 0;
            foreach (var r in rescues.Values) totalRescues += r;
            float seconds = Time.time - startTime;
            Stat(body.transform, 0, UIIcon.Timer, "Temps", $"{Mathf.FloorToInt(seconds / 60f)} min {Mathf.FloorToInt(seconds % 60f):00} s");
            Stat(body.transform, 1, UIIcon.FlagCheckered, "Paliers", zones > 0 ? $"{zones} sur {zones}" : "Tous");
            Stat(body.transform, 2, UIIcon.Lifebuoy, "Sauvetages", totalRescues.ToString());
            if (shards) Stat(body.transform, 3, UIIcon.Diamond, "Éclats de couleur", $"{ColorShard.FoundHere} sur {ColorShard.PerMap}");

            // la suite de l'aventure, avec le temps restant avant d'y aller
            string next = dir ? dir.NextScene : "";
            bool nextIsWorld = false;
            foreach (var m in MapCatalog.Maps) if (m.scene == next) nextIsWorld = true;
            var track = UIFactory.Panel(body.transform, "Attente", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(1100f, 8f), UITheme.CreamShade);
            track.sprite = UISprites.Rounded(4f);
            var fill = UIFactory.Panel(track.transform, "Progression", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, UITheme.Sun);
            fill.sprite = UISprites.Rounded(4f);
            float remaining = Mathf.Max(1f, total - 1.3f);
            UIMotion.Run(fill, "attente", remaining, Ease.Linear, k => fill.rectTransform.anchorMax = new Vector2(k, 1f));
            var nextText = UIFactory.Text(root, "Suite", nextIsWorld ? $"Prochain monde : <b>{GameText.MapName(next)}</b>" : "Retour à l'accueil",
                TextRole.Body, UITheme.Paper, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, UITheme.SafeMargin - 6f), new Vector2(1180f, 44f), TextFx.Shadow);
            UIFactory.Icon(nextText.transform, "Fleche", nextIsWorld ? UIIcon.ArrowRight : UIIcon.House, 28f, UITheme.Sun, new Vector2(0.5f, 0.5f),
                new Vector2(nextText.GetPreferredValues().x * 0.5f + 30f, 0f));
            UIMotion.Enter(UIFactory.Group(nextText), new Vector2(0f, -16f), UITheme.Slow, 0.6f);
        }

        static void Stat(Transform parent, int row, string icon, string label, string value)
        {
            float y = -34f - row * 58f;
            UIFactory.IconBadge(parent, "Stat_" + row, icon, 46f, UITheme.Jungle, UITheme.Sun, new Vector2(0f, 1f), new Vector2(690f, y));
            UIFactory.Text(parent, "Libelle_" + row, label, TextRole.Label, UITheme.InkSoft, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(752f, y - 4f), new Vector2(200f, 40f));
            var v = UIFactory.Text(parent, "Valeur_" + row, value, TextRole.Heading, UITheme.Ink, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(-40f, y - 2f), new Vector2(260f, 44f));
            v.fontSize = 32f;
            UIMotion.Pop(v.transform, 0.6f, 0.35f, 0.4f + row * 0.12f);
        }

        /// <summary>La caméra du groupe se rapproche et pivote lentement : on profite des personnages et du décor.</summary>
        IEnumerator MoveCamera(float total)
        {
            var cam = GroupCamera.Main;
            if (!cam) yield break;
            var from = cam.offset;
            var to = Quaternion.Euler(0f, UIMotion.Reduced ? 0f : 26f, 0f) * new Vector3(from.x, from.y * 0.56f, from.z * 0.74f);
            var finale = FindFirstObjectByType<Level02.RainbowFinale>();
            if (finale && finale.ShowsRainbow) to = new Vector3(from.x, from.y * 0.34f, from.z * 1.15f);
            float duration = Mathf.Min(total, 8f), t = 0f;
            while (t < duration && cam)
            {
                t += Time.deltaTime;
                cam.offset = Vector3.Lerp(from, to, UIMotion.Evaluate(Ease.InOutCubic, Mathf.Clamp01(t / duration)));
                yield return null;
            }
        }
    }
}
