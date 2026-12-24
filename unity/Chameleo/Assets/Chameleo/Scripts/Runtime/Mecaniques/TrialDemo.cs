using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>Le geste attendu par une épreuve : qui, d'où, vers quoi. Voir <see cref="PuzzleZone.Demo"/>.</summary>
    public struct DemoBeat
    {
        public CharacterId who;
        public Vector3 stand, focus;
        /// <summary>Support qui bouge et emporte la silhouette (le lotus du palier 4 de la map 4).</summary>
        public Transform ride;

        public DemoBeat(CharacterId who, Vector3 stand, Vector3 focus, Transform ride = null)
        {
            this.who = who;
            this.stand = stand;
            this.focus = focus;
            this.ride = ride;
        }
    }

    /// <summary>
    /// Introduction d'une épreuve, sans texte et sans pause : la silhouette de lumière du caméléon utile vient faire le geste attendu à
    /// l'endroit où il faut le faire, son pouvoir et son bouton au-dessus d'elle. Les joueurs gardent la main tout du long ; la caméra ne
    /// jette qu'un coup d'œil, une fois par palier. Le pouvoir utilisé, ou l'étape réussie, l'efface aussitôt. Équipe bloquée longtemps :
    /// elle recommence. Rien sans joueur humain.
    /// Pourquoi pas les mini-trailers (<see cref="TrialTeaser"/>) : ils retiennent les commandes, et ces pauses cassaient le rythme.
    /// </summary>
    public class TrialDemo : MonoBehaviour
    {
        const float Settle = 1.1f, Life = 3.6f, WalkFrom = 2f, Act = 1.1f, AgainAfter = 28f, Reach = 18f, Aboard = 6f, Margin = 0.06f, Glance = 2.6f, GlancePull = 0.45f, Beside = 2.4f,
                    BadgeHeight = 2.55f, BadgeSize = 0.5f, TowardEye = 0.8f, Chest = 1f, SideStep = 1.6f;

        /// <summary>Démonstrations jouées depuis le chargement de la map (tests, journal) : « palier:caméléon ».</summary>
        public static readonly List<string> Shown = new List<string>();
        public static int Glances { get; private set; }
        public bool Playing => Time.time < endsAt;
        public CharacterId Who { get; private set; }
        public TrialGhost Ghost { get; private set; }

        (PuzzleZone zone, CharacterId who, int step) current, understood;
        float wantedSince, shownAt = -99f, endsAt = -1f;
        PuzzleZone glanced;
        Transform badge, anchor;
        float side;                                                       // pastille à côté (-1 ou 1) quand le haut de l'image la couperait ; 0 : au-dessus
        ChameleonCharacter hero;
        Material disc, ring;
        TextMeshPro icon, key;

        void Awake()
        {
            Shown.Clear();
            Glances = 0;
        }

        void OnEnable() => GameEvents.PowerUsed += OnPower;
        void OnDisable() { GameEvents.PowerUsed -= OnPower; Stop(); }

        void OnDestroy()
        {
            if (badge) Destroy(badge.gameObject);
            if (disc) Destroy(disc);
            if (ring) Destroy(ring);
        }

        /// <summary>Le bon pouvoir vient de servir : c'est compris, elle s'efface.</summary>
        void OnPower(ChameleonCharacter c, PowerType p)
        {
            if (!c || c.Id != current.who || !current.zone) return;
            understood = current;
            Stop();
        }

        void Stop()
        {
            endsAt = -1f;
            if (Ghost) Ghost.Fade();
            Ghost = null;
        }

        static bool Quiet
        {
            get
            {
                var dir = LevelDirector.Current;
                return !dir || dir.LevelFinished || TrailerCamera.Active || TrialTeaser.AnyPlaying || FusionCinematic.Playing || BotPacing.Humans == 0;
            }
        }

        void Update()
        {
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            var beat = zone && zone.IsStarted && !zone.IsComplete && !Quiet ? zone.Demo : null;
            if (beat == null) { if (Playing) Stop(); wantedSince = Time.time; return; }
            var now = (zone, beat.Value.who, zone.StepsDone);
            if (now != current)
            {
                current = now;
                Stop();
                wantedSince = Time.time;
                shownAt = -99f;
            }
            if (Playing || Time.time - wantedSince < Settle) return;
            bool first = shownAt < 0f;
            if (first ? now == understood : Time.time - shownAt < AgainAfter) return;
            if (!Near(beat.Value.stand, beat.Value.ride ? Aboard : Reach) || !OnScreen(beat.Value.stand)) return;
            Show(zone, beat.Value, first);
        }

        /// <summary>L'endroit du geste tient dans l'image : sinon on attend que l'équipe s'approche.</summary>
        static bool OnScreen(Vector3 stand) => InFrame(stand) && InFrame(stand + Vector3.up * Chest);

        static bool InFrame(Vector3 p)
        {
            var cam = Camera.main;
            if (!cam) return false;
            var v = cam.WorldToViewportPoint(p);
            return v.z > 0f && v.x > Margin && v.x < 1f - Margin && v.y > Margin && v.y < 1f - Margin;
        }

        static bool Near(Vector3 stand, float reach)
        {
            foreach (var c in ChameleonCharacter.All)
                if (c && c.IsHuman && !c.IsRespawning && (c.Feet - stand).sqrMagnitude < reach * reach) return true;
            return false;
        }

        void Show(PuzzleZone zone, DemoBeat beat, bool first)
        {
            hero = ChameleonCharacter.Find(beat.who);
            if (!hero) return;
            Who = beat.who;
            shownAt = Time.time;
            endsAt = Time.time + Life;
            Shown.Add(zone.index + ":" + beat.who);
            Color color = hero.Definition.color;
            // le caméléon utile est déjà à sa place : pas de double de lui-même, seulement son bouton au-dessus de sa tête
            bool there = (hero.Feet - beat.stand).sqrMagnitude < Beside * Beside;
            if (!there)
            {
                Vector3 back = hero.Feet - beat.stand;
                back.y = 0f;
                Vector3 start = beat.ride || back.sqrMagnitude < 0.01f ? beat.stand : beat.stand + back.normalized * WalkFrom;
                Ghost = TrialGhost.Place(hero, start, beat.stand, beat.focus, beat.ride, Life);
            }
            anchor = Ghost ? Ghost.transform : hero.transform;
            // geste tout en haut de l'image : la pastille passe à côté de la silhouette, vers le centre
            side = InFrame(beat.stand + Vector3.up * (BadgeHeight + BadgeSize)) ? 0f : Camera.main.WorldToViewportPoint(beat.stand).x < 0.5f ? 1f : -1f;
            Badge(beat.who, color);
            AudioManager.Play(Sfx.Teaser, beat.stand, 0.5f);
            if (hero.IsHuman) PhoneFeedback.Send(hero, PhoneFeedback.Strength.Light, "appel-pouvoir", PhoneFeedback.Call);
            if (!first || beat.ride || glanced == zone || !GroupCamera.Main) return;
            glanced = zone;                                               // un seul coup d'œil par palier, jamais un plan imposé
            Glances++;
            GroupCamera.Main.Peek(Vector3.Lerp(beat.stand, beat.focus, 0.4f), Glance, GlancePull);
        }

        // ------------------------------------------------------------------ pastille : le pouvoir et son bouton

        void Badge(CharacterId who, Color color)
        {
            if (!badge) Build();
            disc.SetColor("_BaseColor", color);
            ring.SetColor("_BaseColor", color);
            icon.text = GameText.PowerIcon(who);
            string letter = CaleaGuide.PowerKey(hero);                    // clavier ou manette ; sur téléphone, le bouton porte déjà ce pictogramme
            key.text = hero.IsHuman && letter != null ? letter : "";
        }

        void Build()
        {
            badge = new GameObject("Pastille_Demonstration").transform;
            badge.SetParent(transform, false);
            disc = Flat("Fond", ProceduralMeshes.Disc(1f, 48), 1f, 0f);
            ring = Flat("Anneau", ProceduralMeshes.Ring(0.88f, 1f, 64), 1.22f, 0.01f);
            icon = Glyph("Pouvoir", UITheme.IconFont, 7f, 0f);
            key = Glyph("Bouton", UITheme.DisplayFont, 3.4f, -1.75f);
        }

        Material Flat(string name, Mesh mesh, float scale, float front)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(badge, false);
            go.transform.localPosition = Vector3.back * front;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var m = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(m, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return m;
        }

        TextMeshPro Glyph(string name, TMP_FontAsset font, float size, float y)
        {
            var go = new GameObject(name, typeof(TextMeshPro));
            go.transform.SetParent(badge, false);
            go.transform.localPosition = new Vector3(0f, y, -0.05f);
            var t = go.GetComponent<TextMeshPro>();
            t.font = font;
            t.fontSize = size * 2f;
            t.color = new Color(1f, 0.98f, 0.92f);
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(4f, 2f);
            t.outlineWidth = 0.2f;
            t.outlineColor = new Color32(20, 34, 22, 255);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        void LateUpdate()
        {
            if (!badge) return;
            float t = Time.time - shownAt, left = endsAt - Time.time;
            var cam = Camera.main;
            bool on = Playing && anchor && cam;
            if (badge.gameObject.activeSelf != on) badge.gameObject.SetActive(on);
            if (!on) return;
            Vector3 at = anchor.position + (side == 0f ? Vector3.up * BadgeHeight : Vector3.up * Chest + cam.transform.right * (side * SideStep));
            at += (cam.transform.position - at).normalized * TowardEye;
            badge.SetPositionAndRotation(at, cam.transform.rotation);
            float press = 0.22f * Mathf.Exp(-Mathf.Pow((t - Act) / 0.12f, 2f));                    // le bouton s'enfonce au moment du geste
            float shown = Mathf.SmoothStep(0f, 1f, t / 0.3f) * Mathf.SmoothStep(0f, 1f, left / 0.3f);
            badge.localScale = Vector3.one * (BadgeSize * shown * (1f - press));
            float wave = Mathf.Clamp01((t - Act) / 0.6f);
            var c = ring.GetColor("_BaseColor");
            c.a = t < Act ? 1f : 1f - wave;
            ring.SetColor("_BaseColor", c);
        }
    }
}
