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
                [1] = new Entry(CharacterId.Calea, TrialTeaser.Style.Fissures, "Tout n'est pas solide ici…"),
                [2] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Lueur, "Une souche creuse, ça résonne !"),
                [3] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "L'ordre est caché."),
            },
            ["Niveau01_GrandeForet"] = new Dictionary<int, Entry>
            {
                [1] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Lueur, "Cette pierre branle : il faut du poids !"),
                [4] = new Entry(CharacterId.Calea, TrialTeaser.Style.Lueur, "Quelque chose rôde. Gardez les buissons !"),
                [6] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "Trois leviers, une seule couleur."),
            },
            ["Niveau02_ChutesEmeraude"] = new Dictionary<int, Entry>
            {
                [2] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Fissures, "Le passage est bouché : poussez fort !"),
                [4] = new Entry(CharacterId.Calea, TrialTeaser.Style.Lueur, "On nous observe. Camouflez-vous !"),
                [5] = new Entry(CharacterId.Caleon, TrialTeaser.Style.Lueur, "Une plaque, une longue langue…"),
                [7] = new Entry(CharacterId.Calea, TrialTeaser.Style.Lueur, "L'eau bouge : choisissez le bon moment."),
            },
            ["Niveau03_GrottesLumiere"] = new Dictionary<int, Entry>
            {
                [1] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "Un seul cristal porte le pont."),
                [2] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Lueur, "Écoutez le cristal : à chacun sa dalle !"),
                [4] = new Entry(CharacterId.Calea, TrialTeaser.Style.Lueur, "Le chemin dort dans le noir. Réveille-le !"),
                [5] = new Entry(CharacterId.Calea, TrialTeaser.Style.Lueur, "Le noir respire. Repérez les niches !"),
                [6] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "Un pont dort au fond de l'abîme."),
            },
            ["Niveau04_Canopee"] = new Dictionary<int, Entry>
            {
                [1] = new Entry(CharacterId.Caleane, TrialTeaser.Style.Revelation, "Une seule feuille tient par rangée."),
                [2] = new Entry(CharacterId.Caleo, TrialTeaser.Style.Lueur, "Tous sur la branche, et hop !"),
                [3] = new Entry(CharacterId.Calea, TrialTeaser.Style.Lueur, "Le ciel n'est pas vide. D'abri en abri !"),
                [4] = new Entry(CharacterId.Caleon, TrialTeaser.Style.Lueur, "Le vent se lève : restez sous le dôme."),
            },
        };

        /// <summary>Ce palier a sa présentation en images : inutile de répéter la consigne par un message.</summary>
        public static bool Presents(PuzzleZone zone) => zone && zone.GetComponentInChildren<TrialTeaser>(true);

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
            var mechanism = e.featured == CharacterId.Caleo || e.featured == CharacterId.Caleon ? MechanismOf(zone, e.featured) : null;
            go.transform.position = mechanism ? mechanism.position : FocusOf(zone);
            var teaser = go.AddComponent<TrialTeaser>();
            if (mechanism) teaser.glow = mechanism.GetComponentsInChildren<Renderer>();
            teaser.zone = zone;
            teaser.featured = e.featured;
            teaser.style = e.style;
            teaser.title = zone.title;
            teaser.line = e.line;
        }

        /// <summary>
        /// Le mécanisme lui-même pour Caléo (ce que sa force actionne) et Caléon (sa plaque) ; jamais pour Caléa ni Caléane : leur
        /// pouvoir sert justement à trouver ce qui est caché, la présentation ne montre que le lieu.
        /// </summary>
        static Transform MechanismOf(PuzzleZone zone, CharacterId who)
        {
            if (who == CharacterId.Caleon)
            {
                foreach (var p in zone.GetComponentsInChildren<PressurePlate>()) if (p.requireSpecific && p.requiredCharacter == who) return p.transform;
                return null;
            }
            foreach (var f in zone.GetComponentsInChildren<IForceInteractable>())
                if (!(f is IDanger) && f.IsForceAvailable && f is Component c) return c.transform;
            return null;
        }

        /// <summary>Lieu de l'épreuve : entre l'entrée et la sortie du palier, plus près de l'obstacle que du point de départ.</summary>
        static Vector3 FocusOf(PuzzleZone zone)
        {
            if (zone is Level02.Palier4Serpents s && s.path.Length > 0) return s.path[s.path.Length / 2].position;      // un couloir coudé : la ligne droite tombe dans l'eau
            Vector3 start = zone.checkpoint ? zone.checkpoint.transform.position : zone.transform.position;
            Vector3 exit = zone.exitPoint ? zone.exitPoint.position : zone.transform.position;
            return Vector3.Lerp(start, exit, 0.6f);
        }
    }
}
