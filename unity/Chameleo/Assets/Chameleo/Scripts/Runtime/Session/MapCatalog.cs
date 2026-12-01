using UnityEngine;

namespace Chameleo
{
    /// <summary>Les maps jouables, dans l'ordre, et la map choisie à l'accueil (télévision ou téléphones).</summary>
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
            new Entry("Niveau02_ChutesEmeraude", "Map 2 — Les chutes d'émeraude", new Color(0.45f, 0.95f, 0.6f)),
            new Entry("Niveau03_GrottesCristal", "Map 3 — Les grottes de cristal", new Color(0.5f, 0.75f, 1f)),
            new Entry("Niveau04_Canopee", "Map 4 — La canopée", new Color(1f, 0.65f, 0.3f)),
        };

        public static int Selected { get; private set; }
        public static Entry Current => Maps[Selected];

        public static void Select(int index) => Selected = ((index % Maps.Length) + Maps.Length) % Maps.Length;
        public static void Step(int delta) => Select(Selected + delta);
    }
}
