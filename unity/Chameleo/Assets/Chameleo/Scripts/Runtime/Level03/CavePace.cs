namespace Chameleo.Level03
{
    /// <summary>
    /// Patience des bots dans les grottes : voir un danger caché ou un indice, c'est déjà résoudre l'énigme. Tant que l'équipe
    /// découvre l'épreuve, les bots n'utilisent pas ces pouvoirs à la place des joueurs (mêmes délais que <see cref="BotPacing"/>).
    /// </summary>
    public static class CavePace
    {
        /// <summary>Au-delà, une énigme que personne ne résout s'ouvre d'elle-même : jamais de blocage définitif.</summary>
        public const float NeverStuck = 60f;

        public static bool BotsMaySolve
        {
            get
            {
                int humans = BotPacing.Humans;
                return humans == 0 || BotPacing.ZoneTime > (humans >= 2 ? BotPacing.DiscoveryGroup : BotPacing.DiscoverySolo);
            }
        }
    }
}
