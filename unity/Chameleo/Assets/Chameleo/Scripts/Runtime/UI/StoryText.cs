namespace Chameleo
{
    /// <summary>
    /// Texte du livre de conte d'introduction (premier lancement de la campagne). Une histoire commune — la Source des couleurs
    /// s'est éteinte, chacun des quatre caméléons en garde une lueur — qui explique pourquoi ils sont complémentaires : chacun a
    /// ce qui manque aux autres. Chaque page a un identifiant qui nomme aussi le fichier de voix off attendu :
    /// Resources/Chameleo/Histoire/voix_&lt;id&gt; (texte, ton et pauses dans docs/HISTOIRE_LIVRE_DE_CONTE.md). Sans voix,
    /// la page s'écrit d'elle-même, au rythme de lecture.
    /// </summary>
    public static class StoryText
    {
        /// <summary>Illustration de la page de gauche.</summary>
        public enum Art { Cover, World, Night, Team, Hero, Bond, Road }

        public readonly struct Page
        {
            public readonly string id;
            public readonly Art art;
            public readonly string text;
            public readonly string scene;
            public readonly CharacterId hero;

            public Page(string id, Art art, string text, string scene = null, CharacterId hero = CharacterId.Caleo)
            {
                this.id = id;
                this.art = art;
                this.text = text;
                this.scene = scene;
                this.hero = hero;
            }
        }

        public const string Title = "Chaméléo";
        public const string Subtitle = "Le livre des quatre couleurs";
        public const string Next = "Page suivante";
        public const string Skip = "Passer l'histoire";
        public const string SkipConfirm = "Encore une fois : passer";
        public const string Start = "En route !";
        public const string Controls = "Saut ou Espace : page suivante   ·   Pouvoir ou Échap : passer";
        public const string BondCaption = "Le lien grandit quand on s'entraide";

        public static readonly Page[] Pages =
        {
            new Page("01_couverture", Art.Cover, "Chaméléo… Le livre des quatre couleurs."),
            new Page("02_source", Art.World,
                "Il était une fois une forêt où tout brillait : les feuilles, les cascades, les cristaux. Toutes ces couleurs venaient d'une seule lumière : la Source.",
                "Niveau01_GrandeForet"),
            new Page("03_nuit", Art.Night,
                "Une nuit, la Source s'est éteinte. Ses couleurs se sont brisées en éclats et se sont cachées très loin : dans la forêt, les chutes, les grottes et la canopée.",
                "Niveau01_GrandeForet"),
            new Page("04_quatre", Art.Team,
                "Il ne restait que quatre petites lueurs, gardées par quatre jeunes caméléons. Chacun porte une couleur. Aucun ne peut rallumer la Source tout seul."),
            new Page("05_caleo", Art.Hero,
                "Caléo, le Protecteur. Sa Force brise les cristaux et pousse ce qui bloque le chemin. Mais il fonce sans voir les pièges…",
                hero: CharacterId.Caleo),
            new Page("06_calea", Art.Hero,
                "Caléa, la Vigilante. Elle sent les dangers cachés et les montre à toute l'équipe. Mais elle ne peut rien soulever.",
                hero: CharacterId.Calea),
            new Page("07_caleon", Art.Hero,
                "Caléon, le Gardien. Son dôme de lumière protège toute l'équipe… à condition de rester près de lui.",
                hero: CharacterId.Caleon),
            new Page("08_caleane", Art.Hero,
                "Caléane, la Rêveuse. Elle fait briller ce qui est caché : un indice, un passage, la bonne couleur. Mais elle a besoin des autres pour l'atteindre.",
                hero: CharacterId.Caleane),
            new Page("09_ensemble", Art.Bond,
                "Chaque épreuve demande un pouvoir différent. Quand l'un est bloqué, un autre a la solution. Et plus ils s'entraident, plus leur lien grandit."),
            new Page("10_route", Art.Road,
                "Si leur lien devient assez fort, peut-être rallumeront-ils la Source… Mais quelque part, dans l'ombre, quelque chose dort et rêve d'un monde sans couleurs. En route !",
                "Niveau04_Canopee"),
        };

        /// <summary>Ce que fait le pouvoir, en trois mots (légende de l'exemple animé, après le nom du pouvoir).</summary>
        public static string PowerCaption(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Caleo: return "brise et pousse";
                case CharacterId.Calea: return "voit les dangers cachés";
                case CharacterId.Caleon: return "protège l'équipe";
                default: return "révèle ce qui est caché";
            }
        }
    }
}
