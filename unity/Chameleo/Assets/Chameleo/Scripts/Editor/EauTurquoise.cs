using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Eau turquoise choisie par Radouan sur photos (01/01/2027) : rivière et cascades de la map 1, vallée de la map 2. Le brouillard et le reflet
    /// du ciel s'ajoutaient en entier sur l'eau transparente et la rendaient grise : mélange simple, sans reflet. Appelé par les constructeurs des
    /// deux maps pour qu'une reconstruction garde ces couleurs.
    /// </summary>
    public static class EauTurquoise
    {
        public static void Poser(Dictionary<string, Material> mats, bool valleyOnly)
        {
            Mettre(mats, "M_Brume_Vallee", new Color(0.66f, 0.9f, 0.88f, 0.035f), Color.black, 0f);
            Mettre(mats, valleyOnly ? "M_Eau_Vallee" : "M_Eau_Riviere", new Color(0.02f, 0.45f, 0.52f, 0.92f), new Color(0f, 0.07f, 0.085f), 0.6f);
            if (valleyOnly) return;
            if (mats.TryGetValue("M_Eau_Riviere", out var river) && river)
            {
                river.SetFloat("_QueueOffset", -10f);                         // dessinée d'abord : l'écume et les cascades passent dessus
                river.renderQueue = 2990;
            }
            Mettre(mats, "M_Cascade", new Color(0.62f, 0.95f, 0.97f, 0.94f), new Color(0.13f, 0.34f, 0.36f), 0.3f);
            Mettre(mats, "M_Brume", new Color(0.9f, 1f, 1f, 0.42f), new Color(0.15f, 0.2f, 0.2f), 0f);      // pied des cascades
        }

        static void Mettre(Dictionary<string, Material> mats, string name, Color color, Color glow, float smoothness)
        {
            if (!mats.TryGetValue(name, out var m) || !m) return;
            m.SetColor("_BaseColor", color);
            m.SetColor("_EmissionColor", glow);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(m);
        }
    }
}
