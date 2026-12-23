using UnityEngine;

namespace Chameleo
{
    /// <summary>Traversée sous la menace d'un prédateur plongeant : on court d'abri en abri pendant les accalmies et on se camoufle
    /// sous un abri quand l'ombre apparaît (map 3 : niches de cristal ; map 4 : abris du rôdeur des nuages).</summary>
    public class ShelterCrossing : PuzzleZone
    {
        const float Reached = 1.4f, Margin = 0.8f, HideReach = 6f, CamouflageLead = 0.6f;
        public DivingPredator predator;
        [Tooltip("Abris dans l'ordre de la progression ; le dernier point est au-delà de la sortie")] public Transform[] route = new Transform[0];

        /// <summary>Indice du dernier abri atteint (selon l'axe de progression), -1 avant le premier.</summary>
        int Progress(ChameleonCharacter c)
        {
            Vector3 axis = exitLine ? exitLine.forward : Vector3.forward;
            int at = -1;
            for (int i = 0; i < route.Length; i++)
                if (Vector3.Dot(c.Feet - route[i].position, axis) > -Reached) at = i;
            return at;
        }

        public bool SafeToRun(ChameleonCharacter c, Vector3 to)
        {
            float travel = Flat(to - c.Feet) / Mathf.Max(1f, c.Stats.walkSpeed) + 0.5f;
            return !predator.IsWarning && !predator.IsDiving && predator.TimeToDive > travel + Margin;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || route.Length == 0) return DefaultOrder(bot);
            int next = Mathf.Min(Progress(bot) + 1, route.Length - 1);
            Vector3 target = route[next].position;
            if (SafeToRun(bot, target)) return BotOrder.MoveTo(target, 0.6f, note: "court jusqu'à l'abri suivant");
            Transform best = null;
            float bestD = float.MaxValue;
            foreach (var s in predator.shelters)
            {
                if (!s || !predator.CanShelter(bot, s)) continue;               // buisson d'une autre couleur : il ne le cacherait pas
                float d = Flat(s.position - bot.Feet);
                if (d < bestD) { bestD = d; best = s; }
            }
            // abri trop loin (déjà engagé vers la suite) : on continue de courir — le plongeon vise l'endroit où l'on était au début de l'alerte
            if (best == null || bestD > HideReach) return BotOrder.MoveTo(target, 0.6f, note: "esquive en courant");
            // jauge de camouflage limitée : on se fond dans la niche juste avant l'alerte et pendant le plongeon, pas pendant l'accalmie
            // (inutile dans le buisson de sa couleur : il cache à lui seul)
            bool threat = predator.IsWarning || predator.IsDiving || predator.TimeToDive < predator.warning + CamouflageLead;
            bool camouflage = predator.NeedsCamouflage(best) && bestD < 2.5f && threat;
            return BotOrder.MoveTo(best.position, 0.5f, camouflage: camouflage, note: threat ? "se fond dans la niche" : "attend dans la niche");
        }

        /// <summary>Les abris sont des buissons de camouflage (map 1).</summary>
        bool Bushes
        {
            get
            {
                foreach (var s in predator.shelters) if (s && s.GetComponent<Level01.CamouflageBush>()) return true;
                return false;
            }
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (Bushes)
            {
                if (predator.IsHidden(c)) return "Caché ! Reste dans le buisson jusqu'à ce que l'ombre disparaisse.";
                return predator.IsWarning || predator.IsDiving ? "Une ombre au sol ! Entre dans le buisson de ta couleur, ou camoufle-toi dans un buisson vert."
                                                               : "Avancez de buisson en buisson : celui de ta couleur te cache, le vert aussi si tu te camoufles.";
            }
            if (predator.IsHidden(c)) return "Caché ! Reste camouflé jusqu'à ce que l'ombre disparaisse.";
            if (c.Id == CharacterId.Caleon) return "Caléon : ton dôme protège du plongeon ceux qui restent tout près de toi.";
            return predator.IsWarning || predator.IsDiving ? "Une ombre au sol ! Cours vers une niche et camoufle-toi."
                                                           : "Avancez d'abri en abri ; camouflé dans une niche, rien ne vous voit.";
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
