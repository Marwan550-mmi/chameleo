using UnityEngine;

namespace Chameleo
{
    /// <summary>Les maps de la campagne, dans l'ordre, et la map choisie à l'accueil (télévision ou téléphones).
    /// Depuis décembre 2026 : la grande forêt ouvre la campagne et la map 3 est la reprise de niveau_03.blend
    /// (Niveau03_GrottesLumiere).</summary>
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
            new Entry("Niveau04_Archipel", "Map 5 — L'archipel des vents", new Color(1f, 0.55f, 0.4f)),   // la scène garde son nom d'origine
        };

        public const string Home = "Accueil";

        /// <summary>
        /// Salle témoin : une séquence de jeu complète hors campagne (piège, ennemi, énigme, deux pouvoirs combinés), le modèle
        /// d'exigence des maps. Ouverte par « -chameleo-map salle » ou « ?map=salle » (version navigateur).
        /// </summary>
        public static readonly Entry Salle = new Entry("Salle_Temoin", "Salle témoin — la clairière du gardien", new Color(0.95f, 0.8f, 0.35f));
        public const string SalleKey = "salle";
        /// <summary>« L'archipel des vents », map 5 (janvier 2027) : s'ouvre aussi directement par « -chameleo-map archipel » ou « ?map=archipel ».</summary>
        public static readonly Entry Archipel = Maps[4];
        public const string ArchipelKey = "archipel";

        static Entry? extra;
        /// <summary>Une map hors campagne est choisie (salle témoin), ou l'archipel par son adresse directe : « Jouer » l'ouvre sans passer par le choix des mondes.</summary>
        public static bool SalleSelected => extra.HasValue;
        public static void SelectSalle() => extra = Salle;

        /// <summary>Choisit une map hors campagne par son nom ; faux si ce nom n'en désigne aucune.</summary>
        public static bool SelectExtra(string key)
        {
            if (string.Equals(key, SalleKey, System.StringComparison.OrdinalIgnoreCase)) extra = Salle;
            else if (string.Equals(key, ArchipelKey, System.StringComparison.OrdinalIgnoreCase)) extra = Archipel;
            else return false;
            return true;
        }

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
            if (Imposed >= 0) return Home;                        // niveau imposé à distance : pas de suite de campagne
            return i + 1 < Maps.Length ? Maps[i + 1].scene : Home;
        }

        public static int Selected { get; private set; }
        public static Entry Current => extra ?? Maps[Selected];

        public static void Select(int index)
        {
            extra = null;
            if (Imposed >= 0) index = Imposed;
            Selected = ((index % Maps.Length) + Maps.Length) % Maps.Length;
        }

        /// <summary>Niveau imposé depuis le tableau de bord (SuiviDistant) : le seul jouable ; -1 = choix libre.</summary>
        public static int Imposed { get; private set; } = -1;
        public static void Impose(int index)
        {
            Imposed = index >= 0 && index < Maps.Length ? index : -1;
            if (Imposed >= 0) Select(Imposed);
        }
        public static void Step(int delta) => Select(Selected + delta);
    }
}
