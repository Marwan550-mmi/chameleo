using TMPro;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Rôles typographiques : chaque texte de l'interface en utilise un, jamais une taille « à la main ».</summary>
    public enum TextRole { Hero, Display, Title, Heading, Body, Label, Caption, Kicker }

    /// <summary>Effet appliqué au texte : ombre portée douce (sur la 3D) ou contour (logo).</summary>
    public enum TextFx { None, Shadow, Outline }

    /// <summary>
    /// Système de design de Chaméléo — « jungle du soir » : fonds vert profond, surfaces crème, encre sombre,
    /// soleil pour l'action principale et les couleurs des quatre caméléons comme accents.
    /// Couleurs, typographies, tailles, espacements, arrondis, ombres et durées d'animation sont définis ici et nulle part ailleurs.
    /// </summary>
    public static class UITheme
    {
        // ------------------------------------------------------------------ couleurs
        public static readonly Color Jungle = Hex("0C2A29");          // fond principal (menus, voiles)
        public static readonly Color JungleDeep = Hex("061918");
        public static readonly Color JungleSoft = Hex("1B4A44");      // surfaces sombres secondaires
        public static readonly Color Cream = Hex("FFF7E6");           // surfaces claires (cartes, objectif, bulles)
        public static readonly Color CreamShade = Hex("EBDDC2");      // séparateurs, pistes, surfaces crème au repos
        public static readonly Color Ink = Hex("1D2E2B");             // texte sur crème
        public static readonly Color InkSoft = Hex("5E706B");
        public static readonly Color Paper = Hex("FFF7E6");           // texte sur fond sombre ou sur la 3D
        public static readonly Color PaperSoft = Hex("BFD4CB");
        public static readonly Color Sun = Hex("FFC83D");             // action principale, progression
        public static readonly Color SunDeep = Hex("E2950E");
        public static readonly Color Success = Hex("43C977");
        public static readonly Color Alert = Hex("FF9F2E");
        public static readonly Color Danger = Hex("FF6159");
        public static readonly Color Info = Hex("46B8FF");
        public static readonly Color Shadow = new Color(0.01f, 0.07f, 0.06f, 0.42f);
        public static readonly Color Scrim = new Color(0.02f, 0.09f, 0.08f, 0.72f);   // voile derrière un menu

        // anciens noms, conservés pour le code de gameplay
        public static Color Gold => Sun;
        public static Color Text => Paper;
        public static Color TextSoft => PaperSoft;

        // ------------------------------------------------------------------ mesures (référence 1920 × 1080)
        public const float SafeMargin = 64f;                          // marge de sécurité télévision (≈ 3,5 % de la largeur)
        public const float SpaceXS = 8f, SpaceS = 12f, SpaceM = 16f, SpaceL = 24f, SpaceXL = 32f, SpaceXXL = 48f;
        public const float RadiusS = 14f, RadiusM = 22f, RadiusL = 32f;
        public const float ShadowBlur = 18f;
        public static readonly Vector2 ShadowOffset = new Vector2(0f, -7f);

        // ------------------------------------------------------------------ animation
        public const float Fast = 0.14f, Base = 0.24f, Slow = 0.42f;

        // ------------------------------------------------------------------ typographie
        public static float Size(TextRole role)
        {
            switch (role)
            {
                case TextRole.Hero: return 150f;
                case TextRole.Display: return 72f;
                case TextRole.Title: return 48f;
                case TextRole.Heading: return 36f;
                case TextRole.Body: return 28f;
                case TextRole.Label: return 24f;
                case TextRole.Caption: return 20f;
                default: return 18f;
            }
        }

        public static bool IsDisplay(TextRole role) => role <= TextRole.Heading;

        static TMP_FontAsset display, body, icons;
        static Material displayShadow, displayOutline, bodyShadow;

        /// <summary>Fredoka SemiBold : titres, noms, boutons. Arrondie et chaleureuse, lisible de loin.</summary>
        public static TMP_FontAsset DisplayFont => display ? display : display = Resources.Load<TMP_FontAsset>("Chameleo/Polices/Fredoka SDF");
        /// <summary>Nunito Bold : textes courants, consignes, étiquettes.</summary>
        public static TMP_FontAsset BodyFont => body ? body : body = Resources.Load<TMP_FontAsset>("Chameleo/Polices/Nunito SDF");
        /// <summary>Icônes vectorielles Phosphor (voir <see cref="UIIcon"/>).</summary>
        public static TMP_FontAsset IconFont => icons ? icons : icons = Resources.Load<TMP_FontAsset>("Chameleo/Polices/Icones SDF");

        public static Material Material(TextRole role, TextFx fx)
        {
            bool d = IsDisplay(role);
            switch (fx)
            {
                case TextFx.Shadow:
                    if (d) return displayShadow ? displayShadow : displayShadow = Resources.Load<Material>("Chameleo/Polices/Fredoka SDF Ombre");
                    return bodyShadow ? bodyShadow : bodyShadow = Resources.Load<Material>("Chameleo/Polices/Nunito SDF Ombre");
                case TextFx.Outline:
                    return displayOutline ? displayOutline : displayOutline = Resources.Load<Material>("Chameleo/Polices/Fredoka SDF Contour");
            }
            return null;
        }

        // ------------------------------------------------------------------ outils
        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;
        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
        /// <summary>Teinte claire d'une couleur de personnage (fonds de cartes, halos).</summary>
        public static Color Tint(Color c, float k) => Color.Lerp(Cream, c, k);
        /// <summary>Teinte sombre (fonds des portraits, textes colorés sur crème).</summary>
        public static Color Deep(Color c, float k = 0.35f) => Color.Lerp(c, Ink, k);
    }
}
