using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Mécanisme qui réveille le gardien de pierre (palier 7, map 1, décembre 2026). Quatre pouvoirs et une énigme à quatre :
    /// 1. Caléa (Vigilance) le trouve : la rainure fissurée, l'encoche sous la mousse, le bloc mobile et les quatre dalles s'éclairent
    ///    de bleu ; avant, tout se confond avec le sol et les rochers.
    /// 2. Caléane (Révélation) fait apparaître les symboles : la combinaison des quatre pouvoirs, en grand au-dessus du gardien
    ///    (numérotée de 1 à 4, de gauche à droite), des chevrons du bloc vers l'encoche et un cadenas violet sur le bloc.
    /// 3. Tous les quatre : chacun monte sur une dalle pour faire tourner son symbole jusqu'à recopier la combinaison.
    /// 4. Caléo (Force) pousse le bloc : il glisse dans sa rainure jusqu'à l'encoche ; une coulée de lumière court jusqu'au cœur
    ///    du gardien, qui se réveille (Caléon le calme ensuite, voir <see cref="Palier5Gardien"/>).
    /// Avant son tour, la Force fait seulement trembler le bloc et un conseil dit ce qui manque : aucune étape ne se saute.
    /// </summary>
    public class GuardianMechanism : MonoBehaviour, IHiddenPath, IRevealable, IForceInteractable
    {
        public enum Stage { Hidden, Found, Revealed, Unlocked, Sliding, Seated }

        const float SlideTime = 1.1f, SinkDepth = 0.35f, SinkTime = 0.25f, FlowTime = 0.55f, ShowStep = 0.22f, GlyphGap = 1.25f;
        static readonly Color Blue = PowerColors.Bleu, Violet = PowerColors.Violet, Orange = PowerColors.Orange, Gold = new Color(1f, 0.82f, 0.3f);
        static readonly Color Moss = new Color(0.4f, 0.48f, 0.32f), Stone = new Color(0.55f, 0.55f, 0.6f), Dark = new Color(0.08f, 0.07f, 0.09f);

        public RuneDial[] dials = new RuneDial[0];
        [Tooltip("Bloc mobile (BoxCollider, calque gameplay)")] public BoxCollider block;
        [Tooltip("Encoche au sol, au bout de la rainure")] public Transform socket;
        [Tooltip("Où la combinaison apparaît (au-dessus du gardien)")] public Transform display;
        public StoneGiant giant;
        [Tooltip("Graine de la combinaison (négative : tirée au hasard à chaque partie)")] public int seed = -1;
        [Tooltip("Version jeu de mémoire (18/12/2026, audit UX) : le géant montre une suite de signes, l'équipe la refait sur les " +
                 "pierres en trois manches. Décoché : l'ancienne énigme (Vigilance, Révélation, dalles, bloc, dôme).")]
        public bool memoryGame = true;
        /// <summary>Le jeu de mémoire (null dans l'ancienne version).</summary>
        public GuardianMemory Memory { get; private set; }

        public Stage State { get; private set; } = Stage.Hidden;
        public event Action Found, Revealed, Unlocked, Seated;
        public int[] Combination { get; private set; } = new int[0];
        public int Refusals { get; private set; }
        public bool DialsRight { get { foreach (var d in dials) if (!d || !d.IsRight) return false; return dials.Length > 0; } }

        readonly List<Material> owned = new List<Material>();
        readonly List<GameObject> foundOnly = new List<GameObject>(), revealedOnly = new List<GameObject>();
        readonly List<TextMeshPro> cards = new List<TextMeshPro>();
        Renderer blockRenderer;
        GameObject cover;
        TextMeshPro padlock;
        LineRenderer flow;
        Vector3 blockStart, blockEnd;
        float stageAt, shakeUntil, nextDust;
        bool built;

        void OnEnable()
        {
            Registry<IHiddenPath>.Add(this);
            Registry<IRevealable>.Add(this);
            Registry<IForceInteractable>.Add(this);
        }

        void OnDisable()
        {
            Registry<IHiddenPath>.Remove(this);
            Registry<IRevealable>.Remove(this);
            Registry<IForceInteractable>.Remove(this);
        }

        void Start()
        {
            Build();
            if (memoryGame) { StartMemory(); return; }
            Shuffle();
        }

        /// <summary>
        /// Jeu de mémoire : le bloc, la rainure et l'encoche de l'ancienne énigme disparaissent (on ne réveille plus le géant à la
        /// Force : c'est la mémoire de l'équipe qui le réveille, apaisé) ; les quatre dalles deviennent les pierres des signes.
        /// </summary>
        void StartMemory()
        {
            if (block) block.gameObject.SetActive(false);
            if (cover) cover.SetActive(false);
            if (Memory) return;
            Memory = gameObject.AddComponent<GuardianMemory>();
            Memory.stones = dials;
            Memory.display = display;
            Memory.giant = giant;
            Memory.seed = seed;
        }

        /// <summary>Combinaison des quatre symboles (tous différents), aucune dalle juste au départ.</summary>
        void Shuffle()
        {
            var random = seed >= 0 ? new System.Random(seed) : new System.Random(Environment.TickCount);
            int n = dials.Length;
            var order = new List<int> { 0, 1, 2, 3 };
            for (int i = order.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            Combination = new int[n];
            for (int i = 0; i < n; i++)
            {
                Combination[i] = order[i % order.Count];
                dials[i].SetCombination((Combination[i] + 1 + random.Next(RuneDial.Symbols.Length - 1)) % RuneDial.Symbols.Length, Combination[i]);
            }
        }

        // ------------------------------------------------------------------ Caléa : IHiddenPath

        public bool IsDormantNear(Vector3 position, float range)
        {
            if (memoryGame || State != Stage.Hidden) return false;
            if (block && Vector3.Distance(block.transform.position, position) < range) return true;
            foreach (var d in dials) if (d && Vector3.Distance(d.transform.position, position) < range) return true;
            return false;
        }

        public void Awaken(float duration, ChameleonCharacter by) => Find();

        public void Find()
        {
            if (State != Stage.Hidden) return;
            Enter(Stage.Found);
            foreach (var d in dials) if (d) d.Wake();
            foreach (var g in foundOnly) g.SetActive(true);
            if (cover)
            {
                FxFactory.Burst(FxKind.Dust, cover.transform.position, Moss, 1.2f);
                cover.SetActive(false);
            }
            FxFactory.Pulse(block.transform.position, 1.6f, Blue);
            FxFactory.Pulse(socket.position, 1.6f, Blue);
            AudioManager.Play(Sfx.Reveal, block.transform.position);
            Found?.Invoke();
        }

        // ------------------------------------------------------------------ Caléane : IRevealable

        public Vector3 RevealPosition
        {
            get
            {
                Vector3 sum = Vector3.zero;
                foreach (var d in dials) if (d) sum += d.transform.position;
                return dials.Length > 0 ? sum / dials.Length + Vector3.up * 0.5f : transform.position;
            }
        }

        public bool IsRevealRelevant => !memoryGame && State == Stage.Found && isActiveAndEnabled;
        public int RevealPriority => 3;
        public void Reveal(float duration, ChameleonCharacter by) => ShowSymbols();

        public void ShowSymbols()
        {
            if (State != Stage.Found) return;
            Enter(Stage.Revealed);
            foreach (var d in dials) if (d) d.ShowTarget();
            foreach (var g in revealedOnly) g.SetActive(true);
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].text = PowerColors.Icon(RuneDial.Symbols[Combination[i]]);
                cards[i].color = Color.Lerp(PowerColors.Of(RuneDial.Symbols[Combination[i]]), Color.white, 0.15f);
            }
            FxFactory.Pulse(display.position, 2.5f, Violet);
            AudioManager.Play(Sfx.Reveal, display.position);
            Revealed?.Invoke();
        }

        // ------------------------------------------------------------------ Caléo : IForceInteractable

        public bool IsForceAvailable => !memoryGame && State >= Stage.Found && State <= Stage.Unlocked && block;
        public Vector3 ClosestPoint(Vector3 from) => block ? block.ClosestPoint(from) : transform.position;

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (State == Stage.Unlocked)
            {
                Enter(Stage.Sliding);
                AudioManager.Play(Sfx.LogRoll, block.transform.position);
                return true;
            }
            Refusals++;
            shakeUntil = Time.time + 0.35f;
            AudioManager.Play(Sfx.Wrong, block.transform.position);
            FxFactory.Burst(FxKind.Sparkle, block.transform.position + Vector3.up * 0.7f, Violet, 0.8f);
            string text = State == Stage.Found ? GameText.BlockSealed : GameText.BlockNeedsDials;
            CaleaGuide.Say("bloc-scelle-" + State, text, GuideKind.Tip, by, 8f);
            return false;
        }

        /// <summary>Reprise directe (fin de palier forcée) : bloc dans l'encoche, sans réveil.</summary>
        public void ForceSeat()
        {
            if (memoryGame)
            {
                if (!Memory) StartMemory();
                Memory.ForceSolve();
                return;
            }
            if (State == Stage.Hidden) Find();
            if (State == Stage.Found) ShowSymbols();
            foreach (var d in dials) if (d && !d.Locked) { d.SetCombination(d.Target, d.Target); d.Lock(); }
            block.transform.position = blockEnd + Vector3.down * SinkDepth;
            Enter(Stage.Seated);
        }

        void Enter(Stage s)
        {
            State = s;
            stageAt = Time.time;
        }

        void Update()
        {
            if (!built) return;
            float t = Time.time - stageAt;
            switch (State)
            {
                case Stage.Revealed:
                    if (DialsRight) Unlock();
                    break;
                case Stage.Sliding:
                    Slide(t);
                    break;
                case Stage.Seated:
                    Flow(t);
                    break;
            }
            Cards();
            BlockLook();
        }

        void Unlock()
        {
            Enter(Stage.Unlocked);
            foreach (var d in dials) d.Lock();
            padlock.text = UIIcon.LockOpen;
            padlock.color = Orange;
            FxFactory.Opened(block.transform.position, Orange);
            AudioManager.Play(Sfx.Success, block.transform.position);
            Unlocked?.Invoke();
        }

        void Slide(float t)
        {
            float u = Mathf.Clamp01(t / SlideTime), ease = 1f - Mathf.Pow(1f - u, 3f);
            block.transform.position = Vector3.Lerp(blockStart, blockEnd, ease);
            if (Time.time >= nextDust && u < 1f)
            {
                nextDust = Time.time + 0.16f;
                FxFactory.Burst(FxKind.Dust, block.transform.position - (blockEnd - blockStart).normalized * 0.5f, new Color(0.7f, 0.62f, 0.5f), 0.7f);
            }
            if (u < 1f) return;
            float s = Mathf.Clamp01((t - SlideTime) / SinkTime);
            block.transform.position = blockEnd + Vector3.down * (SinkDepth * s);
            if (s < 1f) return;
            Enter(Stage.Seated);
            AudioManager.Play(Sfx.Thud, blockEnd);
            AudioManager.Play(Sfx.Plate, blockEnd);
            GroupCamera.Shake(0.18f, 0.35f);
            FxFactory.Burst(FxKind.Dust, blockEnd, new Color(0.7f, 0.62f, 0.5f), 1.6f);
            if (flow) flow.gameObject.SetActive(true);
        }

        /// <summary>Coulée de lumière de l'encoche au cœur du gardien, puis réveil.</summary>
        void Flow(float t)
        {
            if (!flow || !flow.gameObject.activeSelf) return;
            Vector3 a = socket.position + Vector3.up * 0.1f, b = giant ? giant.Core.position : a + Vector3.up * 3f;
            float u = Mathf.Clamp01(t / FlowTime);
            for (int i = 0; i < flow.positionCount; i++)
            {
                float k = u * i / (flow.positionCount - 1f);
                flow.SetPosition(i, Vector3.Lerp(a, b, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.8f));
            }
            float fade = Mathf.Clamp01(2.5f - t);
            flow.startColor = new Color(Orange.r, Orange.g, Orange.b, 0.9f * fade);
            flow.endColor = new Color(1f, 0.2f, 0.1f, 0.9f * fade);
            if (u >= 1f && giant && giant.State == StoneGiant.Mood.Asleep)
            {
                giant.Wake();
                Seated?.Invoke();
            }
            if (fade <= 0f) flow.gameObject.SetActive(false);
        }

        void Cards()
        {
            if (!display) return;
            bool on = State >= Stage.Revealed && State < Stage.Seated;
            var cam = Camera.main;
            if (cam && on) display.rotation = Quaternion.LookRotation(display.position - cam.transform.position, Vector3.up);
            float t = Time.time - stageAt;
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i].transform.parent.gameObject;
                bool show = on && (State != Stage.Revealed || t >= i * ShowStep);
                if (card.activeSelf != show) card.SetActive(show);
                if (!show) continue;
                float pop = State == Stage.Revealed ? Mathf.Clamp01((t - i * ShowStep) / 0.3f) : 1f;
                card.transform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, pop);
                bool right = i < dials.Length && dials[i].IsRight;
                cards[i].outlineColor = right ? new Color32(255, 214, 90, 255) : new Color32(30, 20, 45, 255);
            }
        }

        void BlockLook()
        {
            if (!blockRenderer) return;
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            Color glow = State == Stage.Found ? Blue * 0.25f : State == Stage.Revealed ? Violet * 0.25f
                : State == Stage.Unlocked ? Orange * (0.35f + 0.45f * beat) : Color.black;
            MaterialLibrary.SetEmission(blockRenderer, glow);
            if (Time.time < shakeUntil)
                blockRenderer.transform.localPosition = block.center + new Vector3(Mathf.Sin(Time.time * 60f) * 0.05f, 0f, 0f);
            else blockRenderer.transform.localPosition = block.center;
        }

        // ------------------------------------------------------------------ fabrication (au lancement)

        void Build()
        {
            if (built || !block || !socket) return;
            built = true;
            blockStart = block.transform.position;
            blockEnd = new Vector3(socket.position.x, blockStart.y, socket.position.z);
            Vector3 size = block.size;
            var stone = Own(new Material(MaterialLibrary.Lit(Stone, 0.12f)));
            var moss = Own(new Material(MaterialLibrary.Lit(Moss, 0.05f)));
            var dark = Own(new Material(MaterialLibrary.Lit(Dark, 0f)));
            blockRenderer = Piece(PrimitiveType.Cube, "Bloc_Taille", block.transform, block.center, size * 0.98f, stone, true);
            Piece(PrimitiveType.Sphere, "Mousse", block.transform, block.center + Vector3.up * size.y * 0.45f, new Vector3(size.x * 0.9f, 0.25f, size.z * 0.85f), moss, true);
            Vector3 away = ViewAway();
            var lying = Quaternion.LookRotation(Vector3.down, away);
            padlock = Text("Cadenas", block.transform, UITheme.IconFont, 6f, block.transform.position + Vector3.up * (block.center.y + size.y * 0.62f), lying);
            padlock.text = UIIcon.Lock;
            padlock.color = Violet;
            revealedOnly.Add(padlock.gameObject);
            foundOnly.Add(Outline(block.transform.position, 1f, Blue));

            // rainure fissurée, du bloc à l'encoche
            Vector3 a = Ground(blockStart), b = Ground(blockEnd), dir = b - a;
            float length = new Vector3(dir.x, 0f, dir.z).magnitude;
            var rot = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z).normalized);
            foundOnly.Add(Piece(PrimitiveType.Cube, "Rainure", transform, (a + b) * 0.5f + Vector3.up * 0.015f, new Vector3(0.55f, 0.03f, length), dark, false, rot).gameObject);
            var crack = Own(Glow(Blue, 1.4f));
            foreach (float side in new[] { -0.3f, 0.3f })
                foundOnly.Add(Piece(PrimitiveType.Cube, "Fissure", transform, (a + b) * 0.5f + rot * new Vector3(side, 0.03f, 0f), new Vector3(0.05f, 0.03f, length), crack, false, rot).gameObject);
            for (float d = 1.1f; d < length - 0.6f; d += 0.9f)
            {
                var chevron = Text("Chevron", transform, UITheme.IconFont, 4.5f, a + rot * new Vector3(0f, 0.05f, d), lying);
                chevron.text = UIIcon.CaretRight;
                chevron.color = Violet;
                revealedOnly.Add(chevron.gameObject);
            }

            // encoche : cadre de pierre et fond sombre, sous une dalle moussue
            Vector3 s = Ground(socket.position);
            float half = Mathf.Max(size.x, size.z) * 0.62f;
            foundOnly.Add(Piece(PrimitiveType.Cube, "Fond", transform, s + Vector3.up * 0.01f, new Vector3(half * 2f, 0.02f, half * 2f), dark, false).gameObject);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, 90f * i, 0f);
                foundOnly.Add(Piece(PrimitiveType.Cube, "Cadre", transform, s + q * new Vector3(0f, 0.06f, half), new Vector3(half * 2.2f, 0.12f, 0.16f), stone, false, q).gameObject);
            }
            foundOnly.Add(Outline(s, half * 1.6f, Blue));
            var socketSign = Text("Symbole_Encoche", transform, UITheme.IconFont, 6f, s + Vector3.up * 0.04f, lying);
            socketSign.text = UIIcon.Target;
            socketSign.color = Violet;
            revealedOnly.Add(socketSign.gameObject);
            cover = Piece(PrimitiveType.Cylinder, "Dalle_Moussue", transform, s + Vector3.up * 0.02f, new Vector3(half * 2.3f, 0.04f, half * 2.3f), moss, false).gameObject;

            // combinaison au-dessus du gardien
            if (display)
                for (int i = 0; i < dials.Length; i++)
                {
                    var card = new GameObject("Symbole_" + (i + 1)).transform;
                    card.SetParent(display, false);
                    card.localPosition = new Vector3((i - (dials.Length - 1) * 0.5f) * GlyphGap, 0f, 0f);
                    var halo = Piece(PrimitiveType.Quad, "Halo", card, card.position, Vector3.one * 1.05f, Own(Halo()), false, display.rotation);
                    halo.transform.localPosition = new Vector3(0f, 0f, 0.02f);
                    halo.transform.localRotation = Quaternion.identity;
                    var glyph = Text("Pictogramme", card, UITheme.IconFont, 8f, card.position, display.rotation);
                    glyph.transform.localRotation = Quaternion.identity;
                    var rank = Text("Rang", card, UITheme.DisplayFont, 3.6f, card.position, display.rotation);
                    rank.transform.localPosition = new Vector3(0f, -0.78f, 0f);
                    rank.transform.localRotation = Quaternion.identity;
                    rank.text = (i + 1).ToString();
                    cards.Add(glyph);
                    card.gameObject.SetActive(false);
                }

            var flowGo = new GameObject("Coulee_De_Lumiere", typeof(LineRenderer));
            flowGo.transform.SetParent(transform, false);
            flow = flowGo.GetComponent<LineRenderer>();
            flow.positionCount = 16;
            flow.useWorldSpace = true;
            flow.widthMultiplier = 0.22f;
            flow.sharedMaterial = MaterialLibrary.Particle(true);
            flow.shadowCastingMode = ShadowCastingMode.Off;
            flowGo.SetActive(false);
            foreach (var g in foundOnly) g.SetActive(false);
            foreach (var g in revealedOnly) g.SetActive(false);
        }

        static Vector3 Ground(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, 1 << Layers.Ground, QueryTriggerInteraction.Ignore) ? hit.point : new Vector3(p.x, p.y - 0.5f, p.z);

        static Vector3 ViewAway()
        {
            Vector3 v = GroupCamera.Main ? -GroupCamera.Main.offset : Camera.main ? Camera.main.transform.forward : Vector3.left;
            v.y = 0f;
            return v.sqrMagnitude < 0.01f ? Vector3.left : v.normalized;
        }

        Material Own(Material m)
        {
            owned.Add(m);
            return m;
        }

        static Material Glow(Color c, float strength)
        {
            var m = new Material(MaterialLibrary.Lit(c * 0.4f, 0.5f));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * strength);
            return m;
        }

        static Material Halo()
        {
            var m = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(m, false);
            m.SetTexture("_BaseMap", MaterialLibrary.SoftDot);
            m.color = new Color(0.16f, 0.08f, 0.26f, 0.85f);
            return m;
        }

        GameObject Outline(Vector3 at, float radius, Color c)
        {
            var go = new GameObject("Contour", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, true);
            go.transform.position = Ground(at) + Vector3.up * 0.04f;
            go.transform.localScale = Vector3.one * radius;
            go.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.88f, 1f, 48);
            var m = Own(new Material(MaterialLibrary.Unlit(Color.white)));
            MaterialLibrary.MakeTransparent(m, false);
            m.color = new Color(c.r, c.g, c.b, 0.8f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        Renderer Piece(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 scale, Material mat, bool local, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, local);
            if (local) { go.transform.localPosition = at; go.transform.localRotation = rot ?? Quaternion.identity; }
            else go.transform.SetPositionAndRotation(at, rot ?? Quaternion.identity);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = type == PrimitiveType.Cube && local ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        static TextMeshPro Text(string name, Transform parent, TMP_FontAsset font, float fontSize, Vector3 at, Quaternion rot)
        {
            var go = new GameObject(name, typeof(TextMeshPro));
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, rot);
            var t = go.GetComponent<TextMeshPro>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(1.6f, 1.6f);
            t.outlineWidth = 0.22f;
            t.outlineColor = new Color32(30, 20, 45, 255);
            t.color = Color.white;
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        void OnDestroy()
        {
            foreach (var m in owned) if (m) Destroy(m);
        }
    }
}
