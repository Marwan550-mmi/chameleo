using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Porte aux symboles. Quatre plaques gravées (feuille, goutte, soleil, lune) devant une porte de pierre : trois d'entre elles,
    /// dans un ordre précis, l'ouvrent. L'ordre est gravé sur la porte de façon invisible : la Révélation de Caléane le fait apparaître
    /// quelques secondes (IRevealable). Elle ne marche sur aucune plaque à la place des joueurs : à eux de retenir l'ordre et d'y aller.
    /// Une des plaques de l'ordre est prise dans une cage de cristal que seule la Force de Caléo brise.
    /// Mauvaise plaque : grondement, tout s'éteint, on recommence (aucun dégât).
    /// </summary>
    public class SymbolDoor : MonoBehaviour, IRevealable
    {
        public const int Symbols = 4, Steps = 3;
        public static readonly string[] SymbolNames = { "feuille", "goutte", "soleil", "lune" };

        [Tooltip("Une plaque par symbole, dans l'ordre feuille, goutte, soleil, lune")] public PressurePlate[] plates = new PressurePlate[Symbols];
        [Tooltip("Anneau lumineux de chaque plaque (allumé une fois validée)")] public Renderer[] plateRings = new Renderer[Symbols];
        [Tooltip("Glyphes de la porte : emplacement × symbole (Steps × Symbols), un seul visible par emplacement")] public Renderer[] glyphs = new Renderer[Steps * Symbols];
        public Color[] symbolColors = new Color[Symbols];
        public int[] sequence = { 2, 0, 1 };
        [Tooltip("Tirer un nouvel ordre à chaque partie (il contient toujours la plaque en cage)")] public bool randomize = true;
        [Tooltip("Plaque prise dans la cage de cristal (-1 : aucune)")] public int cagedPlate = -1;
        public Transform panel;
        public Collider panelCollider;
        public NavMeshObstacle obstacle;
        public float openDrop = 4.2f, openTime = 1.8f, revealStagger = 0.45f;

        int progress;
        float revealedAt = -99f, revealedUntil, lockedUntil, openT;
        Vector3 panelRest;
        MaterialPropertyBlock block;

        public bool IsOpen { get; private set; }
        public int Progress => progress;
        public int Mistakes { get; private set; }
        public int RevealCount { get; private set; }
        /// <summary>L'ordre a été révélé au moins une fois (les bots n'agissent qu'à partir de là, comme les joueurs).</summary>
        public bool KnowsSequence => RevealCount > 0;
        public bool IsRevealed => Time.time < revealedUntil;
        public bool IsLocked => Time.time < lockedUntil;
        public PressurePlate NextPlate => IsOpen ? null : plates[sequence[progress]];
        public int NextSymbol => IsOpen ? -1 : sequence[progress];

        public Vector3 RevealPosition => transform.position + Vector3.up * 2f;
        public bool IsRevealRelevant => !IsOpen && !IsRevealed;
        public int RevealPriority => 10;

        void OnEnable() => Registry<IRevealable>.Add(this);
        void OnDisable() => Registry<IRevealable>.Remove(this);

        void Start()
        {
            if (panel) panelRest = panel.localPosition;
            if (randomize) sequence = DrawSequence(cagedPlate);
            for (int i = 0; i < plates.Length; i++)
            {
                if (!plates[i]) continue;
                int index = i;
                plates[i].Pressed += c => OnPressed(index);
            }
            Paint();
        }

        /// <summary>Trois symboles distincts parmi quatre, dont la plaque en cage (jamais en premier : on la découvre en chemin).</summary>
        public static int[] DrawSequence(int caged)
        {
            var pool = new System.Collections.Generic.List<int> { 0, 1, 2, 3 };
            var seq = new int[Steps];
            for (int i = 0; i < Steps; i++)
            {
                int k = Random.Range(0, pool.Count);
                seq[i] = pool[k];
                pool.RemoveAt(k);
            }
            if (caged < 0 || System.Array.IndexOf(seq, caged) > 0) return seq;
            int slot = Random.Range(1, Steps);
            if (seq[0] == caged) { seq[0] = seq[slot]; seq[slot] = caged; }
            else seq[slot] = caged;
            return seq;
        }

        void OnPressed(int symbol)
        {
            if (IsOpen || IsLocked) return;
            for (int i = 0; i < progress; i++) if (sequence[i] == symbol) return;      // plaque déjà validée : rien ne change
            if (symbol != sequence[progress]) { Wrong(); return; }
            progress++;
            AudioManager.Play(Sfx.Ring, plates[symbol].transform.position);
            FxFactory.Burst(FxKind.Sparkle, plates[symbol].transform.position + Vector3.up * 0.3f, symbolColors[symbol], 1.2f);
            if (progress >= Steps) Open();
        }

        void Wrong()
        {
            Mistakes++;
            progress = 0;
            lockedUntil = Time.time + 1.4f;
            AudioManager.Play(Sfx.Wrong, transform.position);
            FxFactory.Burst(FxKind.Dust, transform.position + Vector3.up * 0.5f, new Color(0.6f, 0.55f, 0.5f), 1.2f);
            GroupCamera.Shake(0.06f, 0.3f);
        }

        void Open()
        {
            IsOpen = true;
            AudioManager.Play(Sfx.Rumble, transform.position);
            GroupCamera.Shake(0.12f, 1.2f);
            if (obstacle) obstacle.enabled = false;
        }

        /// <summary>Ouvre la porte sans jouer (reprise à un point de contrôle, tests).</summary>
        public void ForceOpen()
        {
            progress = Steps;
            if (!IsOpen) Open();
        }

        void Update()
        {
            if (IsOpen && openT < 1f)
            {
                openT = Mathf.Min(1f, openT + Time.deltaTime / openTime);
                if (panel) panel.localPosition = panelRest + Vector3.down * (Mathf.SmoothStep(0f, 1f, openT) * openDrop);
                if (openT >= 1f && panelCollider) panelCollider.enabled = false;
            }
            Paint();
        }

        void Paint()
        {
            block ??= new MaterialPropertyBlock();
            for (int step = 0; step < Steps; step++)
            {
                bool shown = step < progress || (IsRevealed && Time.time - revealedAt >= step * revealStagger);
                for (int s = 0; s < Symbols; s++)
                {
                    var r = glyphs[step * Symbols + s];
                    if (!r) continue;
                    r.enabled = shown && sequence[step] == s;
                    if (r.enabled) Tint(r, symbolColors[s] * (step < progress ? 1.6f : 1.1f + 0.3f * Mathf.Sin(Time.time * 6f)));
                }
            }
            for (int s = 0; s < plateRings.Length; s++)
            {
                var ring = plateRings[s];
                if (!ring) continue;
                int at = System.Array.IndexOf(sequence, s);
                bool done = at >= 0 && at < progress;
                Color c = IsLocked ? new Color(1f, 0.25f, 0.2f) : done ? symbolColors[s] * 1.8f : symbolColors[s] * 0.35f;
                Tint(ring, c);
            }
        }

        void Tint(Renderer r, Color c)
        {
            c.a = 1f;
            block.SetColor("_BaseColor", c);
            block.SetColor("_EmissionColor", c * 0.9f);
            r.SetPropertyBlock(block);
        }

        public void Reveal(float duration, ChameleonCharacter by)
        {
            revealedAt = Time.time;
            revealedUntil = Time.time + Mathf.Max(duration, Steps * revealStagger + 4f);
            RevealCount++;
        }
    }
}
