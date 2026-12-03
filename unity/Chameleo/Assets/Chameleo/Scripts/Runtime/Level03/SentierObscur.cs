using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier « Le sentier obscur » (grottes de cristal, reprise Blender) : un sentier de 2,6 m de large, dans le noir, au-dessus du
    /// vide ; seuls les cristaux-guides éclairent le bon chemin. Pas d'énigme : de la prudence. Les bots avancent en file, au centre
    /// du sentier (pas de formation en largeur qui les ferait tomber).
    /// </summary>
    public class SentierObscur : PuzzleZone
    {
        const float Reached = 1.3f;
        public Transform[] route = new Transform[0];
        readonly Dictionary<ChameleonCharacter, int> progress = new Dictionary<ChameleonCharacter, int>();

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || route.Length == 0) return DefaultOrder(bot);
            progress.TryGetValue(bot, out int i);
            // reprise après une chute : on repart du point du sentier le plus proche derrière soi
            if (i > 0 && bot.Feet.z < route[i - 1].position.z - 3f) i = 0;
            Vector3 d = route[i].position - bot.Feet;
            d.y = 0f;
            if (i < route.Length - 1 && d.magnitude < Reached) i++;
            progress[bot] = i;
            return BotOrder.MoveTo(route[i].position, 0.5f, direct: i > 0, note: "suit les cristaux-guides");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            return "Suivez les cristaux-guides : le sentier est étroit, avancez doucement.";
        }
    }
}
