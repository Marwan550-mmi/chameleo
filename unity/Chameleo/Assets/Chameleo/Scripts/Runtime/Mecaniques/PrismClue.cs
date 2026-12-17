using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Indice de couleur caché, que seul le prisme de Caléane fait apparaître sur la télévision : une bague et une gemme de couleur
    /// autour d'un levier, ou un symbole de couleur sur un mécanisme. Il ne dit pas quoi faire : il donne la couleur, l'équipe fait
    /// le lien (« le symbole du pont est orange, Caléo, tire le levier orange ! »). Visible quelques secondes, puis s'efface.
    /// </summary>
    public class PrismClue : MonoBehaviour, IRevealable
    {
        public enum Shape { Bague, Symbole }

        const float AppearTime = 0.6f, FadeTime = 1.5f, RingRadius = 0.55f, GemSize = 0.22f, SignRadius = 0.5f;
        static readonly List<PrismClue> all = new List<PrismClue>();

        public Shape shape = Shape.Bague;
        public Color color = Color.white;
        [Tooltip("Pictogramme révélé (UIIcon) : la clé se lit à la forme, sans avoir à distinguer les couleurs. Vide : gemme ou soleil")]
        public string symbol = "";
        [Tooltip("Objets qui s'illuminent de la couleur révélée (le levier lui-même)")] public Renderer[] glowRenderers = new Renderer[0];
        [Tooltip("Hauteur de la gemme (bague) ou du symbole au-dessus du pied de l'indice")] public float height = 1.6f;
        /// <summary>L'énigme est résolue : l'indice n'est plus proposé au prisme.</summary>
        public bool solved;

        readonly List<Renderer> parts = new List<Renderer>();
        readonly List<Material> materials = new List<Material>();
        Transform gem;
        TextMeshPro glyph;
        readonly List<Color> tints = new List<Color>();
        const float GlyphSign = 7.5f, GlyphRing = 4.6f;
        static readonly Color Backing = new Color(1f, 0.98f, 0.94f);

        /// <summary>Change le pictogramme (le bon levier tiré au sort de nouveau).</summary>
        public void SetSymbol(string value)
        {
            symbol = value;
            if (glyph) glyph.text = value;
        }
        float shownAt = -1f, until = -1f;
        bool built;

        public static IReadOnlyList<PrismClue> All => all;
        public int RevealCount { get; private set; }
        public bool IsRevealed => Time.time < until;
        public Vector3 RevealPosition => transform.position + Vector3.up * height * 0.6f;
        public bool IsRevealRelevant => isActiveAndEnabled && !solved;
        public int RevealPriority => 2;

        void OnEnable() { all.Add(this); Registry<IRevealable>.Add(this); }
        void OnDisable() { all.Remove(this); Registry<IRevealable>.Remove(this); }

        void Start() => EnsureBuilt();

        void EnsureBuilt()
        {
            if (built) return;
            built = true;
            Build();
            Apply(0f);
        }

        public void Reveal(float duration, ChameleonCharacter by)
        {
            EnsureBuilt();
            if (!IsRevealed) shownAt = Time.time;                        // déjà visible : on prolonge sans rejouer l'apparition
            until = Time.time + Mathf.Max(1f, duration) + FadeTime;
            RevealCount++;
            FxFactory.Burst(FxKind.Sparkle, RevealPosition, color, 1.1f);
        }

        void Update()
        {
            if (shownAt < 0f) return;
            float appear = Mathf.Clamp01((Time.time - shownAt) / AppearTime);
            float fade = Mathf.Clamp01((until - Time.time) / FadeTime);
            Apply(Mathf.SmoothStep(0f, 1f, appear) * fade);
            if (gem) gem.localRotation = Quaternion.Euler(45f, Time.time * 70f, 45f);
            var view = Camera.main;
            if (shape == Shape.Symbole && view) transform.rotation = Quaternion.LookRotation(view.transform.forward);   // le symbole fait face à la télé
            else if (glyph && view) glyph.transform.rotation = Quaternion.LookRotation(view.transform.forward);
            if (fade <= 0f) shownAt = -1f;
        }

        /// <summary>Visibilité de 0 (caché) à 1 : transparence des formes et lueur du levier dans la couleur révélée.</summary>
        void Apply(float k)
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < materials.Count; i++)
            {
                Color tint = tints[i];
                materials[i].color = new Color(tint.r, tint.g, tint.b, k * pulse);
            }
            foreach (var r in parts) r.enabled = k > 0.01f;
            if (glyph)
            {
                glyph.color = new Color(color.r, color.g, color.b, k);
                glyph.enabled = k > 0.01f;
            }
            foreach (var r in glowRenderers) if (r) MaterialLibrary.SetEmission(r, color * (k * 1.6f * pulse));
        }

        /// <summary>Formes créées au lancement (matériaux d'exécution, sans ombre ni collision).</summary>
        void Build()
        {
            bool symbolic = !string.IsNullOrEmpty(symbol);
            if (shape == Shape.Bague)
            {
                var ring = Part("Bague", new Vector3(0f, 0.06f, 0f), Quaternion.identity, Vector3.one * RingRadius, null);
                ring.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.78f, 1f, 48);
                if (symbolic) glyph = Glyph(Vector3.up * height, GlyphRing);
                else gem = Part("Gemme", Vector3.up * height, Quaternion.Euler(45f, 0f, 45f), Vector3.one * GemSize, PrimitiveType.Cube).transform;
                return;
            }
            if (symbolic)                                                   // pastille claire, pictogramme coloré par-dessus
            {
                Part("Disque", Vector3.up * height, Quaternion.Euler(90f, 0f, 0f), new Vector3(SignRadius * 2.2f, 0.01f, SignRadius * 2.2f), PrimitiveType.Cylinder, Backing);
                glyph = Glyph(Vector3.up * height + Vector3.back * 0.03f, GlyphSign);
                return;
            }
            Part("Disque", Vector3.up * height, Quaternion.Euler(90f, 0f, 0f), new Vector3(SignRadius * 2f, 0.01f, SignRadius * 2f), PrimitiveType.Cylinder);
            gem = Part("Coeur", Vector3.up * height, Quaternion.Euler(45f, 0f, 45f), Vector3.one * GemSize * 1.3f, PrimitiveType.Cube).transform;
            for (int i = 0; i < 8; i++)                                     // rayons de soleil : un symbole lisible de loin
            {
                var q = Quaternion.Euler(0f, 0f, i * 45f);
                Part("Rayon_" + i, Vector3.up * height + q * Vector3.up * SignRadius * 1.35f, q, new Vector3(0.07f, 0.24f, 0.02f), PrimitiveType.Cube);
            }
        }

        TextMeshPro Glyph(Vector3 local, float size)
        {
            var go = new GameObject("Pictogramme", typeof(TextMeshPro));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            var t = go.GetComponent<TextMeshPro>();
            t.font = UITheme.IconFont;
            t.text = symbol;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(2f, 2f);
            t.outlineWidth = 0.18f;                                        // liseré clair : le pictogramme se détache du décor
            t.outlineColor = new Color32(255, 250, 240, 255);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        Renderer Part(string name, Vector3 local, Quaternion rotation, Vector3 scale, PrimitiveType? primitive, Color? tint = null)
        {
            GameObject go;
            if (primitive.HasValue)
            {
                go = GameObject.CreatePrimitive(primitive.Value);
                Destroy(go.GetComponent<Collider>());
            }
            else go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            Color c = tint ?? color;
            var m = new Material(MaterialLibrary.Unlit(c));
            MaterialLibrary.MakeTransparent(m, true);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            parts.Add(r);
            materials.Add(m);
            tints.Add(c);
            return r;
        }

        void OnDestroy()
        {
            foreach (var m in materials) if (m) Destroy(m);
        }
    }
}
