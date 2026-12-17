using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Rune du sommeil, gravée dans le barrage de pierre du gardien : invisible tant que Caléane ne l'a pas révélée. Une fois
    /// trouvée, elle reste allumée (cercle et glyphe qui pulsent) et désigne à Caléo l'endroit à frapper : elle apparaît dans le
    /// violet de Caléane puis passe à l'orange de Caléo, celui qui doit agir maintenant (code couleur de la map 1). Son axe avant
    /// (bleu) pointe vers les joueurs : la face gravée regarde le pont.
    /// </summary>
    public class SleepRune : MonoBehaviour, IRevealable
    {
        static readonly Color Violet = new Color(0.72f, 0.42f, 1f), Force = new Color(1f, 0.55f, 0.15f);
        const float HandOver = 1.1f;
        float foundAt;

        public event Action Revealed;
        public bool Found { get; private set; }

        const float AppearTime = 0.7f;

        Renderer[] parts = new Renderer[0];
        float appearAt = -1f;
        Vector3 baseScale = Vector3.one;

        public Vector3 RevealPosition => transform.position;
        public bool IsRevealRelevant => !Found && isActiveAndEnabled;
        public int RevealPriority => 3;

        void OnEnable() => Registry<IRevealable>.Add(this);
        void OnDisable() => Registry<IRevealable>.Remove(this);

        void Awake()
        {
            baseScale = transform.localScale;
            BuildVisuals();
            Show(false);
        }

        void Update()
        {
            if (!Found) return;
            if (appearAt >= 0f)
            {
                float k = Mathf.Clamp01((Time.time - appearAt) / AppearTime);
                transform.localScale = baseScale * Mathf.SmoothStep(0.15f, 1f, k);     // la rune se dessine progressivement
                if (k >= 1f) appearAt = -1f;
            }
            float glow = 1.3f + 0.5f * Mathf.Sin(Time.time * 4f);
            Color c = Color.Lerp(Violet, Force, Mathf.Clamp01((Time.time - foundAt - AppearTime) / HandOver));   // à Caléo de frapper
            foreach (var r in parts) MaterialLibrary.SetEmission(r, c * glow);
        }

        public void Reveal(float duration, ChameleonCharacter by)
        {
            if (Found) return;
            MarkFound();
            appearAt = Time.time;
            transform.localScale = baseScale * 0.15f;
            FxFactory.Pulse(transform.position, 2.4f, Violet);
            FxFactory.Burst(FxKind.Sparkle, transform.position, Violet, 1.4f);
            AudioManager.Play(Sfx.Reveal, transform.position);
        }

        /// <summary>Rune trouvée sans effet (reprise à un point de contrôle, tests).</summary>
        public void MarkFound()
        {
            if (Found) return;
            Found = true;
            foundAt = Time.time;
            Show(true);
            Revealed?.Invoke();
        }

        void Show(bool visible)
        {
            foreach (var r in parts) if (r) r.enabled = visible;
        }

        /// <summary>Cercle, glyphe en croix et cœur, créés au lancement (matériaux d'exécution), sans ombre portée.</summary>
        void BuildVisuals()
        {
            var flat = Quaternion.Euler(90f, 0f, 0f);                        // le disque (axe Y du cylindre) se couche face au pont
            parts = new[]
            {
                Part(PrimitiveType.Cylinder, "Cercle", Vector3.zero, flat, new Vector3(0.95f, 0.015f, 0.95f)),
                Part(PrimitiveType.Cube, "Trait_1", new Vector3(0f, 0f, -0.012f), Quaternion.Euler(0f, 0f, 45f), new Vector3(0.75f, 0.09f, 0.02f)),
                Part(PrimitiveType.Cube, "Trait_2", new Vector3(0f, 0f, -0.012f), Quaternion.Euler(0f, 0f, -45f), new Vector3(0.75f, 0.09f, 0.02f)),
                Part(PrimitiveType.Sphere, "Coeur", new Vector3(0f, 0f, -0.02f), Quaternion.identity, new Vector3(0.2f, 0.2f, 0.08f)),
            };
        }

        Renderer Part(PrimitiveType type, string name, Vector3 local, Quaternion rotation, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = MaterialLibrary.Lit(Violet, 0.6f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }
    }
}
