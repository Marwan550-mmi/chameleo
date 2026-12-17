using System.IO;
using UnityEditor;
using UnityEngine;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Import des sprites du kit HUD (Resources/Chameleo/HUD/…), découpés dans les SVG fournis par docs/hud/kit_foret/decoupe.mjs :
    /// sprites nets (sans compression), mipmaps pour les petites résolutions, et bords de découpe en 9 tranches lus dans
    /// kit_manifeste.json (les pilules s'allongent sans déformer leurs bouts arrondis).
    /// </summary>
    public class KitHudImport : AssetPostprocessor
    {
        const string Folder = "Assets/Chameleo/Resources/Chameleo/HUD/";

        [System.Serializable] class Entry { public float[] border; }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder) || !assetPath.EndsWith(".png")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = true;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;                // découpe en 9 : maillage rectangulaire
            settings.spriteBorder = Border(Path.GetDirectoryName(assetPath), Path.GetFileNameWithoutExtension(assetPath));
            importer.SetTextureSettings(settings);
        }

        /// <summary>Bords (gauche, bas, droite, haut, en pixels) du manifeste, ou zéro pour une image simple.</summary>
        static Vector4 Border(string folder, string name)
        {
            string path = Path.Combine(folder, "kit_manifeste.json");
            if (!File.Exists(path)) return Vector4.zero;
            string json = File.ReadAllText(path);
            int at = json.IndexOf("\"" + name + "\"", System.StringComparison.Ordinal);
            if (at < 0) return Vector4.zero;
            int open = json.IndexOf('{', at), close = json.IndexOf('}', open);
            var entry = JsonUtility.FromJson<Entry>(json.Substring(open, close - open + 1));
            if (entry?.border == null || entry.border.Length < 4) return Vector4.zero;
            return new Vector4(entry.border[0], entry.border[1], entry.border[2], entry.border[3]);
        }
    }
}
