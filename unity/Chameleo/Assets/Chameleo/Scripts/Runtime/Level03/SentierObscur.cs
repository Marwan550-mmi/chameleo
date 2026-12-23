using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier « Le sentier obscur » (grottes de cristal, reprise Blender) : un sentier de 2,6 m de large, dans le noir, au-dessus du
    /// vide. Les lumières-guides dorment : seule la Vigilance de Caléa les éveille, en une vague qui court le long du bon chemin, pour
    /// quelques secondes. Des aiguilles se décrochent de la voûte entre les coudes : Caléa montre où et quand, le dôme de Caléon laisse
    /// passer sans attendre. Elle avance donc avec ses frères et rallume la suite. Les bots suivent en file et attendent le bon moment.
    /// </summary>
    public class SentierObscur : PuzzleZone, IHiddenPath, IPowerRelay
    {
        static readonly CharacterId[] Relay = { CharacterId.Calea, CharacterId.Caleon };
        public CharacterId[] RelaySteps => Relay;
        /// <summary>Fait tant que le chemin est éveillé (il se rendort) et tant que le dôme tient : les pastilles battent de nouveau ensuite.</summary>
        public int RelayDone => IsComplete ? 2 : !IsLit ? 0 : ShieldPool.LiveCount > 0 ? 2 : 1;
        [Tooltip("Aiguilles de la voûte, entre les coudes")] public CaveHazard[] needles = new CaveHazard[0];
        /// <summary>Tant que personne n'a éveillé le chemin, une Caléa bot laisse les joueurs comprendre.</summary>
        public override bool HoldsVigilance => Awakenings == 0 && !CavePace.BotsMaySolve;

        bool HumanAhead()
        {
            foreach (var c in ChameleonCharacter.All) if (c && c.IsHuman && c.Feet.z > route[1].position.z) return true;
            return false;
        }

        const float Reached = 1.3f, LightEvery = 1.6f, WaveSpeed = 14f, ExtraTime = 5f, FadeTime = 2f, LightSize = 0.2f;
        public Transform[] route = new Transform[0];
        readonly Dictionary<ChameleonCharacter, int> progress = new Dictionary<ChameleonCharacter, int>();

        class Guide { public Transform t; public Renderer r; public Vector3 at; public float onAt, offAt; }
        readonly List<Guide> guides = new List<Guide>();
        readonly List<(Renderer r, Color day, Color glow)> decor = new List<(Renderer, Color, Color)>();     // cristaux-guides du décor : ils dorment aussi
        const float DecorReach = 7f, Asleep = 0.06f;
        float shownLight = -1f;
        Color blue = Color.cyan;
        float litUntil = -1f;

        public bool IsLit => Time.time < litUntil;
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
            float want = IsComplete ? 1f : Mathf.Clamp01((litUntil - Time.time) / FadeTime);
            float k = shownLight < 0f ? want : Mathf.MoveTowards(shownLight, want, Time.deltaTime * 1.5f);
            if (Mathf.Approximately(k, shownLight)) return;
            shownLight = k;
            float level = Mathf.Lerp(Asleep, 1f, k);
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
            guides.Add(new Guide { t = go.transform, r = r, at = at + Vector3.up * 0.12f, onAt = float.MaxValue, offAt = -1f });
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
            Awakenings++;
            litUntil = Time.time + duration + ExtraTime;
            foreach (var g in guides)
            {
                g.onAt = Time.time + Vector3.Distance(g.at, by.Feet) / WaveSpeed;
                g.offAt = litUntil;
            }
            AudioManager.Play(Sfx.Reveal, by.Center);
        }

        protected override void Update()
        {
            base.Update();
            LightDecor();
            foreach (var g in guides)
            {
                float k = Mathf.Min(Mathf.Clamp01((Time.time - g.onAt) / 0.35f), Mathf.Clamp01((g.offAt - Time.time) / FadeTime));
                bool on = k > 0.01f;
                if (g.r.enabled != on) g.r.enabled = on;
                if (!on) continue;
                g.t.position = g.at + Vector3.up * (0.05f * Mathf.Sin(Time.time * 3f + g.at.z));
                g.t.localScale = Vector3.one * (LightSize * k * (1f + 0.15f * Mathf.Sin(Time.time * 5f + g.at.x)));
            }
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || route.Length == 0) return DefaultOrder(bot);
            progress.TryGetValue(bot, out int i);
            // reprise après une chute : on repart du point du sentier le plus proche derrière soi
            if (i > 0 && bot.Feet.z < route[i - 1].position.z - 3f) i = 0;
            Vector3 d = route[i].position - bot.Feet;
            d.y = 0f;
            if (i < route.Length - 1 && d.magnitude < Reached) i++;
            progress[bot] = i;
            if (i <= 1 && HoldsVigilance && !HumanAhead())
                return BotOrder.Stay(route[0].position - Vector3.forward * 1.5f + Formation(bot), route[1].position, "attend la Vigilance de Caléa");
            if (CaveHazard.MustWait(bot, route[i].position, needles)) return BotOrder.Stay(bot.Feet, route[i].position, "laisse tomber l'aiguille");
            return BotOrder.MoveTo(route[i].position, 0.5f, direct: i > 0, note: "suit les lumières-guides");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (IsLit && c.Id == CharacterId.Caleon) return "Caléon : ton dôme arrête les aiguilles de la voûte.";
            return IsLit ? "Suivez les lumières ; passez juste après la chute d'une aiguille." : "Le chemin dort dans le noir : Caléa peut l'éveiller.";
        }
    }
}
