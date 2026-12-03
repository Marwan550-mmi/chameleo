using UnityEngine;

namespace Chameleo
{
    /// <summary>Les maps de la campagne, dans l'ordre, et la map choisie à l'accueil (télévision ou téléphones).
    /// Depuis décembre 2026 : la grande forêt ouvre la campagne et la map 3 est la reprise de niveau_03.blend
    /// (Niveau03_GrottesLumiere) ; l'ancienne map 3 (Niveau03_GrottesCristal, décor GLB) reste dans le projet, hors campagne.</summary>
    public static class MapCatalog
    {
        public readonly struct Entry
        {
            public readonly string scene, title;
            public readonly Color color;
            public Entry(string scene, string title, Color color) { this.scene = scene; this.title = title; this.color = color; }
        }

        public static readonly Entry[] Maps =
        {
            new Entry("Niveau01_GrandeForet", "Map 1 — La grande forêt", new Color(0.55f, 0.85f, 0.4f)),
            new Entry("Niveau02_ChutesEmeraude", "Map 2 — Les chutes d'émeraude", new Color(0.45f, 0.95f, 0.6f)),
            new Entry("Niveau03_GrottesLumiere", "Map 3 — Les grottes de cristal", new Color(0.5f, 0.75f, 1f)),
            new Entry("Niveau04_Canopee", "Map 4 — La canopée", new Color(1f, 0.65f, 0.3f)),
        };

        public const string Home = "Accueil";

        public static int IndexOf(string scene)
        {
            for (int i = 0; i < Maps.Length; i++) if (Maps[i].scene == scene) return i;
            return -1;
        }

        /// <summary>Scène qui suit <paramref name="scene"/> dans la campagne (l'accueil après la dernière) ; null hors campagne.</summary>
        public static string NextOf(string scene)
        {
            int i = IndexOf(scene);
            if (i < 0) return null;
            return i + 1 < Maps.Length ? Maps[i + 1].scene : Home;
        }

        public static int Selected { get; private set; }
        public static Entry Current => Maps[Selected];

        public static void Select(int index) => Selected = ((index % Maps.Length) + Maps.Length) % Maps.Length;
        public static void Step(int delta) => Select(Selected + delta);
    }
}
