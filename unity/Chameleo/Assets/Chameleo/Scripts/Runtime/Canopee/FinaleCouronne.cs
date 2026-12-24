using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Level02;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Palier 5, « La Couronne ». Toutes les épreuves réussies, les quatre se réunissent autour de la graine de lumière : chacun apporte sa
    /// part de la jauge, et la fusion ne part qu'à 100 %. Leur lumière réveille Venon, le serpent enroulé sous la Source ; il se dresse,
    /// recule devant l'arc-en-ciel et replonge : il reviendra. La Couronne commence à refleurir.
    /// Le combat (<see cref="CombatVenon"/>) et la libération de Venon sont prêts mais coupés : ils appartiennent au futur boss
    /// (<see cref="bossFight"/>).
    /// </summary>
    public class FinaleCouronne : RainbowFinale
    {
        [Header("Combat")]
        [Tooltip("Futur boss : le combat contre Venon suit la fusion. Coupé : Venon se montre, recule et disparaît")] public bool bossFight;
        public Venon venon;
        public Venon[] shadows = Array.Empty<Venon>();
        public Transform arena, seed;
        public Material venomMaterial;
        [Header("Couronne")]
        public Transform[] buds = Array.Empty<Transform>(), blooms = Array.Empty<Transform>();
        public Renderer[] waters = Array.Empty<Renderer>();
        [Tooltip("Arc-en-ciel de la toute fin (pas celui de la fusion)")] public Transform lastRainbow;

        static readonly int RainbowId = Shader.PropertyToID("_Rainbow"), VenomId = Shader.PropertyToID("_Venom");
        static readonly Color Emerald = new Color(0.75f, 2.6f, 1.25f), EmeraldGlow = new Color(0.02f, 0.1f, 0.05f), Gold = new Color(1f, 0.85f, 0.45f);
        const float SeedOpens = 1.4f, Heal = 5f, Tainted = 0.55f, UnionTime = 2f, Recoil = 0.7f, Dive = 2.4f, SeedSwell = 0.18f;
        const int FirstBlooms = 3;

        /// <summary>Union des quatre autour de la graine (0 à 1) : la jauge se complète, la graine enfle ; quelqu'un s'éloigne, elle retombe.</summary>
        public float Union { get; private set; }
        /// <summary>La fusion attend la fin de la progression : épreuves réussies, puis jauge pleine.</summary>
        protected override bool MayStart => Union >= 1f && AffectionGauge.IsFull;
        Vector3 seedSize;

        public CombatVenon Fight { get; private set; }
        public Combattant Hero { get; private set; }
        CameraCombat view;
        Vector3[] bloomSize;
        readonly Renderer[] ties = new Renderer[4];

        void Awake()
        {
            bloomSize = Array.ConvertAll(blooms, b => b.localScale);
            foreach (var b in blooms) b.gameObject.SetActive(false);
            if (lastRainbow) lastRainbow.gameObject.SetActive(false);
        }

        protected override void Start()
        {
            base.Start();
            StartCoroutine(PrepareMusic());
        }

        IEnumerator PrepareMusic()
        {
            while (!ProceduralAudio.VictoryMusicReady || !fusion.Ready) yield return null;      // un seul calcul à la fois
            yield return MusiqueVenon.Prepare();
        }

        protected override void Update()
        {
            base.Update();
            if (IsStarted && !FinaleStarted) Unite();
            if (!seed || !seed.gameObject.activeSelf) return;
            seed.Rotate(0f, 12f * Time.deltaTime, 0f, Space.World);
            if (FusionCinematic.Playing != fusion || FusionCinematic.Current < FusionCinematic.Step.Birth) return;
            float k = (Time.time - FusionCinematic.StepStart) / SeedOpens;              // la graine s'ouvre : le caméléon arc-en-ciel en naît
            seed.localScale = (seedSize == Vector3.zero ? Vector3.one : seedSize * (1f + SeedSwell)) * Mathf.Max(0.001f, 1f - Cue.Smooth(k));
            if (k >= 1f || FusionCinematic.Current > FusionCinematic.Step.Birth) seed.gameObject.SetActive(false);
        }

        void Unite()
        {
            bool ready = Gathered && fusion.Ready && AffectionGauge.Value >= AffectionGauge.BeforeReunion - 0.01f;
            int before = Mathf.FloorToInt(Union * 4f + 0.001f);
            Union = Mathf.MoveTowards(Union, ready ? 1f : 0f, Time.deltaTime / UnionTime);
            int parts = Mathf.FloorToInt(Union * 4f + 0.001f);
            if (parts != before) AffectionGauge.Unite(parts);
            if (!seed) return;
            if (seedSize == Vector3.zero) seedSize = seed.localScale;
            seed.localScale = seedSize * (1f + SeedSwell * Cue.Smooth(Union));
            if (parts <= before) return;
            var who = ChameleonCharacter.Find((CharacterId)(parts - 1));      // un frère après l'autre donne sa couleur
            if (!who) return;
            FxFactory.Burst(FxKind.Sparkle, who.Center + Vector3.up * 0.6f, Cue.Of(who.Id), 1.6f);
            FxFactory.Pulse(source.position + Vector3.up * 0.1f, 2f + parts * 1.5f, Cue.Of(who.Id));
            AudioManager.Play(Sfx.Charge, source.position, 0.5f);
        }

        // ------------------------------------------------------------------ après la fusion

        protected override IEnumerator AfterFusion(List<ChameleonCharacter> party)
        {
            Debug.Log($"VENON réveil t={Time.time:0.0}");
            var cam = GroupCamera.Main ? GroupCamera.Main.View : Camera.main;
            Hero = new GameObject("Combattant").AddComponent<Combattant>();
            Hero.Init(fusion, party, arena.position);
            view = cam.gameObject.AddComponent<CameraCombat>();
            view.hero = Hero;
            view.boss = venon;
            view.Begin(cam);
            fusion.ReleaseCamera();
            if (!bossFight)
            {
                yield return Awakening();
                yield return Retreat(party);
                yield break;
            }
            Fight = new GameObject("Combat_Venon").AddComponent<CombatVenon>();
            Fight.Init(this, fusion, Hero, view, venon, shadows, venomMaterial);
            yield return Awakening();
            yield return Fight.Fight();
            yield return Peace(party);
        }

        /// <summary>La lumière tombe, la Couronne tremble ; Venon s'enroule autour de l'arbre et dresse sa tête au-dessus de nous.</summary>
        IEnumerator Awakening()
        {
            Vector3 c = arena.position;
            fusion.Overlay.ShowBars(true);
            if (MusiqueVenon.Clip) AudioManager.PlayMusic(MusiqueVenon.Clip, true);
            AmbianceCanopee.Main.Storm = 1f;
            Cue.Value(waters, VenomId, Tainted);
            AudioManager.Play(Sfx.Rumble, c);
            view.Shake(0.22f, 2f);
            view.Plan(c + new Vector3(-6f, 4.2f, -15f), c + new Vector3(0f, 4.5f, 8f), 46f, 1.5f);
            venon.Rise = 0f;
            venon.BaseAngle = 150f;
            venon.Guard(Hero.Heart, 21f, -12f);
            venon.Snap();
            venon.Show(true);
            yield return Cue.Over(2.6f, k =>
            {
                venon.Rise = Cue.Smooth(k);
                venon.BaseAngle = Mathf.Lerp(150f, 105f, k);
                venon.Guard(Hero.Heart, 21f, Mathf.Lerp(-12f, 3f, k));
            });
            view.Plan(c + new Vector3(5f, 2.6f, -13.5f), c + new Vector3(0f, 7.5f, 9f), 48f, 1.3f);
            yield return Cue.Over(1.7f, k =>
            {
                float s = Cue.Smooth(k);
                venon.BaseAngle = Mathf.Lerp(105f, 90f, s);
                venon.Guard(Hero.Heart, Mathf.Lerp(21f, 13f, s), Mathf.Lerp(3f, 11f, s));
            });
            venon.Jaw = venon.Flare = 1f;
            AudioManager.Play(Sfx.Hiss, venon.Head);
            AudioManager.Play(Sfx.Rumble, venon.Head);
            view.Shake(0.4f, 1.1f);
            fusion.Overlay.Say("<color=#A6FF5C>VENON</color>, l'ombre de la Source", 1.8f);
            Cue.Buzz(PhoneFeedback.Strength.Strong);
            FxFactory.Burst(FxKind.Leaves, c + Vector3.up * 3f, new Color(0.4f, 0.5f, 0.25f), 4f);
            yield return new WaitForSeconds(1.9f);
            if (!bossFight) yield break;                                     // la scène continue : il ne se bat pas aujourd'hui
            fusion.Overlay.ShowBars(false);
            view.Follow();
            yield return new WaitForSeconds(0.7f);
        }

        /// <summary>
        /// Annonce du futur boss : la lumière des quatre le frappe, il se cabre, replonge sous la Source et laisse une dernière phrase. Aucun
        /// coup à donner ni à recevoir. Les quatre redeviennent eux-mêmes, l'arc-en-ciel se lève et les premières fleurs s'ouvrent.
        /// </summary>
        IEnumerator Retreat(List<ChameleonCharacter> party)
        {
            Vector3 c = arena.position;
            fusion.creature.Play("magic_nova", 0.15f, "idle");
            yield return new WaitForSeconds(0.45f);
            fusion.Overlay.Flash(0.55f, 0.8f);
            for (int i = 0; i < 4; i++)
            {
                FxFactory.Pulse(c + Vector3.up * 0.15f, 7f + i * 3f, Cue.Of((CharacterId)i));
                FxFactory.Burst(FxKind.Sparkle, venon.Brow, Cue.Of((CharacterId)i), 2.6f);
            }
            AudioManager.Play(Sfx.Hiss, venon.Head);
            view.Shake(0.3f, 0.6f);
            venon.Flash(Color.white);
            yield return Cue.Over(Recoil, k => venon.Guard(Hero.Heart, Mathf.Lerp(13f, 19f, Cue.Smooth(k)), Mathf.Lerp(11f, 15f, Cue.Smooth(k))));
            fusion.Overlay.Say("<color=#A6FF5C>Venon</color> reviendra…", 2f);
            venon.Jaw = venon.Flare = 0f;
            AmbianceCanopee.Main.Storm = 0f;
            AudioManager.Play(Sfx.Rumble, c);
            view.Plan(c + new Vector3(-6f, 5f, -16f), c + new Vector3(0f, 3f, 8f), 48f, 1.1f);
            yield return Cue.Over(Dive, k =>
            {
                float s = Cue.Smooth(k);
                venon.Rise = 1f - s;
                venon.BaseAngle = Mathf.Lerp(90f, 40f, s);
                venon.Guard(Hero.Heart, Mathf.Lerp(19f, 24f, s), Mathf.Lerp(15f, -14f, s));
                Cue.Value(waters, VenomId, Tainted * (1f - s));
            });
            venon.Show(false);
            AudioManager.PlayMusic(ProceduralAudio.VictoryMusic(), false);
            AmbianceCanopee.Main.Dawn = 1f;
            view.Plan(c + new Vector3(0f, 6.5f, -21f), c + new Vector3(0f, 5f, 6f), 50f, 0.9f);
            yield return Part(party);
            if (lastRainbow) StartCoroutine(RaiseRainbow());
            for (int i = 0; i < Mathf.Min(FirstBlooms, blooms.Length); i++)
            {
                Bloom(i);
                yield return new WaitForSeconds(0.5f);
            }
            yield return Cue.Over(1.6f, k => Cue.Value(waters, RainbowId, Cue.Smooth(k)));
            fusion.Overlay.ShowBars(false);
        }

        // ------------------------------------------------------------------ la Couronne refleurit à chaque coup

        public void Bloom(int i)
        {
            if (i < 0 || i >= blooms.Length) return;
            buds[i].gameObject.SetActive(false);
            blooms[i].gameObject.SetActive(true);
            FxFactory.Burst(FxKind.Sparkle, blooms[i].position + Vector3.up, Gold, 2.4f);
            AudioManager.Play(Sfx.Success, blooms[i].position, 0.6f);
            StartCoroutine(Cue.Over(0.9f, k => blooms[i].localScale = bloomSize[i] * Mathf.Max(0.02f, Cue.Pop(k))));
        }

        /// <summary>Acte repris : ses dernières fleurs se referment.</summary>
        public void Wilt(int count)
        {
            for (int i = Fight.Hits - 1; i >= Mathf.Max(0, Fight.Hits - count); i--)
            {
                blooms[i].gameObject.SetActive(false);
                buds[i].gameObject.SetActive(true);
            }
        }

        /// <summary>Un ruban de lumière par couleur donnée, du caméléon arc-en-ciel au front de Venon.</summary>
        public void Unite(HashSet<CharacterId> colours, Vector3 brow)
        {
            for (int i = 0; i < ties.Length; i++)
            {
                if (!colours.Contains((CharacterId)i)) continue;
                if (!ties[i])
                {
                    ties[i] = fusion.Fx.Glow("Lien_" + i, PrimitiveType.Cylinder, Cue.Of((CharacterId)i), 1.2f, 1.4f, 1f);
                    FxFactory.Burst(FxKind.Sparkle, brow, Cue.Of((CharacterId)i), 2.4f);
                    AudioManager.Play(Sfx.Charge, brow, 0.5f);
                }
                Vector3 side = Quaternion.Euler(0f, 90f * i + Time.time * 120f, 0f) * Vector3.forward * 0.5f, from = Hero.Heart + side, to = brow + side * 0.4f;
                float width = 0.24f + 0.08f * Mathf.Sin(Time.time * 14f + i);
                ties[i].transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.FromToRotation(Vector3.up, to - from));
                ties[i].transform.localScale = new Vector3(width, Vector3.Distance(from, to) * 0.5f, width);
            }
        }

        // ------------------------------------------------------------------ la paix

        IEnumerator Peace(List<ChameleonCharacter> party)
        {
            Vector3 c = arena.position;
            fusion.Overlay.ShowBars(true);
            fusion.Overlay.Flash(0.7f, 1f);
            view.Shake(0.3f, 0.8f);
            foreach (var t in ties) if (t) Destroy(t.gameObject);
            AudioManager.PlayMusic(ProceduralAudio.VictoryMusic(), false);
            AmbianceCanopee.Main.Storm = 0f;
            AmbianceCanopee.Main.Dawn = 1f;
            view.Plan(c + new Vector3(-9f, 6f, -12f), c + new Vector3(0f, 2.5f, 3f), 44f, 1.1f);
            for (int i = 0; i < ties.Length; i++) FxFactory.Burst(FxKind.Confetti, venon.Brow, Cue.Of((CharacterId)i), 3f);
            for (int i = 0; i < blooms.Length; i++) if (!blooms[i].gameObject.activeSelf) Bloom(i);
            yield return HealVenon(c);
            yield return Part(party);
            // Venon relève la tête derrière eux : le gardien de la Source veille de nouveau
            if (lastRainbow) StartCoroutine(RaiseRainbow());
            fusion.Overlay.Say("Venon était le gardien de la Source. Il l'est de nouveau.", 3f);
            view.Plan(c + new Vector3(0f, 6.5f, -21f), c + new Vector3(0f, 6f, 6f), 50f, 0.7f);
            yield return Cue.Over(3.4f, k => venon.Guard(c + new Vector3(0f, 2f, -4f), Mathf.Lerp(4.5f, 13f, Cue.Smooth(k)), Mathf.Lerp(1.6f, 7.5f, Cue.Smooth(k))));
            foreach (var p in party) FxFactory.Burst(FxKind.Confetti, p.Center, p.Definition.color, 1f);
            yield return new WaitForSeconds(1.2f);
            fusion.Overlay.ShowBars(false);
        }

        /// <summary>Le venin quitte ses écailles et l'eau ; l'arc-en-ciel redescend dans les ruisseaux, des pétales tombent.</summary>
        IEnumerator HealVenon(Vector3 c)
        {
            float nextPetal = 0f;
            yield return Cue.Over(Heal, k =>
            {
                float s = Cue.Smooth(k), burst = 0.35f * Mathf.Sin(Mathf.Clamp01(k * 2f) * Mathf.PI);
                venon.Tint(Color.Lerp(Color.white, Emerald, s), EmeraldGlow * s + new Color(burst, burst, burst));
                venon.Jaw = 0.3f * (1f - s);
                Cue.Value(waters, VenomId, Tainted * (1f - s));
                Cue.Value(waters, RainbowId, s);
                if (Time.time < nextPetal) return;
                nextPetal = Time.time + 0.22f;
                Vector3 p = c + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * UnityEngine.Random.Range(3f, 14f);
                FxFactory.Burst(FxKind.Leaves, p + Vector3.up * UnityEngine.Random.Range(2f, 7f), Color.HSVToRGB(UnityEngine.Random.value, 0.45f, 1f), 1.6f);
            });
        }

        /// <summary>La fusion se défait en douceur : les quatre retrouvent leur corps, côte à côte devant Venon.</summary>
        IEnumerator Part(List<ChameleonCharacter> party)
        {
            var creature = fusion.creature;
            Hero.Release();
            for (int i = 0; i < fusion.SpiritGlow.Length; i++) fusion.SpiritGlow[i] = 2f;
            creature.Play("magic_nova", 0.2f);
            yield return Cue.Over(1.1f, k => creature.SetReveal(1f - Cue.Smooth(k), k));
            for (int i = 0; i < fusion.SpiritGlow.Length; i++) fusion.SpiritGlow[i] = 0f;
            fusion.Overlay.Flash(0.35f, 0.6f);
            foreach (var c in party)
            {
                c.InputLocked = true;
                Vector3 place = arena.position + new Vector3(-3.3f + 2.2f * (int)c.Id, 0.05f, -3.5f);
                c.Teleport(place, Quaternion.LookRotation(Vector3.back));
                c.Visual.ClearCinematic();
                c.Visual.Appear();
                c.Visual.PlayVictory(20f);
                FxFactory.Burst(FxKind.Sparkle, place + Vector3.up, c.Definition.color, 1.8f);
            }
            AudioManager.Play(Sfx.PalierComplete, arena.position);
        }

        IEnumerator RaiseRainbow()
        {
            lastRainbow.gameObject.SetActive(true);
            Vector3 end = lastRainbow.position;
            yield return Cue.Over(3f, k =>
            {
                lastRainbow.position = end + Vector3.down * (rainbowRise * (1f - Cue.Smooth(k)));
                lastRainbow.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, Mathf.Sqrt(k));
            });
        }

        public override string HintFor(ChameleonCharacter c) => FinaleStarted ? null : "Réunissez-vous autour de la graine de lumière.";
    }
}
