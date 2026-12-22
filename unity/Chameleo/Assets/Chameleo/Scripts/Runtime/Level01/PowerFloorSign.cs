using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Repère au sol à l'entrée d'une épreuve de la map 1 (décembre 2026) : une pastille lumineuse par pouvoir qui sert, à la couleur
    /// et avec le pictogramme du caméléon (orange et poing : Caléo, Force ; bleu et œil : Caléa, Vigilance ; vert et bouclier : Caléon,
    /// Protection ; violet et étincelle : Caléane, Révélation), numérotées et reliées par des chevrons dans l'ordre où ils servent,
    /// de gauche à droite à l'écran. Vu dès l'arrivée de l'équipe ; la pastille en cours bat, celles déjà faites portent une coche ;
    /// tout s'éteint quand l'épreuve est réussie. Les étapes sont celles que l'épreuve attend vraiment (<see cref="IPowerRelay"/>) :
    /// jamais de fausse indication. Aucun texte : couleurs, pictogrammes et chiffres suffisent.
    /// </summary>
    public class PowerFloorSign : MonoBehaviour
    {
        public const float Pip = 0.6f, Gap = 1.75f;
        const float TeamRange = 18f, Lift = 0.05f;

        public PuzzleZone zone;
        [Tooltip("Pouvoirs attendus, dans l'ordre (repris de l'épreuve quand elle les donne elle-même)")] public CharacterId[] steps = new CharacterId[0];

        class Mark
        {
            public Transform root;
            public Material fill, ring, back;
            public TextMeshPro icon, rank;
            public Color color;
            public CharacterId id;
        }

        readonly List<Mark> marks = new List<Mark>();
        readonly List<TextMeshPro> arrows = new List<TextMeshPro>();
        readonly List<Material> owned = new List<Material>();
        float shown;
        bool built;

        public CharacterId[] Steps => zone is IPowerRelay r && r.RelaySteps != null && r.RelaySteps.Length > 0 ? r.RelaySteps : steps;
        /// <summary>0 : éteint ; 1 : bien visible (tests).</summary>
        public float Shown => shown;
        int Done => zone is IPowerRelay r ? r.RelayDone : zone && zone.IsComplete ? Steps.Length : 0;

        void Start() => Build();

        void Build()
        {
            if (built) return;
            built = true;
            var ids = Steps;
            if (ids == null || ids.Length == 0) return;
            // l'ordre se lit de gauche à droite à l'écran ; les pictogrammes ont le haut vers le fond de l'image. Direction prise sur le
            // réglage de la caméra de jeu, pas sur la caméra du moment (au chargement, elle n'est pas encore à sa place : dans Chrome
            // les pastilles s'empilaient de haut en bas, pictogrammes couchés de travers)
            Vector3 away = ViewAway();
            Vector3 right = Vector3.Cross(Vector3.up, away);
            var lying = Quaternion.LookRotation(Vector3.down, away);         // texte couché au sol, lisible depuis la caméra
            for (int i = 0; i < ids.Length; i++)
            {
                var at = transform.position + right * ((i - (ids.Length - 1) * 0.5f) * Gap);
                marks.Add(MakeMark(ids[i], i, ids.Length, at, lying, right, away));
                if (i == ids.Length - 1) continue;
                var arrow = Glyph("Chevron_" + i, UIIcon.CaretRight, 5.5f, new Color(1f, 0.97f, 0.88f), transform);
                arrow.transform.position = at + right * (Gap * 0.5f) + Vector3.up * (Lift + 0.03f);
                arrow.transform.rotation = lying;
                arrows.Add(arrow);
            }
        }

        public static Vector3 ViewAway()
        {
            Vector3 v = GroupCamera.Main ? -GroupCamera.Main.offset : Camera.main ? Camera.main.transform.forward : Vector3.left;
            v.y = 0f;
            return v.sqrMagnitude < 0.01f ? Vector3.left : v.normalized;
        }

        Mark MakeMark(CharacterId id, int index, int count, Vector3 at, Quaternion lying, Vector3 right, Vector3 away)
        {
            var m = new Mark { id = id, color = PowerColors.Of(id) };
            m.root = new GameObject("Pastille_" + id).transform;
            m.root.SetParent(transform, false);
            m.root.position = at;
            m.back = Flat("Ombre", ProceduralMeshes.Disc(1f, 48), m.root, Pip * 1.3f, 0f, new Color(0.04f, 0.07f, 0.04f, 0f), false);
            m.fill = Flat("Couleur", ProceduralMeshes.Disc(1f, 48), m.root, Pip, 0.01f, m.color, false);   // pas additif : l'orange reste orange sur l'herbe
            m.ring = Flat("Liseré", ProceduralMeshes.Ring(0.86f, 1f, 64), m.root, Pip * 1.18f, 0.015f, m.color, true);
            m.icon = Glyph("Pictogramme", PowerColors.Icon(id), 7f, new Color(1f, 0.98f, 0.92f), m.root);
            m.icon.transform.position = at + Vector3.up * (Lift + 0.03f);
            m.icon.transform.rotation = lying;
            if (count > 1)                                                    // rang : l'ordre ne dépend pas que des chevrons
            {
                m.rank = Glyph("Rang", (index + 1).ToString(), 3.6f, new Color(1f, 0.98f, 0.92f), m.root, UITheme.DisplayFont);
                m.rank.transform.position = at + away * (Pip * 1.55f) - right * (Pip * 0.9f) + Vector3.up * (Lift + 0.03f);
                m.rank.transform.rotation = lying;
            }
            return m;
        }

        Material Flat(string name, Mesh mesh, Transform parent, float scale, float y, Color c, bool additive)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * (Lift + y);
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(mat, additive);
            mat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0f));
            owned.Add(mat);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return mat;
        }

        static TextMeshPro Glyph(string name, string text, float size, Color c, Transform parent, TMP_FontAsset font = null)
        {
            var go = new GameObject(name, typeof(TextMeshPro));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshPro>();
            t.font = font ? font : UITheme.IconFont;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(1.6f, 1.6f);
            t.outlineWidth = 0.2f;                                           // liseré sombre : lisible sur l'herbe claire
            t.outlineColor = new Color32(20, 34, 22, 255);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        void Update()
        {
            if (!built) Build();
            if (marks.Count == 0 || !zone) return;
            float team = float.MaxValue;
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning) team = Mathf.Min(team, Vector3.Distance(c.Feet, transform.position));
            shown = Mathf.MoveTowards(shown, !zone.IsComplete && team < TeamRange ? 1f : 0f, Time.deltaTime * 1.5f);
            bool visible = shown > 0.01f;
            for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(visible);
            if (!visible) return;
            int done = Mathf.Clamp(Done, 0, marks.Count);
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            for (int i = 0; i < marks.Count; i++)
            {
                var m = marks[i];
                bool finished = i < done, current = i == done;
                float strength = finished ? 0.45f : current ? 0.8f + 0.2f * beat : 0.6f;
                m.back.color = new Color(0.04f, 0.07f, 0.04f, 0.5f * shown);
                m.fill.color = Tint(m.color, strength * shown);
                m.ring.color = Tint(Color.Lerp(m.color, Color.white, 0.35f), (current ? 0.6f + 0.4f * beat : 0.55f) * shown);
                m.root.localScale = Vector3.one * (current ? 1f + 0.06f * beat : 1f);
                m.icon.text = finished ? UIIcon.CheckFat : PowerColors.Icon(m.id);
                m.icon.alpha = shown;
                if (m.rank) m.rank.alpha = shown;
            }
            foreach (var a in arrows) a.alpha = shown * 0.9f;
        }

        static Color Tint(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        void OnDestroy()
        {
            foreach (var m in owned) if (m) Destroy(m);
        }
    }
}
