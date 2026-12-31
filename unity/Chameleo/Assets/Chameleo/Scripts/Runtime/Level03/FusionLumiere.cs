using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level03
{
    /// <summary>
    /// Finale de la map 3 — Fusion de lumière. Chacun monte sur le socle de sa couleur : un rai part du socle vers le cœur. Les quatre rais
    /// réunis réveillent le cœur, et la couleur gagne la grotte en une vague qui rallume les cristaux éteints.
    /// </summary>
    public class FusionLumiere : Level02.RainbowFinale
    {
        [Tooltip("Dalle et cristal de chaque socle, dans l'ordre des caméléons")] public Renderer[] socleSlabs = new Renderer[0], socleCrystals = new Renderer[0];
        const float SleeperGlow = 0.25f;                                 // plus fort, l'orange virait au jaune et le violet au rose
        const float OnSocle = 1.7f, Patience = 60f, WaveSpeed = 9f, BeamWidth = 0.16f;
        class Beam { public Transform t; public Material m; public Color c; public float k; }
        class Sleeper { public Renderer r; public Color c; public float d, k; }
        readonly List<Beam> beams = new List<Beam>();
        readonly List<Sleeper> sleepers = new List<Sleeper>();
        readonly Dictionary<Renderer, Material[]> stones = new Dictionary<Renderer, Material[]>();
        const float HeartGlow = 0.42f, HeartPulse = 0.1f;
        readonly List<(Material m, Color c)> awake = new List<(Material, Color)>();
        float wave = -1f, beganAt = -1f;

        /// <summary>Nombre de rais allumés (socles occupés par leur caméléon).</summary>
        public int Lit { get; private set; }

        protected override void Start()
        {
            base.Start();
            foreach (var r in sourceRenderers) if (r) stones[r] = r.sharedMaterials;
            for (int i = 0; i < socles.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(go.GetComponent<Collider>());
                go.name = "Rai_" + (CharacterId)i;
                go.transform.SetParent(transform, true);
                Vector3 a = socles[i].position + Vector3.up * 0.5f, b = source.position + Vector3.up * 1.1f;
                go.transform.position = (a + b) * 0.5f;
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, b - a);
                go.transform.localScale = new Vector3(BeamWidth, (b - a).magnitude * 0.5f, BeamWidth);
                var m = new Material(MaterialLibrary.Unlit(Color.white));
                MaterialLibrary.MakeTransparent(m, true);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                go.SetActive(false);
                beams.Add(new Beam { t = go.transform, m = m, c = Level01.PowerColors.Of((CharacterId)i) });
            }
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var m = r.sharedMaterial;
                if (!m || !m.name.StartsWith("M_Cristal_Eteint_")) continue;
                Vector3 d = r.bounds.center - source.position;
                d.y = 0f;
                sleepers.Add(new Sleeper { r = r, d = d.magnitude, c = ColorOf(m.name) });
            }
        }

        static Color ColorOf(string material)
        {
            if (material.Contains("Orange")) return Level01.PowerColors.Orange;
            if (material.Contains("Bleu")) return Level01.PowerColors.Bleu;
            if (material.Contains("Vert")) return Level01.PowerColors.Vert;
            return Level01.PowerColors.Violet;
        }

        /// <summary>Le cœur s'éveille : son socle reste de pierre, tout le cristal s'illumine (il restait gris au milieu de la fête).</summary>
        void WakeHeart()
        {
            foreach (var kv in stones)
            {
                var mats = (Material[])kv.Value.Clone();
                for (int i = mats.Length > 1 ? 1 : 0; i < mats.Length; i++) mats[i] = Awaken(mats[i]);
                kv.Key.sharedMaterials = mats;
            }
        }

        /// <summary>Chaque côté du cœur prend la couleur du socle qu'il regarde : on voit les quatre lumières s'y rejoindre.</summary>
        Material Awaken(Material asleep)
        {
            var c = ColorOf(asleep ? asleep.name : "");
            var m = new Material(coloredMaterial) { name = "Coeur_Eveille" };
            m.SetColor("_BaseColor", c);
            m.EnableKeyword("_EMISSION");
            awake.Add((m, c));
            return m;
        }

        void OnDestroy() { foreach (var a in awake) if (a.m) Destroy(a.m); foreach (var b in beams) if (b.m) Destroy(b.m); }

        bool Standing(int i)
        {
            var c = ChameleonCharacter.Find((CharacterId)i);
            if (!c || c.IsRespawning) return false;
            Vector3 d = c.Feet - socles[i].position;
            d.y = 0f;
            return d.magnitude < OnSocle;
        }

        /// <summary>Chacun sur son socle ; passé un long moment réunis, la fête commence quand même.</summary>
        protected override bool MayStart
        {
            get
            {
                if (beganAt < 0f) beganAt = Time.time;
                return Lit >= ChameleonCharacter.All.Count || Time.time - beganAt > Patience;
            }
        }

        protected override void Update()
        {
            if (IsStarted) UpdateBeams();
            base.Update();
            if (!FinaleStarted || RainbowProgress <= 0f) return;
            if (wave < 0f) { wave = 0f; WakeHeart(); }
            foreach (var a in awake) a.m.SetColor("_EmissionColor", a.c * (HeartGlow + HeartPulse * Mathf.Sin(Time.time * 2.2f)));
            wave += Time.deltaTime * WaveSpeed;
            foreach (var s in sleepers)
            {
                if (!s.r || s.k >= 1f || s.d > wave) continue;
                if (s.k == 0f && s.d < 30f) FxFactory.Burst(FxKind.Sparkle, s.r.bounds.center, s.c, 1f);
                s.k = Mathf.MoveTowards(s.k, 1f, Time.deltaTime * 1.4f);
                MaterialLibrary.SetColor(s.r, Color.Lerp(s.r.sharedMaterial.GetColor("_BaseColor"), s.c, s.k));
                MaterialLibrary.SetEmission(s.r, s.c * SleeperGlow * s.k);
            }
        }

        void UpdateBeams()
        {
            int lit = 0;
            for (int i = 0; i < beams.Count; i++)
            {
                var b = beams[i];
                bool on = FinaleStarted || Standing(i);
                if (on) lit++;
                if (on && b.k == 0f && !FinaleStarted) { AudioManager.Play(Sfx.Ring, socles[i].position, 0.8f); FxFactory.Pulse(socles[i].position, 1.6f, b.c); }
                b.k = Mathf.MoveTowards(b.k, on ? 1f : 0f, Time.deltaTime * 2.5f);
                if (b.t.gameObject.activeSelf != b.k > 0f) b.t.gameObject.SetActive(b.k > 0f);
                float glow = Mathf.Lerp(0.1f, 0.5f, b.k);
                if (i < socleSlabs.Length) MaterialLibrary.SetEmission(socleSlabs[i], b.c * glow);
                if (i < socleCrystals.Length) MaterialLibrary.SetEmission(socleCrystals[i], b.c * (glow * 0.6f));
                b.m.SetColor("_BaseColor", new Color(b.c.r, b.c.g, b.c.b, b.k * (0.55f + 0.15f * Mathf.Sin(Time.time * 5f + i))));
            }
            Lit = lit;
        }

        public override string HintFor(ChameleonCharacter c) => FinaleStarted ? null : "Chacun sur le socle de sa couleur : quatre lumières pour réveiller le cœur.";
    }
}
