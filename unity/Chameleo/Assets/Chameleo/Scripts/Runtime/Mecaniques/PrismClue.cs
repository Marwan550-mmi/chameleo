using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Symbole caché, que seul le prisme de Caléane fait apparaître sur la télévision : un grand médaillon clair posé à plat au sol,
    /// pictogramme violet, le haut vers le fond de l'image. Il ne dit pas quoi faire : il montre un signe, l'équipe fait le lien
    /// (« le pont porte un cœur, Caléo, tire le levier au cœur ! »). Les symboles d'une même énigme (<see cref="together"/>)
    /// apparaissent tous ensemble : un signe montré sans les autres ne permettait pas de choisir. Visible quelques secondes, puis s'efface.
    /// </summary>
    public class PrismClue : MonoBehaviour, IRevealable
    {
        const float AppearTime = 0.6f, FadeTime = 1.5f, Lift = 0.07f, GlyphShare = 14.5f, MaxStep = 0.25f;
        const int FirstLayer = 20;                                           // dessiné après les cercles au sol des leviers
        /// <summary>Rayon du médaillon (m), liseré compris.</summary>
        public const float Radius = 0.85f;
        static readonly List<PrismClue> all = new List<PrismClue>();

        public Color color = Color.white;
        [Tooltip("Pictogramme révélé (UIIcon) : la clé se lit à la forme, sans avoir à distinguer les couleurs")] public string symbol = "";
        [Tooltip("Objets qui s'illuminent de la couleur révélée (le levier lui-même)")] public Renderer[] glowRenderers = new Renderer[0];
        [Tooltip("Décalage au sol vers la caméra (m) : le symbole se pose devant son levier, pas derrière lui")] public float ahead;
        /// <summary>L'énigme est résolue : l'indice n'est plus proposé au prisme.</summary>
        public bool solved;
        /// <summary>Symboles de la même énigme, révélés en même temps que celui-ci, même hors de portée du prisme.</summary>
        public IReadOnlyList<PrismClue> together;

        readonly List<Material> materials = new List<Material>();
        readonly List<Renderer> parts = new List<Renderer>();
        readonly List<Color> tints = new List<Color>();
        static readonly Color Backing = new Color(1f, 0.98f, 0.94f), Shade = new Color(0.1f, 0.05f, 0.16f), Ink = new Color(0.42f, 0.1f, 0.72f);
        Transform root;
        TextMeshPro glyph;
        float shownAt = -1f, until = -1f;
        int revealedFrame = -1;
        bool built;

        public static IReadOnlyList<PrismClue> All => all;
        public int RevealCount { get; private set; }
        public bool IsRevealed => Time.time < until;
        /// <summary>0 : caché ; 1 : bien visible (tests).</summary>
        public float Visibility { get; private set; }
        /// <summary>Vient d'apparaître pendant cette image, avec les autres symboles de son énigme.</summary>
        public bool JustRevealed => revealedFrame == Time.frameCount;
        public Vector3 RevealPosition => transform.position + Vector3.up * 0.3f;
        public bool IsRevealRelevant => isActiveAndEnabled && !solved;
        public int RevealPriority => 2;

        /// <summary>Change le pictogramme (le bon levier tiré au sort de nouveau).</summary>
        public void SetSymbol(string value)
        {
            symbol = value;
            if (glyph) glyph.text = value;
        }

        void OnEnable() { all.Add(this); Registry<IRevealable>.Add(this); }
        void OnDisable() { all.Remove(this); Registry<IRevealable>.Remove(this); }

        void Start() => EnsureBuilt();

        void EnsureBuilt()
        {
            if (built) return;
            built = true;
            transform.position -= Level01.PowerFloorSign.ViewAway() * ahead;   // au premier usage : au chargement, la caméra n'est pas encore réglée
            Build();
            Apply(0f);
        }

        public void Reveal(float duration, ChameleonCharacter by)
        {
            if (JustRevealed) return;                                        // déjà montré par un symbole de la même énigme
            EnsureBuilt();
            revealedFrame = Time.frameCount;
            if (!IsRevealed) shownAt = Time.time;                            // déjà visible : on prolonge sans rejouer l'apparition
            until = Time.time + Mathf.Max(1f, duration) + FadeTime;
            RevealCount++;
            FxFactory.Burst(FxKind.Sparkle, RevealPosition, color, 1.1f);
            if (together == null) return;
            foreach (var other in together) if (other && other != this && other.IsRevealRelevant) other.Reveal(duration, by);
        }

        void Update()
        {
            if (shownAt < 0f) return;
            float appear = Mathf.Clamp01((Time.time - shownAt) / AppearTime);
            float fade = Mathf.Clamp01((until - Time.time) / FadeTime);
            Apply(Mathf.SmoothStep(0f, 1f, appear) * fade);
            if (fade <= 0f) shownAt = -1f;
        }

        /// <summary>Visibilité de 0 (caché) à 1 : transparence du médaillon et lueur du levier dans la couleur révélée.</summary>
        void Apply(float k)
        {
            Visibility = k;
            for (int i = 0; i < materials.Count; i++) materials[i].color = new Color(tints[i].r, tints[i].g, tints[i].b, tints[i].a * k);
            foreach (var r in parts) r.enabled = k > 0.01f;
            root.localScale = Vector3.one * (Mathf.Lerp(0.7f, 1f, k) * (1f + 0.025f * Mathf.Sin(Time.time * 4f)));
            glyph.alpha = k;
            glyph.enabled = k > 0.01f;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
            foreach (var r in glowRenderers) if (r) MaterialLibrary.SetEmission(r, color * (k * 0.45f * pulse));   // teinté, pas blanc
        }

        /// <summary>Formes créées au lancement (matériaux d'exécution, sans ombre ni collision), couchées sur le point le plus haut du sol qu'elles couvrent.</summary>
        void Build()
        {
            root = new GameObject("Medaillon").transform;
            root.SetParent(transform, false);
            root.position = new Vector3(transform.position.x, GroundUnder(transform.position), transform.position.z);
            root.rotation = Quaternion.identity;
            ClearPlants();
            Flat("Ombre", ProceduralMeshes.Disc(1f, 48), Radius * 1.1f, 0f, new Color(Shade.r, Shade.g, Shade.b, 0.55f));
            Flat("Liseré", ProceduralMeshes.Disc(1f, 48), Radius, 0.006f, color);
            Flat("Fond", ProceduralMeshes.Disc(1f, 48), Radius * 0.86f, 0.012f, Backing);
            Vector3 away = Level01.PowerFloorSign.ViewAway();
            var go = new GameObject("Pictogramme", typeof(TextMeshPro));
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.up * (Lift + 0.02f);
            go.transform.rotation = Quaternion.LookRotation(Vector3.down, away);   // couché au sol, le haut vers le fond de l'image
            glyph = go.GetComponent<TextMeshPro>();
            glyph.font = UITheme.IconFont;
            glyph.text = symbol;
            glyph.fontSize = GlyphShare * Radius;
            glyph.color = Ink;
            glyph.alignment = TextAlignmentOptions.Center;
            glyph.textWrappingMode = TextWrappingModes.NoWrap;
            glyph.rectTransform.sizeDelta = new Vector2(2f, 2f);
            var r = glyph.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.sortingOrder = FirstLayer + parts.Count;
        }

        /// <summary>Touffes d'herbe et fleurs plantées sur le médaillon : retirées, elles couvraient le signe. Rien de solide, rien de grand.</summary>
        void ClearPlants()
        {
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var b = r.bounds;
                if (Mathf.Max(b.size.x, b.size.z) > PlantMax || b.size.y > PlantMax || b.size.y < 0.08f || b.min.y > root.position.y + 0.5f || b.max.y < root.position.y) continue;
                Vector3 near = b.ClosestPoint(root.position);
                near.y = root.position.y;
                if (Vector3.Distance(near, root.position) > Radius || !PlantNames.Any(n => r.name.IndexOf(n, System.StringComparison.OrdinalIgnoreCase) >= 0) || r.GetComponent<Collider>()) continue;
                r.enabled = false;
            }
        }

        const float PlantMax = 3f;
        static readonly string[] PlantNames = { "Fleur", "Herbe", "Fougere", "Touffe", "Champignon", "Plante", "Feuille" };

        static float GroundUnder(Vector3 at)
        {
            bool Under(Vector3 p, out float y)
            {
                bool any = Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
                y = any ? hit.point.y : at.y;
                return any;
            }
            if (!Under(at, out float top)) return at.y;
            float center = top;
            for (int i = 0; i < 8; i++)
                if (Under(at + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * Radius, out float y) && y - center < MaxStep) top = Mathf.Max(top, y);
            return top;
        }

        void Flat(string name, Mesh mesh, float scale, float y, Color c)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.up * (Lift + y);
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var m = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(m, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = FirstLayer + parts.Count;
            parts.Add(r);
            materials.Add(m);
            tints.Add(c);
        }

        void OnDestroy()
        {
            foreach (var m in materials) if (m) Destroy(m);
        }
    }
}
