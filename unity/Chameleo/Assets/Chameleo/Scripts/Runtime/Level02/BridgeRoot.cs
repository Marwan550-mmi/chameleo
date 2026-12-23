using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>
    /// Racine posée au sol entre une fleur et le pont englouti (map 2, palier 1). Éteinte, c'est une racine du décor ; quand la fleur est
    /// tenue, une lumière dorée la parcourt jusqu'au pont. Aucun texte : le lien se voit.
    /// </summary>
    public class BridgeRoot : MonoBehaviour
    {
        const int Points = 28;
        const float Width = 0.2f, GlowWidth = 0.11f, Lift = 0.05f, Sway = 0.35f, Probe = 3f;
        static readonly Color Bark = new Color(0.36f, 0.24f, 0.14f), Gold = new Color(1f, 0.8f, 0.35f);

        readonly Vector3[] path = new Vector3[Points];
        LineRenderer glow;
        Material barkMaterial, glowMaterial;

        /// <summary>0 : éteinte ; 1 : la lumière a atteint le pont.</summary>
        public float Lit { get; set; }

        public static BridgeRoot Create(Transform parent, Vector3 from, Vector3 to)
        {
            var go = new GameObject("Racine_Du_Pont");
            go.transform.SetParent(parent, false);
            var root = go.AddComponent<BridgeRoot>();
            root.Build(from, to);
            return root;
        }

        void Build(Vector3 from, Vector3 to)
        {
            Vector3 side = Vector3.Cross(Vector3.up, to - from).normalized;
            for (int i = 0; i < Points; i++)
            {
                float k = i / (Points - 1f);
                Vector3 p = Vector3.Lerp(from, to, k) + side * (Mathf.Sin(k * Mathf.PI * 2f) * Sway);
                if (Physics.Raycast(p + Vector3.up * Probe, Vector3.down, out var hit, Probe * 2f, 1 << Layers.Ground, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
                path[i] = p + Vector3.up * Lift;
            }
            barkMaterial = new Material(MaterialLibrary.Lit(Bark, 0.1f)) { name = "M_Racine_Pont" };
            Line("Ecorce", Width, barkMaterial).SetPositions(path);
            glowMaterial = new Material(MaterialLibrary.Unlit(Gold)) { name = "M_Racine_Lumiere" };
            glow = Line("Lumiere", GlowWidth, glowMaterial);
            glow.enabled = false;
        }

        LineRenderer Line(string label, float width, Material material)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);                 // ruban à plat sur le sol
            var line = go.AddComponent<LineRenderer>();
            line.alignment = LineAlignment.TransformZ;
            line.useWorldSpace = true;
            line.positionCount = Points;
            line.widthMultiplier = width;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.sharedMaterial = material;
            return line;
        }

        void Update()
        {
            int shown = Mathf.RoundToInt(Mathf.Clamp01(Lit) * Points);
            glow.enabled = shown > 1;
            if (shown < 2) return;
            glow.positionCount = shown;
            for (int i = 0; i < shown; i++) glow.SetPosition(i, path[i] + Vector3.up * 0.015f);
        }

        void OnDestroy()
        {
            if (barkMaterial) Destroy(barkMaterial);
            if (glowMaterial) Destroy(glowMaterial);
        }
    }
}
