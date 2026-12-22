using TMPro;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Cœur du lotus (palier 6 des chutes, décembre 2026) : réunis sur la fleur, les quatre caméléons lui donnent chacun leur pouvoir.
    /// Il prend la couleur et le pictogramme de celui qu'il attend ; l'ordre se lit donc sur la fleur elle-même.
    /// </summary>
    public class LotusHeart : MonoBehaviour, IRevealable, IForceInteractable
    {
        const float Reach = 2.2f, Near = 0.5f, SymbolHeight = 1.9f;

        public Renderer heart;
        TextMeshPro symbol;
        CharacterId? wanted;

        /// <summary>Le caméléon dont le cœur attend le pouvoir (aucun : il dort ou il est comblé).</summary>
        public CharacterId? Wanted
        {
            get => wanted;
            set
            {
                if (wanted == value) return;
                wanted = value;
                if (value != null) FxFactory.Pulse(transform.position + Vector3.up * 0.1f, 1.8f, Level01.PowerColors.Of(value.Value));
            }
        }

        void OnEnable() { Registry<IRevealable>.Add(this); Registry<IForceInteractable>.Add(this); }
        void OnDisable() { Registry<IRevealable>.Remove(this); Registry<IForceInteractable>.Remove(this); }

        public Vector3 RevealPosition => transform.position;
        public bool IsRevealRelevant => isActiveAndEnabled && wanted == CharacterId.Caleane;
        public int RevealPriority => 4;
        public void Reveal(float duration, ChameleonCharacter by) { }

        public bool IsForceAvailable => isActiveAndEnabled && wanted == CharacterId.Caleo;
        /// <summary>Tout le lotus répond : Caléo n'a pas à coller son nez au cœur.</summary>
        public Vector3 ClosestPoint(Vector3 from)
        {
            Vector3 d = from - transform.position;
            return d.magnitude < Reach ? from - d.normalized * Mathf.Min(Near, d.magnitude) : transform.position;
        }
        public bool ApplyForce(ChameleonCharacter by, Vector3 direction) => IsForceAvailable;

        void Update()
        {
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            Color c = wanted != null ? Level01.PowerColors.Of(wanted.Value) : new Color(1f, 0.85f, 0.4f);
            if (heart)
            {
                MaterialLibrary.SetEmission(heart, c * (wanted != null ? 1.2f + 0.8f * beat : 0.3f));
                heart.transform.localScale = Vector3.one * (wanted != null ? 1f + 0.14f * beat : 1f);
            }
            if (!symbol) symbol = MakeSymbol();
            symbol.enabled = wanted != null;
            if (wanted == null) return;
            symbol.text = Level01.PowerColors.Icon(wanted.Value);
            symbol.color = Color.Lerp(c, Color.white, 0.3f);
            var cam = Camera.main;
            if (cam) symbol.transform.rotation = Quaternion.LookRotation(symbol.transform.position - cam.transform.position, Vector3.up);
        }

        TextMeshPro MakeSymbol()
        {
            var go = new GameObject("Pictogramme", typeof(TextMeshPro));
            go.transform.SetParent(transform, false);
            go.transform.position = transform.position + Vector3.up * SymbolHeight;
            var t = go.GetComponent<TextMeshPro>();
            t.font = UITheme.IconFont;
            t.fontSize = 9f;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(2f, 2f);
            t.outlineWidth = 0.22f;
            t.outlineColor = new Color32(20, 34, 22, 255);
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }
    }
}
