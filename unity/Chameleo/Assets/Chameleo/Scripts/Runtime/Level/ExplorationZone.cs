using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Zone d'exploration sans énigme : les bots suivent un itinéraire (scènes de tournage des maps 1 et 4, dont le gameplay
    /// n'est pas encore programmé dans Unity).</summary>
    public class ExplorationZone : PuzzleZone
    {
        const float Reached = 1.6f;
        public Transform[] route = new Transform[0];
        readonly Dictionary<ChameleonCharacter, int> progress = new Dictionary<ChameleonCharacter, int>();

        /// <summary>Remplace l'itinéraire (les bots repartent du premier point).</summary>
        public void SetRoute(params Vector3[] points)
        {
            foreach (var t in route) if (t) Destroy(t.gameObject);
            route = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                route[i] = new GameObject("Etape_" + i).transform;
                route[i].SetParent(transform);
                route[i].position = points[i];
            }
            progress.Clear();
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (route.Length == 0) return DefaultOrder(bot);
            progress.TryGetValue(bot, out int i);
            Vector3 d = route[i].position - bot.Feet;
            d.y = 0f;
            if (i < route.Length - 1 && d.magnitude < Reached) i++;
            progress[bot] = i;
            return BotOrder.MoveTo(route[i].position + Formation(bot), 0.8f, note: "explore");
        }
    }
}
