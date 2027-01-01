using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Habillage du HUD, choisi par la map : Forêt (maps 1 et 2), Cristal (map 3), Canopée (map 4). Une seule logique (HUD, HudForet),
    /// trois jeux de pièces qui portent les mêmes noms, découpés tels quels dans les maquettes fournies (docs/hud/kit_foret/*.svg) par
    /// decoupe.mjs et rendus à deux fois leur taille (nets jusqu'en 4K). Chaque pièce garde la place exacte qu'elle a dans la maquette :
    /// on la pose par rapport à un point d'origine, en unités de la maquette (1 unité = 1 point du canevas 1920 × 1080).
    /// </summary>
    public static class HudKit
    {
        const float Density = 2f;                                         // pixels de l'image par unité de la maquette

        /// <summary>Ce qui change d'une map à l'autre : dossier des pièces, palette, forme des badges, segments de la jauge.</summary>
        sealed class Theme
        {
            public string folder;
            public Color ink, shade, cream, line, plateInk;
            public Color[] characters;                                    // Caléo, Caléa, Caléon, Caléane
            public bool lightCards = true, hexagonal, drawnBadges;
            public Rect title = new Rect(86f, 110f, 588f, 62f);           // titre du palier sur la planche
            public int segments;                                          // 0 : jauge continue
            public float segmentStep, segmentSlant;
            public Dictionary<string, Piece> pieces;
        }

        static readonly Color[] Natural = { UITheme.Hex("E8832A"), UITheme.Hex("4F82B8"), UITheme.Hex("88B63C"), UITheme.Hex("9648A8") };

        static readonly Theme Foret = new Theme
        {
            folder = "Chameleo/HUD/Foret/", characters = Natural,
            ink = UITheme.Hex("2F5233"), shade = UITheme.Hex("2F5233"), plateInk = UITheme.Hex("2F5233"),
            cream = UITheme.Hex("FBF6EA"), line = UITheme.Hex("DDCDB0"),
        };

        static readonly Theme Cristal = new Theme
        {
            folder = "Chameleo/HUD/Cristal/", lightCards = false, hexagonal = true, drawnBadges = true,
            characters = new[] { UITheme.Hex("FF9B3F"), UITheme.Hex("6FB1FF"), UITheme.Hex("8BE04F"), UITheme.Hex("B877F0") },
            ink = UITheme.Hex("F0EAFF"), shade = UITheme.Hex("120F47"), plateInk = UITheme.Hex("F0EAFF"),
            cream = UITheme.Hex("F0EAFF"), line = UITheme.Hex("2B2670"),
            title = new Rect(112f, 106f, 536f, 60f), segments = 12, segmentStep = 23.4f, segmentSlant = 7f,
        };

        static readonly Theme Canopee = new Theme
        {
            folder = "Chameleo/HUD/Canopee/", drawnBadges = true, characters = Natural,
            ink = UITheme.Hex("5A2D12"), shade = UITheme.Hex("3B2314"), plateInk = UITheme.Hex("FFF3E0"),
            cream = UITheme.Hex("FFF3E0"), line = UITheme.Hex("F1D9B5"),
            segments = 14, segmentStep = 20f,
        };

        struct Piece { public Rect box; public Vector4 border; }

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static Theme theme;
        static Scene themeScene;

        /// <summary>Thème de la map en cours ; null hors des quatre maps (salle témoin, scènes de test) : HUD d'origine.</summary>
        static Theme Current
        {
            get
            {
                var dir = LevelDirector.Current;
                var scene = dir ? dir.gameObject.scene : SceneManager.GetActiveScene();
                if (scene == themeScene) return theme;
                themeScene = scene;
                theme = ThemeOf(scene.name);
                return theme;
            }
        }

        static Theme ThemeOf(string scene)
        {
            switch (scene)
            {
                case "Niveau01_GrandeForet":
                case "Niveau02_ChutesEmeraude": return Foret;
                case "Niveau03_GrottesLumiere": return Cristal;
                case "Niveau04_Canopee":
                case "Niveau04_Archipel": return Canopee;
                default: return null;
            }
        }

        static Theme Skin => Current ?? Foret;

        /// <summary>La map en cours porte-t-elle un habillage (pièces présentes dans le jeu) ?</summary>
        public static bool Dressed => Current != null && Sprite("pilule");
        /// <summary>Nom de l'habillage porté : Foret, Cristal, Canopee, ou vide (tests).</summary>
        public static string SkinName => Dressed ? Current.folder.TrimEnd('/').Substring("Chameleo/HUD/".Length) : "";

        /// <summary>Texte et pictogrammes posés sur les cartes.</summary>
        public static Color Ink => Skin.ink;
        /// <summary>Teinte la plus sombre du kit : contours, fonds des pastilles.</summary>
        public static Color Shade => Skin.shade;
        /// <summary>Teinte la plus claire : titre du palier, icônes sur une pastille de couleur.</summary>
        public static Color Cream => Skin.cream;
        /// <summary>Fond des portraits.</summary>
        public static Color Line => Skin.line;
        /// <summary>Prénom sur la plaque du badge.</summary>
        public static Color PlateInk => Skin.plateInk;
        /// <summary>Cartes claires (texte foncé) ou sombres (texte clair, cristal) : choisit la teinte des prénoms dans les phrases.</summary>
        public static bool LightCards => !Dressed || Current.lightCards;
        /// <summary>Badges et pastilles à six côtés (cristal).</summary>
        public static bool Hexagonal => Skin.hexagonal;
        /// <summary>L'anneau du badge est une pièce dessinée (cristal, canopée) et non un anneau uni.</summary>
        public static bool DrawnBadges => Skin.drawnBadges;
        public static Rect TitleShape => Skin.title;
        public static int Segments => Skin.segments;
        public static float SegmentStep => Skin.segmentStep;
        public static float SegmentSlant => Skin.segmentSlant;

        /// <summary>Couleur d'un caméléon dans la maquette (anneaux des badges, pastilles).</summary>
        public static Color Of(CharacterId id) => Skin.characters[(int)id];

        public static Sprite Sprite(string name)
        {
            string path = Skin.folder + name;
            if (sprites.TryGetValue(path, out var s) && s) return s;
            s = Resources.Load<Sprite>(path);
            sprites[path] = s;
            return s;
        }

        /// <summary>Boîte de la pièce dans la maquette (x, y depuis le coin haut gauche, largeur, hauteur), marge comprise.</summary>
        public static Rect Box(string name) => Pieces().TryGetValue(name, out var p) ? p.box : new Rect(0f, 0f, 32f, 32f);

        /// <summary>Taille de la pièce dans la maquette.</summary>
        public static Vector2 Size(string name) => Box(name).size;

        /// <summary>
        /// Pièce posée à sa place de la maquette : <paramref name="origin"/> est, en unités de la maquette, le point qui correspond
        /// au coin haut gauche de <paramref name="parent"/>. Ancre et pivot en haut à gauche.
        /// </summary>
        public static Image Place(Transform parent, string name, Vector2 origin, float scale = 1f)
        {
            var box = Box(name);
            var img = Pose(parent, name, new Vector2(0f, 1f), new Vector2(box.x - origin.x, -(box.y - origin.y)) * scale, box.size * scale);
            img.rectTransform.pivot = new Vector2(0f, 1f);
            return img;
        }

        /// <summary>Pièce centrée sur un point (ancre = pivot = <paramref name="anchor"/>), à sa taille de maquette fois <paramref name="scale"/>.</summary>
        public static Image Pose(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2? size = null, float scale = 1f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size ?? Size(name) * scale;
            var img = go.GetComponent<Image>();
            img.sprite = Sprite(name);
            img.raycastTarget = false;
            if (Pieces().TryGetValue(name, out var p) && p.border != Vector4.zero)
            {
                img.type = UnityEngine.UI.Image.Type.Sliced;                   // pilules : les bouts arrondis gardent leur forme
                img.pixelsPerUnitMultiplier = Density / Mathf.Max(0.01f, scale);
            }
            return img;
        }

        /// <summary>Pièce étirable (pilule, carte) remplissant son parent, débordant de <paramref name="outset"/> (ombre et contour).</summary>
        public static Image Fill(Transform parent, string name, Vector4 outset = default, float scale = 1f)
        {
            var img = Pose(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, scale);
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-outset.x, -outset.y);
            rt.offsetMax = new Vector2(outset.z, outset.w);
            return img;
        }

        /// <summary>
        /// Écart entre la boîte de l'image et la forme qu'elle dessine (marge de découpe, ombre décalée vers le bas) : gauche, bas,
        /// droite, haut, en unités de la maquette. <paramref name="shape"/> est le rectangle de la forme dans la maquette.
        /// </summary>
        public static Vector4 Outset(string name, Rect shape)
        {
            var b = Box(name);
            return new Vector4(shape.x - b.x, b.yMax - shape.yMax, b.xMax - shape.xMax, shape.y - b.y);
        }

        static Dictionary<string, Piece> Pieces()
        {
            var skin = Skin;
            if (skin.pieces != null) return skin.pieces;
            var pieces = new Dictionary<string, Piece>();
            skin.pieces = pieces;
            var manifest = Resources.Load<TextAsset>(skin.folder + "kit_manifeste");
            if (!manifest) return pieces;
            // { "nom": { "box": [x, y, l, h], "size": [..], "border": [g, b, d, h] | null, ... }, ... }
            foreach (Match m in Regex.Matches(manifest.text, "\"(\\w+)\"\\s*:\\s*\\{\\s*\"box\"\\s*:\\s*\\[([^\\]]*)\\][^}]*?\"border\"\\s*:\\s*(null|\\[[^\\]]*\\])"))
            {
                var box = Numbers(m.Groups[2].Value);
                if (box.Length < 4) continue;
                var piece = new Piece { box = new Rect(box[0], box[1], box[2], box[3]) };
                if (m.Groups[3].Value != "null")
                {
                    var b = Numbers(m.Groups[3].Value.Trim('[', ']'));
                    if (b.Length == 4) piece.border = new Vector4(b[0], b[1], b[2], b[3]);
                }
                pieces[m.Groups[1].Value] = piece;
            }
            return pieces;
        }

        static float[] Numbers(string csv)
        {
            var parts = csv.Split(',');
            var list = new List<float>(parts.Length);
            foreach (var p in parts)
                if (float.TryParse(p.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) list.Add(v);
            return list.ToArray();
        }
    }
}
