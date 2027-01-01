using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 4 — Le sentier obscur : un sentier étroit, dans le noir, au-dessus du vide. La Vigilance de Caléa éveille ses lumières, en une
    /// vague qui court le long du bon chemin ; elles restent allumées, il n'y a plus qu'à les suivre. Les deux bords s'allument avec elles :
    /// on voit où le sentier s'arrête (vu le 25/12 : sentier et ravin du même bleu sombre).
    /// </summary>
    public class SentierObscur : PuzzleZone, IHiddenPath, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Calea };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => IsComplete || IsLit ? 1 : 0;
        /// <summary>Tant que personne n'a éveillé le chemin, une Caléa bot laisse les joueurs comprendre.</summary>
        public override bool HoldsVigilance => Awakenings == 0 && !CavePace.BotsMaySolve;

        bool HumanAhead()
        {
            foreach (var c in ChameleonCharacter.All) if (c && c.IsHuman && c.Feet.z > route[1].position.z) return true;
            return false;
        }

        const float Reached = 1.3f, LightEvery = 1.6f, WaveSpeed = 14f, LightSize = 0.2f;
        public Transform[] route = new Transform[0];
        /// <summary>Lumière posée sur le sentier (voir LumierePoseeBuilder) : invisible tant qu'il dort.</summary>
        public Renderer[] pathGlow = new Renderer[0];
        static readonly int Force = Shader.PropertyToID("_Force");
        MaterialPropertyBlock glowBlock;
        readonly Dictionary<ChameleonCharacter, int> progress = new Dictionary<ChameleonCharacter, int>();

        class Guide { public Transform t; public Renderer r; public Vector3 at; public float onAt; }
        readonly List<Guide> guides = new List<Guide>();
        readonly List<Guide> borders = new List<Guide>();
        const float BorderLong = 1.15f, BorderWide = 0.09f, BorderInset = 0.12f, WidestHalf = 2.2f;
        public int BordersShown { get { int n = 0; foreach (var b in borders) if (b.r.enabled) n++; return n; } }
        readonly List<(Renderer r, Color day, Color glow)> decor = new List<(Renderer, Color, Color)>();     // cristaux-guides du décor : ils dorment aussi
        const float DecorReach = 7f, Asleep = 0.06f;
        float shownLight = -1f;
        Color blue = Color.cyan;

        public bool IsLit => Awakenings > 0;
        public int Awakenings { get; private set; }

        void Start()
        {
            var roster = CharacterRoster.Load();
            if (roster) blue = roster.Get(CharacterId.Calea).color;
            for (int i = 0; i + 1 < route.Length; i++)
            {
                Vector3 a = route[i].position, b = route[i + 1].position;
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / LightEvery));
                for (int k = 0; k < n; k++) AddGuide(Vector3.Lerp(a, b, k / (float)n));
                for (int k = 0; k < n; k++) AddBorders(Vector3.Lerp(a, b, (k + 0.5f) / n), b - a);
            }
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var m = r.sharedMaterial;
                if (!m || !m.name.StartsWith("M_Lumiere_Guide") || !NearPath(r.bounds.center)) continue;
                decor.Add((r, m.GetColor("_BaseColor"), m.GetColor("_EmissionColor")));
            }
            Debug.Log($"SENTIER {guides.Count} lumières, {decor.Count} cristaux-guides endormis");
        }

        bool NearPath(Vector3 p)
        {
            foreach (var g in guides) { Vector3 d = g.at - p; d.y = 0f; if (d.sqrMagnitude < DecorReach * DecorReach) return true; }
            return false;
        }

        /// <summary>Les cristaux du décor s'allument et s'endorment avec le sentier (et restent allumés une fois le palier fini).</summary>
        void LightDecor()
        {
            float want = IsComplete || IsLit ? 1f : 0f;
            float k = shownLight < 0f ? want : Mathf.MoveTowards(shownLight, want, Time.deltaTime * 1.5f);
            if (Mathf.Approximately(k, shownLight)) return;
            shownLight = k;
            float level = Mathf.Lerp(Asleep, 1f, k);
            glowBlock ??= new MaterialPropertyBlock();
            foreach (var r in pathGlow)
            {
                if (!r) continue;
                r.enabled = k > 0f;
                glowBlock.SetFloat(Force, r.sharedMaterial.GetFloat(Force) * k);
                r.SetPropertyBlock(glowBlock);
            }
            foreach (var d in decor)
            {
                if (!d.r) continue;
                MaterialLibrary.SetColor(d.r, d.day * Mathf.Lerp(0.2f, 1f, k));
                MaterialLibrary.SetEmission(d.r, d.glow * level);
            }
        }

        void OnEnable() => Registry<IHiddenPath>.Add(this);
        void OnDisable() => Registry<IHiddenPath>.Remove(this);

        void AddGuide(Vector3 at)
        {
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) at = hit.point;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Lumiere_Guide_" + guides.Count;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, true);
            go.transform.localScale = Vector3.zero;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = MaterialLibrary.Lit(blue, 0.6f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MaterialLibrary.SetEmission(r, blue * 2.2f);
            r.enabled = false;
            guides.Add(new Guide { t = go.transform, r = r, at = at + Vector3.up * 0.12f, onAt = float.MaxValue });
        }

        /// <summary>Un trait posé de chaque côté, juste avant le vide ; aucun là où le sol continue (paliers, coudes).</summary>
        void AddBorders(Vector3 at, Vector3 along)
        {
            along.y = 0f;
            along.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, along);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 last = at;
                bool edge = false;
                for (float d = 0f; d <= WidestHalf && !edge; d += 0.05f)
                {
                    if (Ground(at + side * (s * d), out var p)) last = p; else edge = d > 0f;
                }
                if (!edge) continue;
                Vector3 spot = last - side * (s * BorderInset);
                if (!Ground(spot + along * (BorderLong * 0.5f), out var front) || !Ground(spot - along * (BorderLong * 0.5f), out var back)) continue;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Bord_Eclaire_" + borders.Count;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, true);
                go.transform.SetPositionAndRotation((front + back) * 0.5f + Vector3.up * 0.03f, Quaternion.LookRotation(front - back));
                go.transform.localScale = Vector3.zero;
                var r = go.GetComponent<Renderer>();
                if (borders.Count > 0) r.sharedMaterial = borders[0].r.sharedMaterial;   // une seule matière pour tous les bords : dessinés d'un coup
                else
                {
                    r.sharedMaterial = MaterialLibrary.Lit(blue, 0.6f);
                    MaterialLibrary.SetEmission(r, blue * 1.4f);
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.enabled = false;
                borders.Add(new Guide { t = go.transform, r = r, at = go.transform.position, onAt = float.MaxValue });
            }

            bool Ground(Vector3 p, out Vector3 on)
            {
                bool hit = Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var h, 2f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
                on = hit ? h.point : p;
                return hit;
            }
        }

        public bool IsDormantNear(Vector3 position, float range)
        {
            if (!IsStarted || IsComplete || IsLit) return false;
            foreach (var g in guides) if ((g.at - position).sqrMagnitude < range * range) return true;
            return false;
        }

        /// <summary>La vague de lumière part de Caléa et court le long du sentier.</summary>
        public void Awaken(float duration, ChameleonCharacter by)
        {
            if (Awakenings++ > 0) return;
            foreach (var g in guides)
                g.onAt = Time.time + Vector3.Distance(g.at, by.Feet) / WaveSpeed;
            foreach (var b in borders) b.onAt = Time.time + Vector3.Distance(b.at, by.Feet) / WaveSpeed;
            AudioManager.Play(Sfx.Reveal, by.Center);
        }

        protected override void Update()
        {
            base.Update();
            if (IsStarted && !IsComplete && !IsLit && Elapsed > CavePace.NeverStuck && ChameleonCharacter.All.Count > 0) Awaken(0f, ChameleonCharacter.All[0]);
            LightDecor();
            foreach (var b in borders)
            {
                float k = Mathf.Clamp01((Time.time - b.onAt) / 0.35f);
                bool on = k > 0.01f;
                if (b.r.enabled != on) b.r.enabled = on;
                if (on) b.t.localScale = new Vector3(BorderWide, 0.03f, BorderLong * k);
            }
            foreach (var g in guides)
            {
                float k = Mathf.Clamp01((Time.time - g.onAt) / 0.35f);
                bool on = k > 0.01f;
                if (g.r.enabled != on) g.r.enabled = on;
                if (!on) continue;
                g.t.position = g.at + Vector3.up * (0.05f * Mathf.Sin(Time.time * 3f + g.at.z));
                g.t.localScale = Vector3.one * (LightSize * k * (1f + 0.15f * Mathf.Sin(Time.time * 5f + g.at.x)));
            }
        }

        const float OffTrack = 0.9f;

        /// <summary>Écart au tronçon qui mène au point i.</summary>
        float OffSegment(Vector3 p, int i)
        {
            Vector3 a = route[i - 1].position, ab = route[i].position - a, ap = p - a;
            ab.y = ap.y = 0f;
            return (ap - ab * Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(0.01f, ab.sqrMagnitude))).magnitude;
        }

        /// <summary>Bout du tronçon le plus proche ; 0 si l'on n'est pas encore sur le sentier.</summary>
        int NearestSegment(Vector3 p)
        {
            int best = 0;
            float nearest = Flat(p - route[0].position);
            for (int k = 1; k < route.Length; k++)
            {
                float d = OffSegment(p, k);
                if (d < nearest - 0.01f) { nearest = d; best = k; }
            }
            return best;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || route.Length == 0) return DefaultOrder(bot);
            progress.TryGetValue(bot, out int i);
            // hors du tronçon suivi (reprise après une chute) : on repart du tronçon où l'on est, sinon on coupe le virage au-dessus du vide
            if (i > 0 && OffSegment(bot.Feet, i) > OffTrack) i = NearestSegment(bot.Feet);
            Vector3 d = route[i].position - bot.Feet;
            d.y = 0f;
            if (i < route.Length - 1 && d.magnitude < Reached) i++;
            progress[bot] = i;
            if (i <= 1 && HoldsVigilance && !HumanAhead())
                return BotOrder.Stay(route[0].position - Vector3.forward * 1.5f + Formation(bot), route[1].position, "attend la Vigilance de Caléa");
            return BotOrder.MoveTo(route[i].position, 0.5f, direct: i > 0, note: "suit les lumières-guides");
        }

        public override string HintFor(ChameleonCharacter c) => IsPastExit(c) ? null : "Caléa éclaire le chemin : suivez les lumières.";
    }
}
