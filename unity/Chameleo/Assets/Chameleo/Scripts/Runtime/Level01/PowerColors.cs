using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Code couleur des pouvoirs dans le décor de la map 1 (les mêmes teintes que les pierres, la porte de ronces et le gardien) :
    /// orange Caléo (Force), bleu Caléa (Vigilance), vert Caléon (Protection), violet Caléane (Révélation). Chaque couleur va
    /// avec le pictogramme du pouvoir : on ne dépend jamais de la seule perception des couleurs.
    /// </summary>
    public static class PowerColors
    {
        public static readonly Color Orange = new Color(1f, 0.55f, 0.15f), Bleu = new Color(0.25f, 0.55f, 1f),
                                     Vert = new Color(0.3f, 0.85f, 0.35f), Violet = new Color(0.7f, 0.42f, 1f);
        /// <summary>Doré des accroches de la langue : ce que tout le monde actionne (levier léger).</summary>
        public static readonly Color Tongue = new Color(1f, 0.8f, 0.3f);

        public static Color Of(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Caleo: return Orange;
                case CharacterId.Calea: return Bleu;
                case CharacterId.Caleon: return Vert;
                default: return Violet;
            }
        }

        public static string Icon(CharacterId id) => GameText.PowerIcon(id);
    }
}
