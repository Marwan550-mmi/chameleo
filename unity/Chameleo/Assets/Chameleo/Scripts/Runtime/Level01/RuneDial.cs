using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Dalle à symbole du palier 7 (énigme à quatre joueurs, map 1, décembre 2026). Cachée sous la mousse tant que la Vigilance de
    /// Caléa ne l'a pas éveillée ; ensuite, chaque fois qu'un caméléon monte dessus, son symbole tourne d'un cran parmi les quatre
    /// pouvoirs (œil de Caléa, étincelle de Caléane, poing de Caléo, bouclier de Caléon, chacun dans sa couleur). Il faut en
    /// descendre pour la faire tourner encore. Quand Caléane a révélé la combinaison, une dalle juste s'entoure d'or ; les quatre
    /// justes en même temps, elles se verrouillent. Rien n'est à mémoriser : la combinaison reste affichée au-dessus du gardien.
    /// </summary>
    public class RuneDial : MonoBehaviour
    {
        const float HeightTolerance = 0.9f, ExitMargin = 0.3f, Rise = 0.09f, RiseTime = 0.6f, PopTime = 0.3f;
        /// <summary>Les quatre symboles, dans l'ordre où ils défilent.</summary>
        public static readonly CharacterId[] Symbols = { CharacterId.Calea, CharacterId.Caleane, CharacterId.Caleo, CharacterId.Caleon };
        static readonly Color Gold = new Color(1f, 0.82f, 0.3f), Hidden = new Color(0.4f, 0.47f, 0.33f), Stone = new Color(0.58f, 0.58f, 0.63f);

        [Tooltip("Rang affiché (1 à 4, de gauche à droite à l'écran)")] public int rank = 1;
        public float radius = 0.7f;

        public int Current { get; private set; }
        public int Target { get; private set; } = -1;
        public bool IsAwake { get; private set; }
        public bool TargetKnown { get; private set; }
        public bool Locked { get; private set; }
        public bool IsRight => Target >= 0 && Current == Target;
        public int Turns { get; private set; }
        public readonly HashSet<CharacterId> TurnedBy = new HashSet<CharacterId>();
        public event Action<RuneDial, ChameleonCharacter> Turned;
        /// <summary>
        /// Pierre de mémoire (palier 7, version du 18/12/2026) : le signe ne tourne plus, il est fixe ; monter dessus « appuie » la
        /// pierre (événement <see cref="Pressed"/>), et le gardien la fait briller quand il montre sa suite.
        /// </summary>
        public bool memory;
        public event Action<RuneDial, ChameleonCharacter> Pressed;
        float flashAt = -9f, flashLength = 0.5f;
        Color flashColor = Color.white;

        readonly HashSet<ChameleonCharacter> inside = new HashSet<ChameleonCharacter>();
        readonly List<ChameleonCharacter> gone = new List<ChameleonCharacter>();
        readonly List<Material> owned = new List<Material>();
        Transform plate;
        Renderer plateRenderer;
        Material ringMat;
        TextMeshPro glyph, number;
        float awakeAt = -9f, popAt = -9f, lastRing = -1f;
        Vector3 rest;
        bool built;

        public void SetCombination(int start, int target)
        {
            Current = start;
            Target = target;
            if (glyph) Paint();
        }

        public bool Contains(ChameleonCharacter c, float margin = 0f)
        {
            if (!c || c.IsRespawning) return false;
            Vector3 d = c.Feet - transform.position;
            float dy = d.y;
            d.y = 0f;
            return d.magnitude <= radius + margin && Mathf.Abs(dy) < HeightTolerance;
        }

        /// <summary>La Vigilance de Caléa l'a trouvée : elle sort de la mousse et montre son symbole.</summary>
        public void Wake()
        {
            if (IsAwake) return;
            Build();
            IsAwake = true;
            awakeAt = Time.time;
            inside.Clear();
            foreach (var c in ChameleonCharacter.All) if (Contains(c)) inside.Add(c);   // qui s'y tenait déjà ne la fait pas tourner
            glyph.gameObject.SetActive(true);
            number.gameObject.SetActive(!memory);                                     // pas de rang sur une pierre de mémoire
            FxFactory.Burst(FxKind.Leaves, transform.position + Vector3.up * 0.2f, Hidden, 0.8f);
            Paint();
        }

        public void ShowTarget() => TargetKnown = true;

        /// <summary>Pierre de mémoire : signe fixe (indice dans <see cref="Symbols"/>).</summary>
        public void SetSign(int symbol)
        {
            memory = true;
            Current = Mathf.Clamp(symbol, 0, Symbols.Length - 1);
            Target = Current;
            if (glyph) Paint();
        }

        /// <summary>Fait briller la pierre (le gardien la montre, ou un joueur l'a bien appuyée).</summary>
        public void Flash(Color color, float length = 0.5f)
        {
            flashColor = color;
            flashLength = Mathf.Max(0.1f, length);
            flashAt = Time.time;
            popAt = Time.time;
            FxFactory.Burst(FxKind.Sparkle, transform.position + Vector3.up * 0.25f, color, 0.7f);
        }

        /// <summary>Qui se tient sur la pierre en ce moment (ne compte pas comme un nouvel appui).</summary>
        public void Rearm()
        {
            inside.Clear();
            foreach (var c in ChameleonCharacter.All) if (Contains(c)) inside.Add(c);
        }

        public void Lock()
        {
            Locked = true;
            FxFactory.Pulse(transform.position, radius * 2.2f, Gold);
        }

        void Start() => Build();

        void Build()
        {
            if (built) return;
            built = true;
            rest = transform.position;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Dalle";
            Destroy(go.GetComponent<Collider>());
            plate = go.transform;
            plate.SetParent(transform, false);
            plate.localScale = new Vector3(radius * 2f, 0.06f, radius * 2f);
            plate.localPosition = Vector3.up * -0.03f;
            plateRenderer = go.GetComponent<Renderer>();
            plateRenderer.sharedMaterial = Own(new Material(MaterialLibrary.Lit(Hidden, 0.1f)));
            var ring = new GameObject("Liseré", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = Vector3.up * 0.04f;
            ring.transform.localScale = Vector3.one * radius * 1.08f;
            ring.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.84f, 1f, 48);
            ringMat = Own(new Material(MaterialLibrary.Unlit(Color.white)));
            MaterialLibrary.MakeTransparent(ringMat, false);
            ringMat.color = new Color(1f, 1f, 1f, 0f);
            var rr = ring.GetComponent<MeshRenderer>();
            rr.sharedMaterial = ringMat;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            Vector3 away = ViewAway(), right = Vector3.Cross(Vector3.up, away);
            var lying = Quaternion.LookRotation(Vector3.down, away);
            glyph = Text("Symbole", UITheme.IconFont, 7.5f, transform.position + Vector3.up * 0.05f, lying);
            number = Text("Rang", UITheme.DisplayFont, 3.4f, transform.position - away * (radius + 0.35f) - right * (radius * 0.2f) + Vector3.up * 0.03f, lying);
            number.text = rank.ToString();
            glyph.gameObject.SetActive(false);
            number.gameObject.SetActive(false);
        }

        Material Own(Material m)
        {
            owned.Add(m);
            return m;
        }

        TextMeshPro Text(string name, TMP_FontAsset font, float fontSize, Vector3 at, Quaternion rot)
        {
            var go = new GameObject(name, typeof(TextMeshPro));
            go.transform.SetParent(transform, true);
            go.transform.SetPositionAndRotation(at, rot);
            var t = go.GetComponent<TextMeshPro>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(1.6f, 1.6f);
            t.outlineWidth = 0.22f;
            t.outlineColor = new Color32(20, 26, 30, 255);
            t.color = new Color(1f, 0.98f, 0.92f);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        static Vector3 ViewAway()
        {
            Vector3 v = GroupCamera.Main ? -GroupCamera.Main.offset : Camera.main ? Camera.main.transform.forward : Vector3.left;
            v.y = 0f;
            return v.sqrMagnitude < 0.01f ? Vector3.left : v.normalized;
        }

        void Update()
        {
            if (!IsAwake) return;
            float k = Mathf.SmoothStep(0f, 1f, (Time.time - awakeAt) / RiseTime);
            transform.position = rest + Vector3.up * (Rise * k);
            plateRenderer.sharedMaterial.color = Color.Lerp(Hidden, memory ? Painted() : Stone, k);
            if (!Locked) Steps();
            float pop = Mathf.Clamp01((Time.time - popAt) / PopTime);
            glyph.transform.localScale = Vector3.one * (1f + 0.35f * (1f - pop));
            Ring(k);
        }

        /// <summary>Pierre de mémoire : disque à la couleur du pouvoir et signe clair, comme les repères au sol ; plus vif quand elle brille.</summary>
        Color Painted()
        {
            Color own = PowerColors.Of(Symbols[Current]);
            float flash = Mathf.Clamp01(1f - (Time.time - flashAt) / flashLength);
            return Color.Lerp(Color.Lerp(own, Color.black, 0.35f), Color.Lerp(own, Color.white, 0.25f), flash);
        }

        void Steps()
        {
            foreach (var c in ChameleonCharacter.All)
                if (Contains(c) && inside.Add(c)) Turn(c);
            gone.Clear();
            foreach (var c in inside) if (!c || !Contains(c, ExitMargin)) gone.Add(c);
            foreach (var c in gone) inside.Remove(c);
        }

        void Turn(ChameleonCharacter by)
        {
            if (memory)
            {
                Turns++;
                TurnedBy.Add(by.Id);
                popAt = Time.time;
                Pressed?.Invoke(this, by);
                return;
            }
            Current = (Current + 1) % Symbols.Length;
            Turns++;
            TurnedBy.Add(by.Id);
            popAt = Time.time;
            Paint();
            var color = PowerColors.Of(Symbols[Current]);
            FxFactory.Burst(FxKind.Sparkle, transform.position + Vector3.up * 0.25f, color, 0.6f);
            AudioManager.Play(TargetKnown && IsRight ? Sfx.Ring : Sfx.Click, transform.position, 0.8f);
            Turned?.Invoke(this, by);
        }

        void Paint()
        {
            var id = Symbols[Mathf.Clamp(Current, 0, Symbols.Length - 1)];
            glyph.text = PowerColors.Icon(id);
            glyph.color = memory ? UITheme.Cream : Color.Lerp(PowerColors.Of(id), Color.white, 0.2f);
        }

        void Ring(float shown)
        {
            float flash = Mathf.Clamp01(1f - (Time.time - flashAt) / flashLength);
            if (memory)
            {
                Color own = Color.Lerp(PowerColors.Of(Symbols[Current]), Color.white, 0.3f);
                Color m = Color.Lerp(own, flashColor, flash);
                float ma = shown * Mathf.Lerp(Locked ? 0.95f : 0.55f, 1f, flash);
                if (Locked) m = Color.Lerp(Gold, m, flash);
                ringMat.color = new Color(m.r, m.g, m.b, ma);
                plate.localScale = new Vector3(radius * 2f * (1f + 0.12f * flash), 0.06f, radius * 2f * (1f + 0.12f * flash));
                return;
            }
            bool right = TargetKnown && IsRight;
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            Color c = Locked ? Gold : right ? Color.Lerp(Gold, Color.white, 0.25f * beat) : Color.Lerp(PowerColors.Of(Symbols[Current]), Color.white, 0.3f);
            float a = shown * (Locked ? 0.95f : right ? 0.75f + 0.25f * beat : 0.6f);
            if (Mathf.Abs(a + c.r - lastRing) < 0.005f) return;
            lastRing = a + c.r;
            ringMat.color = new Color(c.r, c.g, c.b, a);
        }

        void OnDestroy()
        {
            foreach (var m in owned) if (m) Destroy(m);
        }
    }
}
