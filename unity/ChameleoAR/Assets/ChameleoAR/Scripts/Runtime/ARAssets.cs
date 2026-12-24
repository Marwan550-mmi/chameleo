using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace Chameleo.AR
{
    /// <summary>Références utilisées par le mode AR (créé par « Chameleo AR > Configurer »). Chargé depuis Resources.</summary>
    public class ARAssets : ScriptableObject
    {
        public GameObject[] models = new GameObject[4];
        public Material[] skins = new Material[4];
        public Material lit, glow, silhouette, occluder, shadow;
        public XRReferenceImageLibrary markers;

        static ARAssets cached;
        public static ARAssets Get => cached ? cached : cached = Resources.Load<ARAssets>("ChameleoAR/ARAssets");
    }

    /// <summary>Les quatre caméléons : noms et couleurs officiels de l'aventure.</summary>
    public static class Cast
    {
        public static readonly string[] Keys = { "caleo", "calea", "caleon", "caleane" };
        public static readonly string[] Names = { "Caléo", "Caléa", "Caléon", "Caléane" };
        public static readonly Color[] Colors = { new Color(1f, 0.52f, 0.12f), new Color(0.22f, 0.55f, 1f), new Color(0.3f, 0.85f, 0.35f), new Color(0.66f, 0.38f, 0.98f) };
        public static readonly string[] PowerIcons = { UIIcon.Shield, UIIcon.Hourglass, UIIcon.Leaf, UIIcon.Sparkle };
        public static readonly string[] PowerTexts =
        {
            "Un dôme protège toute l'équipe proche : 3 coups.", "Une zone au sol freine les langues et les recharges adverses.",
            "Un mur de feuilles arrête les langues adverses, pas celles de l'équipe.", "Montre à l'équipe tous les adversaires, même camouflés, et fragilise ceux qu'elle voit.",
        };
        public static int Index(string key) => Mathf.Max(0, System.Array.IndexOf(Keys, key));
        public static readonly Color TeamA = new Color(1f, 0.78f, 0.24f), TeamB = new Color(0.27f, 0.72f, 1f), Enemy = new Color(1f, 0.38f, 0.35f);
        public static Color Team(int t) => t == 0 ? TeamA : t == 1 ? TeamB : Colors[t % 4];
        public static string TeamName(int t) => t == 0 ? "Soleil" : t == 1 ? "Rivière" : "";
    }
}
