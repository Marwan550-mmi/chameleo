using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Kit HUD « Forêt » de la map 1 (décembre 2026) : les pièces sont découpées telles quelles dans les maquettes fournies
    /// (docs/hud/kit_foret/hud-foret.svg et jauge-attachement.svg) par docs/hud/kit_foret/decoupe.mjs, rendues par Chrome à deux
    /// fois leur taille (nettes jusqu'en 4K). Chaque pièce garde la place exacte qu'elle a dans la maquette : on la pose par
    /// rapport à un point d'origine de la maquette, en unités de la maquette (1 unité = 1 point du canevas 1920 × 1080).
    /// La map 2 le porte aussi depuis sa refonte coopérative. Les autres maps gardent le HUD d'origine ; le kit Cristal (map 3) n'est pas encore branché.
    /// </summary>
    public static class HudKit
    {
        public const string ForestScene = "Niveau01_GrandeForet", FallsScene = "Niveau02_ChutesEmeraude";
        const string Folder = "Chameleo/HUD/Foret/";
        const float Density = 2f;                                         // pixels de l'image par unité de la maquette

        // palette de la maquette (classes CSS du SVG)
        public static readonly Color Ink = UITheme.Hex("2F5233");          // contours, texte
        public static readonly Color Cream = UITheme.Hex("FBF6EA");        // surfaces
        public static readonly Color Line = UITheme.Hex("DDCDB0");         // filet intérieur, fond des portraits
        public static readonly Color Trough = UITheme.Hex("EADFC7");       // gorge de la jauge
        public static readonly Color Upcoming = UITheme.Hex("C9B793");     // paliers à venir, étoile vide
        public static readonly Color Wood = UITheme.Hex("8A6A4E");

        struct Piece { public Rect box; public Vector4 border; }

        static Dictionary<string, Piece> pieces;
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        /// <summary>La map en cours porte-t-elle le kit Forêt (maps 1 et 2, pièces présentes dans le jeu) ?</summary>
        public static bool Forest
        {
            get
            {
                var dir = LevelDirector.Current;
                string scene = dir ? dir.gameObject.scene.name : SceneManager.GetActiveScene().name;
                return (scene == ForestScene || scene == FallsScene) && Sprite("pilule");
            }
        }

        /// <summary>Couleur d'un caméléon dans la maquette (anneaux des badges, pastilles).</summary>
        public static Color Of(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Caleo: return UITheme.Hex("E8832A");
                case CharacterId.Calea: return UITheme.Hex("4F82B8");
                case CharacterId.Caleon: return UITheme.Hex("88B63C");
                default: return UITheme.Hex("9648A8");
            }
        }

        public static Sprite Sprite(string name)
        {
            if (sprites.TryGetValue(name, out var s)) return s;
            s = Resources.Load<Sprite>(Folder + name);
            sprites[name] = s;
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
            if (pieces != null) return pieces;
            pieces = new Dictionary<string, Piece>();
            var manifest = Resources.Load<TextAsset>(Folder + "kit_manifeste");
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
