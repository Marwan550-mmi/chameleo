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

        /// <summary>Map 2, palier 3 : là où l'équipe attend de traverser à la langue (à l'entrée, il sortait de l'image dès qu'on avançait).</summary>
        static readonly Vector3 AtTheCrossing = new Vector3(11.7f, 0f, 1.2f);
        /// <summary>Map 1 : la langue devant le ravin (à l'entrée, on le lisait derrière la porte de ronces du palier d'avant), le camouflage au milieu des buissons, là où il reste à l'image, et replié quand quelqu'un passe derrière.</summary>
        static readonly Vector3 AtTheGap = new Vector3(6.4f, 0f, 0.2f), AmongTheBushes = new Vector3(7.7f, 0f, 2.1f);

        /// <summary>Taille des panneaux des maps 1 à 3, réglée sur captures en 1920×1080 (texte de 30 px au moins) ; la map 4 garde la taille d'origine.</summary>
        static float SizeFor(PuzzleZone z, bool readable) => !readable ? 1f : z is Level02.Palier4Serpents ? 2.6f : z is Level02.Palier3Langues ? 1.7f : z is ShelterCrossing ? 1.9f : z is Level02.Palier6NenupharCirculaire ? 1.6f : 1.7f;

        internal static int Place(PuzzleZone[] zones, bool readable = false)
        {
            int count = 0;
            foreach (var z in zones)
            {
                if (!z) continue;
                switch (z)
                {
                    case ShelterCrossing _:
                        TrailSign.Add(z, UIIcon.EyeSlash, "Camoufle-toi", Camouflage, readable ? AmongTheBushes : Beside, SizeFor(z, readable)).stepsAside = readable; count++; break;
                    case Level02.Palier4Serpents _:
                        TrailSign.Add(z, UIIcon.EyeSlash, "Camoufle-toi", Camouflage, Beside, SizeFor(z, readable)); count++; break;
                    case Level02.Palier3Langues _:
                        TrailSign.Add(z, UIIcon.HandGrabbing, "Utilise ta langue", Tongue, readable ? AtTheCrossing : Beside, SizeFor(z, readable)); count++; break;
                    case Level01.Palier2Branche _:                         // la branche : c'est la langue (audit UX du 18/12/2026)
                        TrailSign.Add(z, UIIcon.HandGrabbing, "Utilise ta langue", Tongue, readable ? AtTheGap : Beside, SizeFor(z, readable)); count++; break;
                    case Level02.Palier6NenupharCirculaire _:
                        TrailSign.Add(z, UIIcon.UsersThree, "Rejoins tes amis", Together, Beside, SizeFor(z, readable)); count++; break;
                    case Level04.Palier2Cimes _:
                        TrailSign.Add(z, UIIcon.GearSix, "Active le mécanisme", Mechanism, Beside, SizeFor(z, readable)); count++; break;
                    case Level03.CrossingCourse c when c.name.Contains("Stalactite"):
                        TrailSign.Add(z, UIIcon.HandGrabbing, "Utilise ta langue", Tongue, Beside, SizeFor(z, readable)); count++; break;
                }
            }
            Debug.Log($"PANNEAUX {count} panneaux de sentier posés");
            return count;
        }
    }
}
