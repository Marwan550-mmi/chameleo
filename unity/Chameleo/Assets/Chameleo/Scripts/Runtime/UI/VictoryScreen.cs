using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Écran de fin de map : titre, phrase propre à la map, les quatre caméléons mis en valeur, bilan et suite du voyage.</summary>
    public class VictoryScreen : MonoBehaviour
    {
        RectTransform panel;
        Text title, line, stats, next;
        Image dim;
        Image[] medals;
        Text[] names;
        public bool Shown { get; private set; }
        public int ShowCount { get; private set; }

        public void Build(Transform root)
        {
            dim = UIFactory.Panel(root, "Voile", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.06f, 0.55f), false);
            var card = UITheme.Card(root, "Victoire", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1240f, 640f), new Color(0.06f, 0.09f, 0.15f, 0.94f), 10f);
            panel = (RectTransform)card.transform.parent;
            UIFactory.Panel(card.transform, "Bandeau", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 10f), UITheme.Gold);
            UITheme.Icon(card.transform, "Etoile", UITheme.IconStar, UITheme.Gold, new Vector2(0.5f, 1f), new Vector2(0f, -86f), 96f);
            title = UIFactory.Label(card.transform, "Titre", "", 74, UITheme.Gold, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -178f), new Vector2(-60f, 90f), FontStyle.Bold);
            line = UIFactory.Label(card.transform, "Phrase", "", 32, UITheme.Text, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -244f), new Vector2(-80f, 50f));
            medals = new Image[4];
            names = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * 250f;
                medals[i] = UITheme.Icon(card.transform, "Medaille_" + i, UITheme.IconDot, Color.white, new Vector2(0.5f, 0.5f), new Vector2(x, -30f), 120f);
                UITheme.Icon(medals[i].transform, "Etoile", UITheme.IconStar, new Color(1f, 1f, 1f, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, 64f);
                names[i] = UIFactory.Label(card.transform, "Nom_" + i, "", 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -118f), new Vector2(240f, 40f), FontStyle.Bold);
            }
            stats = UIFactory.Label(card.transform, "Bilan", "", 28, UITheme.TextSoft, TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 120f), new Vector2(-80f, 40f));
            next = UIFactory.Label(card.transform, "Suite", "", 26, UITheme.Gold, TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 64f), new Vector2(-80f, 36f), FontStyle.Bold);
            UIPop.On(panel.gameObject);
            panel.gameObject.SetActive(false);
            dim.gameObject.SetActive(false);
        }

        public void Show()
        {
            if (Shown) return;                                    // une seule fois par map
            Shown = true;
            ShowCount++;
            var d = LevelDirector.Current;
            string scene = d ? d.gameObject.scene.name : "";
            title.text = $"{GameText.MapName(scene)} : réussie !";
            line.text = GameText.VictoryLine(scene);
            for (int i = 0; i < 4; i++)
            {
                var c = ChameleonCharacter.Find((CharacterId)i);
                medals[i].color = c ? c.Definition.color : Color.gray;
                names[i].text = c ? c.DisplayName : "";
                names[i].color = c ? Color.Lerp(c.Definition.color, Color.white, 0.25f) : Color.white;
            }
            float t = d ? Time.time - d.StartTime : 0f;
            stats.text = $"Temps {(int)(t / 60f)} min {(int)(t % 60f):00} s   ·   Chutes {(d ? d.Falls : 0)}   ·   Sauvetages {(d ? d.Rescues : 0)}";
            string following = d && !string.IsNullOrEmpty(d.nextScene) && d.nextScene != "Accueil" ? "Prochaine étape : " + GameText.MapName(d.nextScene) : "Retour à l'accueil";
            next.text = following;
            dim.gameObject.SetActive(true);
            panel.gameObject.SetActive(true);
            panel.GetComponent<UIPop>().Show(0.6f, 0.6f);
            UIBurst.Spawn(panel, UITheme.Gold, 26);
        }
    }
}
