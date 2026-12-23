using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level03
{
    /// <summary>
    /// Trou volcanique du pont (palier 6). Toujours le même ordre : il vibre et gronde, il crache des cailloux, puis il s'éteint. Éteint, il
    /// est noir et fume un peu : on passe. Il suffit de regarder et d'attendre ; la Vigilance de Caléa montre le coup d'avance et le dôme de
    /// Caléon arrête les cailloux, sans être obligatoires.
    /// </summary>
    public class CaveHazard : MonoBehaviour, IDanger, ISelfAnnounced
    {
        public enum Phase { Out, Warning, Erupting }
        public const float WarningTime = 1.7f, SpitTime = 1.2f, EruptTime = SpitTime + RockBurst.LongestLife, OutTime = 8f, Period = WarningTime + EruptTime + OutTime;
        const float HitHeight = 3f, HoldMargin = 0.55f, Knock = 5f, Shake = 0.045f, DustEvery = 0.3f, SmokeEvery = 0.45f, SmokeTime = 2.4f, ForeseenLead = 2f;
        static readonly Color Danger = new Color(1f, 0.12f, 0.18f), Dust = new Color(0.5f, 0.44f, 0.42f, 0.7f), Smoke = new Color(0.68f, 0.66f, 0.72f, 0.5f),
                              Lava = new Color(1f, 0.3f, 0.07f), DeadHole = new Color(0.035f, 0.03f, 0.04f);

        [Tooltip("Il ne menace que pendant ce palier")] public PuzzleZone zone;
        [Tooltip("Cercle où les cailloux retombent : c'est exactement la zone touchée")] public float radius = 1.35f;
        [Tooltip("Secondes entre la mise en place du pont et le premier grondement")] public float delay;
        [Tooltip("Le trou et ses pierres (modèle Blender)")] public Transform vent;

        readonly HashSet<ChameleonCharacter> struck = new HashSet<ChameleonCharacter>();
        readonly List<Material> hole = new List<Material>();
        RockBurst rocks;
        Transform mark;
        Material markMaterial;
        Vector3 ventRest;
        Quaternion ventTurn;
        float armedAt = -1f, revealedUntil = -1f, nextPuff, heat, outSince = -99f;
        Phase shown = Phase.Out;

        /// <summary>Faux tant que le pont est au fond de l'abîme ; le rythme commence quand il est en place.</summary>
        public bool Armed
        {
            get => armedAt >= 0f;
            set { if (value != Armed) armedAt = value ? Time.time : -1f; }
        }
        public bool Live => Armed && zone && zone.IsStarted && !zone.IsComplete;
        float Clock => Time.time - armedAt - delay;
        float Cycle => Mathf.Repeat(Clock, Period);
        public Phase Now => !Live || Clock < 0f ? Phase.Out : Cycle < WarningTime ? Phase.Warning : Cycle < WarningTime + EruptTime ? Phase.Erupting : Phase.Out;
        /// <summary>Temps avant que l'endroit soit dangereux.</summary>
        public float TimeToStrike => !Live ? 99f : Now == Phase.Erupting ? 0f : Clock < 0f ? WarningTime - Clock : Now == Phase.Warning ? WarningTime - Cycle : Period - Cycle + WarningTime;
        /// <summary>Il va bientôt gronder : c'est ce que la Vigilance fait gagner.</summary>
        bool Soon => TimeToStrike < WarningTime + ForeseenLead;
        public int RocksInAir => rocks ? rocks.Visible : 0;
        public int Hits { get; private set; }
        public int Blocked { get; private set; }

        public Vector3 DangerPosition => transform.position + Vector3.up * 0.2f;
        public bool IsDangerActive => isActiveAndEnabled && Live && (Now != Phase.Out || Soon);          // éteint : on passe
        public string DangerLabel => "Trou volcanique";
        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);
        public void Anticipate(float duration, ChameleonCharacter by) => revealedUntil = Time.time + duration + 2f;

        public bool Threatens(Vector3 position, float horizon) =>
            Live && TimeToStrike < horizon && Mathf.Abs(position.y - transform.position.y) < HitHeight && Flat(position - transform.position) < radius + 0.4f;

        void Start()
        {
            rocks = new GameObject("Cailloux").AddComponent<RockBurst>();
            rocks.transform.SetParent(transform, false);
            rocks.transform.localPosition = Vector3.up * 0.05f;
            var go = new GameObject("Cercle", typeof(MeshFilter), typeof(MeshRenderer));
            mark = go.transform;
            mark.SetParent(transform, false);
            mark.localPosition = Vector3.up * 0.06f;
            mark.localScale = Vector3.one * radius;
            go.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.9f, 1f, 48);
            markMaterial = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(markMaterial, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = markMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            if (!vent) return;
            ventRest = vent.localPosition;
            ventTurn = vent.localRotation;
            foreach (var part in vent.GetComponentsInChildren<Renderer>())
            {
                var all = part.materials;                                   // copies : chaque trou s'allume et s'éteint seul
                foreach (var m in all) if (m.name.StartsWith("M_Lumi_Braise")) hole.Add(m);
            }
            Heat(0f);
        }

        void OnDestroy()
        {
            if (markMaterial) Destroy(markMaterial);
            foreach (var m in hole) if (m) Destroy(m);
        }

        void Heat(float k)
        {
            heat = k;
            foreach (var m in hole)
            {
                m.SetColor("_BaseColor", Color.Lerp(DeadHole, Lava * 0.8f, k));
                m.SetColor("_EmissionColor", Lava * (0.7f * k));
            }
        }

        void Update()
        {
            var now = Now;
            if (now != shown) Enter(now);
            // l'extinction est nette : le trou devient noir en une demi-seconde
            float want = now == Phase.Erupting ? 1f : now == Phase.Warning ? 0.45f : 0f;
            if (!Mathf.Approximately(heat, want)) Heat(Mathf.MoveTowards(heat, want, Time.deltaTime * (now == Phase.Out ? 5f : 3f)));
            Tremble(now == Phase.Warning ? 1f : now == Phase.Erupting ? 0.5f : 0f);
            Circle(now);
            if (Time.time >= nextPuff)
            {
                if (now == Phase.Warning) { nextPuff = Time.time + DustEvery; FxFactory.Burst(FxKind.Dust, transform.position + Vector3.up * 0.15f, Dust, 0.45f); }
                else if (now == Phase.Out && Time.time - outSince < SmokeTime) { nextPuff = Time.time + SmokeEvery; FxFactory.Burst(FxKind.Dust, transform.position + Vector3.up * 0.7f, Smoke, 0.5f); }
            }
            if (now == Phase.Erupting) Strike();
        }

        void Enter(Phase now)
        {
            if (shown == Phase.Erupting) { outSince = Time.time; AudioManager.Play(Sfx.Hiss, transform.position, 0.5f); }
            shown = now;
            nextPuff = 0f;
            if (now == Phase.Warning) AudioManager.Play(Sfx.Rumble, transform.position, 0.8f);
            if (now != Phase.Erupting) return;
            struck.Clear();
            rocks.Erupt(SpitTime, radius);
            AudioManager.Play(Sfx.Launch, transform.position, 0.8f);
            GroupCamera.Shake(0.05f, 0.3f);
        }

        void Tremble(float k)
        {
            if (!vent) return;
            float t = Time.time * 47f;
            vent.localPosition = ventRest + new Vector3(Mathf.Sin(t), Mathf.Abs(Mathf.Sin(t * 1.3f)) * 1.4f, Mathf.Cos(t * 0.9f)) * (Shake * k);
            vent.localRotation = ventTurn * Quaternion.Euler(0f, 3.5f * k * Mathf.Sin(t * 0.7f), 0f);
        }

        /// <summary>Rouge : n'y restez pas. Bleu : Caléa sait, un peu avant tout le monde, qu'il va gronder. Éteint : aucun cercle.</summary>
        void Circle(Phase now)
        {
            bool danger = now != Phase.Out, foreseen = Live && !danger && Soon && Time.time < revealedUntil;
            if (mark.gameObject.activeSelf != (danger || foreseen)) mark.gameObject.SetActive(danger || foreseen);
            if (!danger && !foreseen) return;
            Color c = danger ? Danger : Level01.PowerColors.Bleu;
            markMaterial.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.75f + 0.25f * Mathf.Sin(Time.time * (danger ? 14f : 5f))));
        }

        void Strike()
        {
            if (rocks.Visible == 0) return;                                        // seulement pendant que des cailloux volent
            foreach (var c in ChameleonCharacter.All.ToArray())
            {
                if (!c || c.IsRespawning || struck.Contains(c)) continue;
                Vector3 d = c.Feet - transform.position;
                if (Flat(d) > radius || Mathf.Abs(d.y) > HitHeight) continue;
                struck.Add(c);
                // repoussé dans l'axe du pont, jamais par-dessus bord
                Vector3 origin = c.transform.position - Vector3.forward * (d.z > 0f ? 1f : -1f);
                if (c.ReceiveHit(new HitInfo { origin = origin, source = "cailloux", knockback = Knock })) Hits++; else Blocked++;
            }
        }

        // ------------------------------------------------------------------ bots

        /// <summary>
        /// Un bot attend devant un trou qu'il n'a pas le temps de franchir (sauf sous le dôme, s'il dure assez) : comme un joueur prudent, il
        /// passe une fois le trou éteint. Celui qui est déjà dedans continue.
        /// </summary>
        public static bool MustWait(ChameleonCharacter bot, Vector3 next, CaveHazard[] hazards)
        {
            if (hazards == null) return false;
            foreach (var h in hazards)
            {
                if (!h || !h.Live) continue;
                if (Flat(bot.Feet - h.transform.position) < h.radius + 0.25f) continue;         // dedans : sortir, pas s'arrêter
                Vector3 to = next - bot.Feet, d = h.transform.position - bot.Feet;
                to.y = d.y = 0f;
                float length = to.magnitude;
                if (length < 0.05f) continue;
                Vector3 dir = to / length;
                float along = Vector3.Dot(d, dir);
                if (along < 0f || along > length + h.radius || (d - dir * along).magnitude > h.radius + 0.35f) continue;
                if (along - h.radius > 1.2f) continue;                               // encore loin : on avance
                float cross = (along + h.radius) / Mathf.Max(1f, bot.Stats.walkSpeed) + HoldMargin;
                bool covered = bot.IsShielded && bot.Shield != null && bot.Shield.until - Time.time > cross;
                if (!covered && h.TimeToStrike < cross) return true;
            }
            return false;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
