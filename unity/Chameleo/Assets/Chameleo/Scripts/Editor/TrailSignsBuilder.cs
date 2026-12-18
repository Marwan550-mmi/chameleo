using UnityEngine;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Panneaux de sentier des quatre maps (finition de décembre 2026) : un panneau par geste attendu, le même d'une map à l'autre, à
    /// l'entrée du palier, côté gauche de l'écran. Pas de panneau là où le décor et Caléa / Caléane suffisent.
    /// </summary>
    internal static class TrailSignsBuilder
    {
        static readonly Vector3 Beside = new Vector3(-2.6f, 0f, 1.2f);
        static readonly Color Camouflage = new Color(0.27f, 0.7f, 0.42f), Tongue = new Color(0.9f, 0.36f, 0.5f),
                              Together = new Color(0.98f, 0.72f, 0.16f), Mechanism = new Color(0.95f, 0.5f, 0.18f);

        internal static int Place(PuzzleZone[] zones)
        {
            int count = 0;
            foreach (var z in zones)
            {
                if (!z) continue;
                switch (z)
                {
                    case ShelterCrossing _:
                    case Level02.Palier4Serpents _:
                        TrailSign.Add(z, UIIcon.EyeSlash, "Camoufle-toi", Camouflage, Beside); count++; break;
                    case Level02.Palier3Langues _:
                    case Level01.Palier2Branche _:                         // la branche : c'est la langue (audit UX du 18/12/2026)
                        TrailSign.Add(z, UIIcon.HandGrabbing, "Utilise ta langue", Tongue, Beside); count++; break;
                    case Level02.Palier6NenupharCirculaire _:
                        TrailSign.Add(z, UIIcon.UsersThree, "Rejoins tes amis", Together, Beside); count++; break;
                    case Level04.Palier2Cimes _:
                        TrailSign.Add(z, UIIcon.GearSix, "Active le mécanisme", Mechanism, Beside); count++; break;
                    case Level03.CrossingCourse c when c.name.Contains("Stalactite"):
                        TrailSign.Add(z, UIIcon.HandGrabbing, "Utilise ta langue", Tongue, Beside); count++; break;
                }
            }
            Debug.Log($"PANNEAUX {count} panneaux de sentier posés");
            return count;
        }
    }
}
