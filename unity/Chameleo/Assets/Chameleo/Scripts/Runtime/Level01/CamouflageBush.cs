using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Buisson de camouflage de la clairière de l'esprit (map 1, décembre 2026). Un buisson à la couleur d'un caméléon cache ce
    /// caméléon-là dès qu'il y entre (orange Caléo, bleu Caléa, vert Caléon, violet Caléane), et lui seul ; un buisson vert de la
    /// forêt cache n'importe quel caméléon, à condition qu'il se camoufle. Caché, l'esprit ne le vise plus et son piqué l'épargne
    /// (<see cref="DivingPredator.IsHidden"/>) ; ressorti, il redevient une proie. Le buisson luit doucement (fluorescent) et porte
    /// le pictogramme de son caméléon ; il frémit et lâche des feuilles quand quelqu'un s'y cache.
    /// </summary>
    public class CamouflageBush : MonoBehaviour
    {
        const float WobbleTime = 0.55f, HeightTolerance = 1.5f, IdleGlow = 0.22f, BreatheGlow = 0.14f, OccupiedGlow = 0.5f;

        [Tooltip("Buisson vert de la forêt : tout caméléon camouflé s'y cache")] public bool anyone;
        [Tooltip("Buisson de couleur : le seul caméléon qu'il cache")] public CharacterId owner;
        public Color color = Color.green;
        [Tooltip("Rayon (m) dans lequel on est dans le buisson")] public float radius = 1.6f;
        public Renderer[] leaves = new Renderer[0];
        [Tooltip("Ce qui frémit quand on y entre")] public Transform visual;
        [Tooltip("Pictogramme au-dessus du buisson (pouvoir de son caméléon ; œil barré pour un buisson vert)")] public string icon;
        public float iconHeight = 2.2f;
        public Light glow;

        TextMeshPro symbol;

        readonly HashSet<ChameleonCharacter> inside = new HashSet<ChameleonCharacter>();
        readonly List<ChameleonCharacter> leaving = new List<ChameleonCharacter>();
        Vector3 restScale = Vector3.one, symbolScale = Vector3.one;
        float wobbleUntil, lightRest, phase, lastGlow = -1f;

        /// <summary>Caméléons cachés dans ce buisson en ce moment.</summary>
        public int Occupants => inside.Count;
        public bool Occupied => inside.Count > 0;

        /// <summary>Ce buisson peut cacher ce caméléon (le sien, ou un buisson vert).</summary>
        public bool Accepts(ChameleonCharacter c) => c && (anyone || c.Id == owner);
        /// <summary>Il faut se camoufler pour y être caché (buisson vert).</summary>
        public bool NeedsCamouflage => anyone;

        public bool Contains(ChameleonCharacter c)
        {
            if (!c || c.IsRespawning) return false;
            var d = c.Feet - transform.position;
            float vertical = d.y;
            d.y = 0f;
            return d.magnitude <= radius && Mathf.Abs(vertical) < HeightTolerance;
        }

        /// <summary>Caché ici : dans son buisson de couleur, ou camouflé dans un buisson vert.</summary>
        public bool Hides(ChameleonCharacter c) => Contains(c) && Accepts(c) && (!anyone || c.IsCamouflaged);

        void Start()
        {
            if (!string.IsNullOrEmpty(icon)) symbol = MakeSymbol();
            if (visual) restScale = visual.localScale;
            if (symbol) symbolScale = symbol.transform.localScale;
            if (glow) lightRest = glow.intensity;
            phase = Random.value * 6f;
        }

        void Update()
        {
            foreach (var c in ChameleonCharacter.All)
                if (c && Hides(c) && inside.Add(c)) Entered(c);
            leaving.Clear();
            foreach (var c in inside) if (!c || !Hides(c)) leaving.Add(c);
            foreach (var c in leaving) { inside.Remove(c); if (c) Wobble(0.5f); }

            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.7f + phase);
            // fluorescent, plus vif quand il protège quelqu'un ; modéré : plus fort, la lueur virait au blanc dans Chrome
            float k = Occupied ? OccupiedGlow : IdleGlow + BreatheGlow * breathe;
            if (Mathf.Abs(k - lastGlow) > 0.01f)
            {
                lastGlow = k;
                foreach (var r in leaves) MaterialLibrary.SetEmission(r, color * k);
            }
            if (glow) glow.intensity = lightRest * (Occupied ? 1.8f : 0.8f + 0.4f * breathe);
            if (symbol) symbol.transform.localScale = symbolScale * (Occupied ? 1.15f : 1f + 0.05f * breathe);
            if (!visual) return;
            float left = wobbleUntil - Time.time;
            visual.localScale = left > 0f ? restScale * (1f + 0.08f * Mathf.Sin(left * 32f) * left / WobbleTime) : restScale;
        }

        void LateUpdate()
        {
            if (!symbol) return;
            var cam = Camera.main;
            if (cam) symbol.transform.rotation = Quaternion.LookRotation(symbol.transform.position - cam.transform.position, Vector3.up);
        }

        void Entered(ChameleonCharacter c)
        {
            Wobble(1f);
            FxFactory.Burst(FxKind.Leaves, c.Center, color, 0.8f);
            FxFactory.Pulse(transform.position, radius * 1.25f, color);
            AudioManager.Play(Sfx.Camouflage, transform.position, 0.6f);
        }

        void Wobble(float strength) => wobbleUntil = Time.time + WobbleTime * strength;

        TextMeshPro MakeSymbol()
        {
            var go = new GameObject("Pictogramme", typeof(TextMeshPro));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * iconHeight;
            var t = go.GetComponent<TextMeshPro>();
            t.font = UITheme.IconFont;
            t.text = icon;
            t.fontSize = 6f;
            t.color = Color.Lerp(color, Color.white, 0.45f);
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(1.4f, 1.4f);
            t.outlineWidth = 0.22f;                                         // liseré sombre : lisible sur le feuillage
            t.outlineColor = new Color32(20, 34, 22, 255);
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }
    }
}
