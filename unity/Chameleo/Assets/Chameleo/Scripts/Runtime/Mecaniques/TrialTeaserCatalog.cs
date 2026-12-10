using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Teasers des épreuves où un pouvoir précis fait la différence (salle témoin et quatre maps) : posés au chargement de la
    /// scène sur le palier concerné, joués peu après son début, sur la télé uniquement. Les paliers sans pouvoir dominant
    /// (rassemblements, traversées à la langue) n'en ont pas : un teaser doit rester rare pour garder sa force.
    /// </summary>
    public static class TrialTeaserCatalog
    {
        struct Entry
        {
            public CharacterId featured;
            public TrialTeaser.Style style;
            public string line;

            public Entry(CharacterId featured, TrialTeaser.Style style, string line)
            {
                this.featured = featured;
                this.style = style;
                this.line = line;
            }
        }

        static readonly Dictionary<string, Dictionary<int, Entry>> Entries = new Dictionary<string, Dictionary<int, Entry>>
        {
            ["Salle_Temoin"] = new Dictionary<int, Entry>
            {
                [1] = new Entry(CharacterId.Calea, TrialTeaser.Style.Fissures, "Certaines dalles vont céder : la vigilance de Caléa les montre avant qu'on y marche."),
                [2] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Attaque, "Le serpent guette la clairière : la force de Caléo sur la souche creuse l'attire ailleurs."),
                [3] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "L'ordre des symboles est invisible : la révélation de Caléane le fait apparaître."),
            },
            ["Niveau01_GrandeForet"] = new Dictionary<int, Entry>
            {
                [1] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Lueur, "Seules la pierre bleue puis l'orange tiennent : la force de Caléo stabilise l'orange."),
                [3] = new Entry(CharacterId.Calea, TrialTeaser.Style.Attaque, "Un esprit invisible plonge sur ce qui bouge : la vigilance de Caléa annonce chaque piqué."),
                [4] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "Trois leviers identiques : le prisme de Caléane révèle leurs couleurs et celle du pont, Caléo tire le bon."),
            },
            ["Niveau02_ChutesEmeraude"] = new Dictionary<int, Entry>
            {
                [2] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Fissures, "Des rondins bloquent le passage : seule la force de Caléo peut les pousser."),
                [4] = new Entry(CharacterId.Calea, TrialTeaser.Style.Attaque, "Des serpents surveillent la berge : la vigilance de Caléa les signale avant qu'ils ne vous voient."),
                [7] = new Entry(CharacterId.Calea, TrialTeaser.Style.Attaque, "Les poissons bondissent du fleuve : la vigilance de Caléa annonce leurs sauts."),
            },
            ["Niveau03_GrottesLumiere"] = new Dictionary<int, Entry>
            {
                [2] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Fissures, "Un amas de cristal ferme le couloir : seule la force de Caléo peut le briser."),
                [6] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "Le pont dort au fond de l'abîme : la révélation de Caléane le réveille."),
            },
            ["Niveau04_Canopee"] = new Dictionary<int, Entry>
            {
                [1] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "Une seule feuille par rangée est solide : la révélation de Caléane la montre."),
                [2] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Lueur, "La branche-catapulte attend : la force de Caléo propulse toute l'équipe."),
                [3] = new Entry(CharacterId.Calea, TrialTeaser.Style.Attaque, "Un rapace plonge sur qui reste à découvert : la vigilance de Caléa prévient avant le piqué."),
            },
        };

        /// <summary>Nombre d'épreuves présentées dans une scène (tests).</summary>
        public static int CountFor(string scene) => Entries.TryGetValue(scene, out var zones) ? zones.Count : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Entries.TryGetValue(scene.name, out var byIndex)) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var zone in root.GetComponentsInChildren<PuzzleZone>(true))
                {
                    if (!byIndex.TryGetValue(zone.index, out var e) || zone.GetComponentInChildren<TrialTeaser>(true)) continue;
                    Attach(zone, e);
                }
        }

        static void Attach(PuzzleZone zone, Entry e)
        {
            var go = new GameObject("Teaser_" + zone.index);
            go.transform.SetParent(zone.transform, false);
            go.transform.position = FocusOf(zone);
            var teaser = go.AddComponent<TrialTeaser>();
            teaser.zone = zone;
            teaser.featured = e.featured;
            teaser.style = e.style;
            teaser.title = zone.title;
            teaser.line = e.line;
        }

        /// <summary>Lieu de l'épreuve : entre l'entrée et la sortie du palier, plus près de l'obstacle que du point de départ.</summary>
        static Vector3 FocusOf(PuzzleZone zone)
        {
            Vector3 start = zone.checkpoint ? zone.checkpoint.transform.position : zone.transform.position;
            Vector3 exit = zone.exitPoint ? zone.exitPoint.position : zone.transform.position;
            return Vector3.Lerp(start, exit, 0.6f);
        }
    }
}
