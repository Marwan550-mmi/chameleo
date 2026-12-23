using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level03
{
    /// <summary>
    /// Serrure de couleurs du cristal bloquant : le cristal joue une suite de quatre couleurs (il s'allume et chante), et chaque
    /// frère doit poser le pied sur la dalle de sa couleur quand vient son tour. Une erreur : les dalles s'éteignent et le cristal
    /// rejoue la suite. Quand les quatre ont répondu, le cristal se fissure et Caléo peut le briser. Aucun texte : tout se lit dans
    /// les couleurs. Aide progressive : la suite est rejouée si l'équipe hésite, puis la dalle attendue palpite après deux erreurs.
    /// </summary>
    public class ColorLock : MonoBehaviour
    {
        public const float PadRadius = 0.75f;
        const float LitGlow = 0.75f;                                        // au-delà, la couleur vire au blanc dans le navigateur
        const float FlashTime = 0.6f, FlashGap = 0.2f, ReplayAfter = 9f, WrongPause = 0.9f, WakeDistance = 12f, HelpAfterMistakes = 2;

        class Pad
        {
            public CharacterId id;
            public Vector3 at;
            public Color color;
            public Renderer stone, gem;
            public bool inside, lit;
            public Renderer[] organ = new Renderer[0];
            public float sing;                                              // le tuyau chante (1 → 0)
        }

        readonly List<Pad> pads = new List<Pad>();
        Renderer[] crystalParts = new Renderer[0];
        BreakableCrystal crystal;
        PuzzleZone zone;
        bool showing;
        float lastAnswer;

        public CharacterId[] Sequence { get; private set; } = new CharacterId[0];
        public int Step { get; private set; }
        public int Mistakes { get; private set; }
        public bool Solved { get; private set; }
        /// <summary>Les quatre ont répondu un à un : le cristal attend maintenant l'accord, tous sur leur dalle en même temps.</summary>
        public bool Chord { get; private set; }
        const float ChordHold = 0.7f, ChordReplay = 5f;
        float heldSince = -1f;
        /// <summary>Le cristal a fini de jouer la suite : les dalles répondent.</summary>
        public bool Listening => !Solved && !showing && Sequence.Length > 0;
        public event Action Opened;

        public Vector3 PadOf(CharacterId id) => pads.First(p => p.id == id).at;
        public bool IsTurnOf(CharacterId id) => Listening && (Chord || Sequence[Step] == id);

        /// <param name="organs">Orgues de cristal, une par caméléon (ordre de <see cref="CharacterId"/>) : elles chantent avec le cristal</param>
        /// <param name="slab">Dalle modelée ; à défaut, un disque</param>
        public static ColorLock Build(PuzzleZone zone, BreakableCrystal crystal, Vector3 center, Vector3 forward, Transform[] organs = null, Mesh slab = null)
        {
            var go = new GameObject("Serrure_De_Couleurs");
            go.transform.SetParent(zone.transform, true);
            go.transform.position = center;
            var k = go.AddComponent<ColorLock>();
            k.zone = zone;
            k.crystal = crystal;
            k.crystalParts = crystal.GetComponentsInChildren<Renderer>();
            crystal.locked = true;
            crystal.Repelled += _ => { if (k.Listening) k.StartCoroutine(k.Play()); };       // frapper trop tôt : le cristal rechante
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++)
            {
                var id = (CharacterId)i;
                float side = i - 1.5f;
                Vector3 at = center + right * (side * 1.8f);
                if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) at = hit.point;
                var color = roster.Get(id).color;
                var pad = new Pad { id = id, at = at, color = color };
                pad.stone = Piece(go.transform, PrimitiveType.Cylinder, "Dalle_" + id, at + Vector3.up * 0.03f, new Vector3(PadRadius * 2f, 0.03f, PadRadius * 2f), color);
                if (slab) { pad.stone.GetComponent<MeshFilter>().sharedMesh = slab; pad.stone.transform.localScale = Vector3.one; pad.stone.transform.position = at; }
                if (organs != null && i < organs.Length && organs[i]) pad.organ = organs[i].GetComponentsInChildren<Renderer>();
                pad.gem = Piece(go.transform, PrimitiveType.Cube, "Gemme_" + id, at + Vector3.up * 1.9f, Vector3.one * 0.26f, color);
                pad.gem.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
                k.pads.Add(pad);
            }
            return k;
        }

        static Renderer Piece(Transform parent, PrimitiveType type, string name, Vector3 at, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());                                 // un repère lumineux, jamais un obstacle
            go.transform.SetParent(parent, true);
            go.transform.position = at;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = MaterialLibrary.Lit(color, 0.7f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        void Update()
        {
            foreach (var p in pads)
            {
                p.sing = Mathf.MoveTowards(p.sing, 0f, Time.deltaTime * 1.6f);
                foreach (var r in p.organ) MaterialLibrary.SetEmission(r, p.color * (0.12f + 0.85f * Mathf.Max(p.sing, Solved || p.lit ? 0.55f : 0f)));
                bool help = Listening && !Chord && Mistakes >= HelpAfterMistakes && Sequence[Step] == p.id;
                float glow = Solved || p.lit ? LitGlow : help ? 0.7f + 0.6f * Mathf.Sin(Time.time * 5f) : 0.12f;
                MaterialLibrary.SetEmission(p.stone, p.color * glow);
                MaterialLibrary.SetEmission(p.gem, p.color * (p.lit || Solved ? 1.2f : 0.25f));
                p.gem.transform.position = p.at + Vector3.up * (1.9f + 0.06f * Mathf.Sin(Time.time * 2f + p.at.x));
            }
            if (Solved || !zone.IsStarted || showing || TrialTeaser.AnyPlaying) return;
            if (Sequence.Length == 0)
            {
                if (ChameleonCharacter.All.Any(c => c && !c.IsRespawning && Flat(c.Feet - transform.position) < WakeDistance)) { Draw(); StartCoroutine(Play()); }
                return;
            }
            if (Chord) { ListenChord(); return; }
            if (Time.time - lastAnswer > ReplayAfter) { StartCoroutine(Play()); return; }
            foreach (var p in pads)
            {
                var c = ChameleonCharacter.Find(p.id);
                bool now = c && !c.IsRespawning && c.Motor.IsGrounded && Flat(c.Feet - p.at) < PadRadius;
                bool entered = now && !p.inside;
                p.inside = now;
                if (entered && !p.lit) { Answer(p); if (showing || Solved) return; }
            }
        }

        /// <summary>Ordre tiré au hasard à chaque partie : on observe, on ne récite pas.</summary>
        void Draw()
        {
            var order = new[] { CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleane };
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            Sequence = order;
        }

        IEnumerator Play()
        {
            showing = true;
            yield return new WaitForSeconds(0.35f);
            foreach (var id in Sequence)
            {
                var pad = pads.First(p => p.id == id);
                pad.sing = 1f;
                AudioManager.Play(Sfx.Ring, crystal.transform.position, 0.8f);
                FxFactory.Burst(FxKind.Sparkle, crystal.transform.position + Vector3.up * 1.6f, pad.color, 1.3f);
                for (float t = 0f; t < FlashTime; t += Time.deltaTime)
                {
                    float k = Mathf.Sin(Mathf.Clamp01(t / FlashTime) * Mathf.PI);
                    Tint(pad.color * (2.4f * k));
                    yield return null;
                }
                Tint(Color.black);
                yield return new WaitForSeconds(FlashGap);
            }
            foreach (var p in pads) p.inside = Occupied(p);                        // déjà dessus : il faudra y remonter à son tour
            lastAnswer = Time.time;
            showing = false;
        }

        static bool Occupied(Pad p)
        {
            var c = ChameleonCharacter.Find(p.id);
            return c && !c.IsRespawning && Flat(c.Feet - p.at) < PadRadius;
        }

        void Answer(Pad p)
        {
            lastAnswer = Time.time;
            if (Sequence[Step] != p.id)
            {
                Mistakes++;
                Step = 0;
                foreach (var q in pads) q.lit = false;
                AudioManager.Play(Sfx.Wrong, p.at);
                FxFactory.Burst(FxKind.Dust, p.at, p.color, 0.8f);
                StartCoroutine(Again());
                return;
            }
            p.lit = true;
            Step++;
            AudioManager.Play(Sfx.Plate, p.at);
            FxFactory.Pulse(p.at, 1.8f, p.color);
            FxFactory.Burst(FxKind.Sparkle, p.at + Vector3.up, p.color, 1.2f);
            p.sing = 1f;
            if (Step >= Sequence.Length) StartCoroutine(PlayChord());
        }

        /// <summary>Dernier jeu du cristal : les quatre couleurs à la fois. À l'équipe de répondre ensemble.</summary>
        IEnumerator PlayChord()
        {
            showing = true;
            bool first = !Chord;
            Chord = true;
            if (first) foreach (var p in pads) p.lit = false;
            yield return new WaitForSeconds(first ? 0.6f : 0.1f);
            AudioManager.Play(Sfx.Ring, crystal.transform.position, 1f);
            AudioManager.Play(Sfx.Charge, crystal.transform.position, 0.5f);
            foreach (var p in pads)
            {
                p.sing = 1f;
                FxFactory.Pulse(p.at, 1.5f, p.color);
                FxFactory.Burst(FxKind.Sparkle, crystal.transform.position + Vector3.up * 1.6f, p.color, 1.1f);
            }
            lastAnswer = Time.time;
            showing = false;
        }

        void ListenChord()
        {
            int on = 0;
            foreach (var p in pads)
            {
                bool now = Occupied(p);
                if (now && !p.inside) AudioManager.Play(Sfx.Plate, p.at, 0.7f);
                p.inside = p.lit = now;
                if (now) on++;
            }
            if (on < pads.Count)
            {
                heldSince = -1f;
                if (Time.time - lastAnswer > ChordReplay) StartCoroutine(PlayChord());
                return;
            }
            if (heldSince < 0f) heldSince = Time.time;
            if (Time.time - heldSince >= ChordHold) Solve();
        }

        IEnumerator Again()
        {
            showing = true;
            yield return new WaitForSeconds(WrongPause);
            yield return Play();
        }

        void Solve()
        {
            Open();
            AudioManager.Play(Sfx.Crack, crystal.transform.position);
            GroupCamera.Shake(0.1f, 0.3f);
            foreach (var p in pads) FxFactory.Burst(FxKind.Sparkle, crystal.transform.position + Vector3.up * 1.4f, p.color, 1.6f);
            Tint(pads[0].color * 1.2f);                                               // il garde la couleur de Caléo : à lui de frapper
            Opened?.Invoke();
        }

        /// <summary>Serrure ouverte sans mise en scène (palier passé, tests).</summary>
        public void Open()
        {
            StopAllCoroutines();
            showing = false;
            Solved = true;
            if (crystal) crystal.locked = false;
        }

        void Tint(Color c) { foreach (var r in crystalParts) MaterialLibrary.SetEmission(r, c); }
        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
