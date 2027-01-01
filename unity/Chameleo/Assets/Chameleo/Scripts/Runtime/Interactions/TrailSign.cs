using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Panneau de sentier (finition de décembre 2026) : un poteau de bois, une planchette crème cerclée de bois, un pictogramme coloré et
    /// deux ou trois mots (« Camoufle-toi », « Utilise ta langue »…). Quelques-uns seulement, posés à l'entrée des paliers où un geste
    /// précis est attendu. Planté au sol au démarrage (masqué s'il n'y a pas de sol dessous), incliné vers la caméra de groupe pour rester
    /// lisible de haut, sans collision : il ne gêne jamais le passage.
    /// </summary>
    public class TrailSign : MonoBehaviour
    {
        const float PostHeight = 1.15f, BoardWidth = 1.5f, BoardHeight = 0.62f, Tilt = 32f;
        static readonly Color Wood = new Color(0.42f, 0.27f, 0.16f), WoodDark = new Color(0.3f, 0.19f, 0.11f);

        public string icon = UIIcon.Warning;
        public string text = "";
        public Color color = new Color(0.25f, 0.55f, 0.95f);
        [Tooltip("Agrandit la planchette et son texte (1 : taille d'origine), pour qu'il se lise depuis le canapé")] [Min(0.5f)] public float size = 1f;
        [Tooltip("La planchette se replie sur son poteau tant qu'un caméléon passe derrière elle à l'écran")] public bool stepsAside;
        const float Margin = 28f, ComeBack = 0.25f, FoldSpeed = 11f, Folded = 0.02f;   // px à 1080p, s, par s, part de la taille
        static readonly List<TrailSign> Standing = new List<TrailSign>();
        bool built;
        Transform board;
        float open = 1f, busyAt = -10f;

        /// <summary>
        /// Pose un panneau (à la construction de la map) à côté du point d'entrée d'un palier. <paramref name="offset"/> se lit dans le
        /// repère de l'écran (x vers la droite, z vers le fond) : le panneau garde sa place et fait face à la caméra de groupe de la scène.
        /// </summary>
        public static TrailSign Add(PuzzleZone zone, string icon, string text, Color color, Vector3 offset, float size = 1f)
        {
            var go = new GameObject("Panneau_" + text.Replace(' ', '_'));
            go.transform.SetParent(zone.transform, false);
            Vector3 entry = zone.checkpoint && zone.checkpoint.points.Length > 0 ? zone.checkpoint.points[0].position : zone.transform.position;
            var rig = FindFirstObjectByType<GroupCamera>();
            Quaternion facing = rig ? rig.FlatFacing : Quaternion.identity;
            go.transform.SetPositionAndRotation(entry + facing * offset, facing);
            var sign = go.AddComponent<TrailSign>();
            sign.icon = icon;
            sign.text = text;
            sign.color = color;
            sign.size = size;
            return sign;
        }

        void Start() => Build();
        void OnEnable() => Standing.Add(this);
        void OnDisable() => Standing.Remove(this);

        /// <summary>Une bulle au-dessus de ce caméléon couvrirait-elle un panneau ? (vu le 01/01/2027, map 3 : « Utilise ta langue » à moitié caché)</summary>
        public static bool BubbleWouldHide(ChameleonCharacter c)
        {
            const float halfBubble = 175f, tall = 90f;                // px à 1080p
            var cam = Camera.main;
            if (!cam || !c) return false;
            float k = Screen.height / 1080f;
            Vector3 head = cam.WorldToScreenPoint(c.transform.position + Vector3.up * 1.9f);
            foreach (var s in Standing)
            {
                if (!s.board) continue;
                Vector3 at = cam.WorldToScreenPoint(s.board.position), edge = cam.WorldToScreenPoint(s.board.position + cam.transform.right * (BoardWidth * 0.5f * s.size));
                if (at.z <= 0f || at.x < 0f || at.x > Screen.width || at.y < 0f || at.y > Screen.height) continue;
                float half = Mathf.Abs(edge.x - at.x);
                if (Mathf.Abs(at.x - head.x) < half + halfBubble * k && Mathf.Abs(at.y - head.y) < half * 0.5f + tall * k) return true;
            }
            return false;
        }

        void LateUpdate()
        {
            var cam = stepsAside && board ? Camera.main : null;
            if (!cam) return;
            if (HidesSomeone(cam)) busyAt = Time.time;
            float target = Time.time - busyAt < ComeBack ? Folded : 1f;
            if (open == target) return;
            open = UIMotion.Reduced ? target : Mathf.MoveTowards(open, target, FoldSpeed * Time.deltaTime);
            board.localScale = Vector3.one * (size * open);
        }

        /// <summary>Un caméléon est-il derrière la planchette dépliée (ou tout près de son bord) à l'écran ?</summary>
        bool HidesSomeone(Camera cam)
        {
            Vector3 right = board.right * ((BoardWidth + 0.1f) * 0.5f * size), up = board.up * ((BoardHeight + 0.1f) * 0.5f * size);
            Vector2 a = cam.WorldToScreenPoint(board.position - right - up), b = cam.WorldToScreenPoint(board.position + right - up),
                    c = cam.WorldToScreenPoint(board.position - right + up), d = cam.WorldToScreenPoint(board.position + right + up);
            float m = Margin * Screen.height / 1080f;
            Vector2 lo = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d)) - new Vector2(m, m), hi = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d)) + new Vector2(m, m);
            foreach (var who in ChameleonCharacter.All)
            {
                if (!who) continue;
                Vector3 p = cam.WorldToScreenPoint(who.Center);
                if (p.z > 0f && p.x > lo.x && p.x < hi.x && p.y > lo.y && p.y < hi.y) return true;
            }
            return false;
        }

        void Build()
        {
            if (built) return;
            built = true;
            Vector3 from = transform.position + Vector3.up * 3f;
            if (!Physics.Raycast(from, Vector3.down, out var hit, 7f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
            {
                gameObject.SetActive(false);                           // jamais de panneau qui flotte au-dessus du vide
                return;
            }
            transform.position = hit.point;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);   // face à la caméra de groupe (orientation posée par Add)

            Part(PrimitiveType.Cylinder, "Poteau", new Vector3(0f, PostHeight * 0.5f, 0f), new Vector3(0.12f, PostHeight * 0.5f, 0.12f), Wood);
            board = new GameObject("Planchette").transform;
            board.SetParent(transform, false);
            board.localPosition = new Vector3(0f, PostHeight + BoardHeight * 0.35f * size, -0.08f);
            board.localScale = Vector3.one * size;                    // le poteau garde sa hauteur
            board.localRotation = Quaternion.Euler(Tilt, 0f, 0f);    // incliné vers l'arrière : lisible depuis la plongée de la caméra
            Part(PrimitiveType.Cube, "Cadre", Vector3.zero, new Vector3(BoardWidth + 0.1f, BoardHeight + 0.1f, 0.07f), WoodDark, board);
            Part(PrimitiveType.Cube, "Fond", new Vector3(0f, 0f, -0.04f), new Vector3(BoardWidth, BoardHeight, 0.02f), UITheme.Cream, board);
            Part(PrimitiveType.Cube, "Bandeau", new Vector3(-BoardWidth * 0.5f + 0.27f, 0f, -0.052f), new Vector3(0.5f, BoardHeight - 0.06f, 0.01f), color, board);

            Label("Pictogramme", icon, UITheme.IconFont, 4.2f, UITheme.Paper, new Vector3(-BoardWidth * 0.5f + 0.27f, 0f, -0.062f), new Vector2(0.48f, 0.5f), board);
            var t = Label("Texte", text, UITheme.DisplayFont, 2.3f, UITheme.Ink, new Vector3(0.24f, 0f, -0.062f), new Vector2(BoardWidth - 0.62f, BoardHeight - 0.08f), board);
            t.enableAutoSizing = true;                                 // statique : réglé une fois à la création
            t.fontSizeMin = 1.2f;
            t.fontSizeMax = 2.6f;
        }

        void Part(PrimitiveType type, string name, Vector3 local, Vector3 scale, Color c, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());                      // décoratif : ne bloque ni les caméléons ni la langue
            go.transform.SetParent(parent ? parent : transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit(c, 0.15f);
        }

        static TextMeshPro Label(string name, string content, TMP_FontAsset font, float size, Color c, Vector3 local, Vector2 box, Transform parent)
        {
            var go = new GameObject(name, typeof(TextMeshPro));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var t = go.GetComponent<TextMeshPro>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.color = c;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.rectTransform.sizeDelta = box;
            return t;
        }
    }
}
