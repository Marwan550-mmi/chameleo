using System;
using UnityEngine;

namespace Chameleo
{
    public enum CharacterId { Caleo = 0, Calea = 1, Caleon = 2, Caleane = 3 }

    public enum PowerType { Force, Anticipation, Bouclier, Revelation }

    [Serializable]
    public struct CharacterProfile
    {
        [Range(1, 5)] public int puissance;
        [Range(1, 5)] public int protection;
        [Range(1, 5)] public int vigilance;
        [Range(1, 5)] public int intuition;
        [Range(1, 5)] public int entraide;
    }

    [Serializable]
    public class PowerSettings
    {
        public PowerType type;
        public string name;
        [TextArea] public string description;
        [Tooltip("Portée ou rayon (m)")] public float range;
        [Tooltip("Durée d'effet (s), 0 = instantané")] public float duration;
        [Tooltip("Recharge (s), comptée depuis l'activation")] public float cooldown;
        [Tooltip("Coups absorbés (bouclier)")] public int hits;
    }

    /// <summary>Valeurs officielles du Game Design (section 2 de la mission Unity).</summary>
    public static class OfficialValues
    {
        public static void Apply(CharacterDefinition d)
        {
            switch (d.id)
            {
                case CharacterId.Caleo:
                    Set(d, "Caléo", "Le Protecteur", new Color(1f, 0.52f, 0.12f),
                        "Courageux, toujours devant pour ouvrir la voie.",
                        "Ouvre des raccourcis et fait gagner du temps au groupe.",
                        PowerType.Force, "Force",
                        "Brise les cristaux fragiles, pousse les blocs lourds et les rondins, tire seul certains leviers.",
                        1f, 0f, 3f, 0, new[] { 5, 2, 1, 2, 3 });
                    d.powerClip = "Lift";
                    break;
                case CharacterId.Calea:
                    Set(d, "Caléa", "La Vigilante", new Color(0.22f, 0.55f, 1f),
                        "Intelligente et réfléchie, elle voit le danger avant tout le monde.",
                        "Guide le groupe et lui évite des chutes et des coups.",
                        PowerType.Anticipation, "Anticiper le danger",
                        "Révèle à toute l'équipe les dangers proches, même cachés derrière un obstacle : ennemis invisibles, cônes de vision, pièges, plateformes fragiles. Les ennemis repérés remarquent moins vite l'équipe.",
                        10f, 7f, 10f, 0, new[] { 1, 2, 5, 3, 3 });
                    d.powerClip = "Magic";
                    break;
                case CharacterId.Caleon:
                    Set(d, "Caléon", "Le Gardien", new Color(0.3f, 0.85f, 0.35f),
                        "Gentil et affectueux, il veille sur ses frères et sœurs.",
                        "Rattrape les erreurs du groupe. C'est lui qui remplit le plus la jauge d'affection.",
                        PowerType.Bouclier, "Bouclier",
                        "Un dôme de lumière qui protège toute l'équipe proche : il bloque projectiles et rafales (4 coups, 6 s).",
                        3.2f, 6f, 14f, 4, new[] { 2, 5, 2, 1, 5 });
                    d.powerClip = "LeafShield";
                    break;
                default:
                    Set(d, "Caléane", "La Rêveuse", new Color(0.66f, 0.38f, 0.98f),
                        "Sensible et rêveuse, elle sent ce que les autres ne voient pas.",
                        "Débloque les énigmes quand le groupe tourne en rond.",
                        PowerType.Revelation, "Révéler",
                        "Fait briller l'indice le plus proche, sans jamais donner la réponse complète.",
                        10f, 3f, 12f, 0, new[] { 1, 1, 3, 5, 3 });
                    d.powerClip = "Magic";
                    break;
            }
        }

        static void Set(CharacterDefinition d, string name, string title, Color color, string personality, string role,
            PowerType type, string powerName, string powerDescription, float range, float duration, float cooldown, int hits,
            int[] profile)
        {
            d.displayName = name;
            d.title = title;
            d.color = color;
            d.personality = personality;
            d.role = role;
            d.power = new PowerSettings
            {
                type = type, name = powerName, description = powerDescription,
                range = range, duration = duration, cooldown = cooldown, hits = hits
            };
            d.profile = new CharacterProfile
            {
                puissance = profile[0], protection = profile[1], vigilance = profile[2], intuition = profile[3], entraide = profile[4]
            };
        }
    }
}
