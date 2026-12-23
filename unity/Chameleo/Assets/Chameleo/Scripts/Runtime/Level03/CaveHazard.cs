using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level03
{
    /// <summary>
    /// Danger régulier de la grotte : aiguille qui se décroche de la voûte (sentier obscur) ou jet de braise (pont vivant).
    /// Toujours le même rythme : calme, avertissement (la voûte s'effrite, l'évent gronde), coup. Trois façons de passer :
    /// attendre le bon moment, voir venir les coups grâce à la Vigilance de Caléa (le cercle bleu se remplit dès le calme), ou
    /// traverser sans attendre sous le dôme de Caléon.
    /// </summary>
    public class CaveHazard : MonoBehaviour, IDanger
    {
        public enum Kind { Needle, Geyser }
        const float NeedleHeight = 6.5f, NeedleFall = 0.38f, GeyserBurn = 1.1f, LateMark = 0.9f, HitHeight = 3f, HoldMargin = 0.55f;

        public Kind kind;
        [Tooltip("Il ne menace que pendant ce palier")] public PuzzleZone zone;
        public float radius = 1.45f, period = 6.5f, warning = 1.8f, phase;
        [Tooltip("Aiguille (modèle Blender) : elle pend à la voûte, puis tombe")] public Transform needle;
        static readonly Color Danger = new Color(1f, 0.16f, 0.24f);      // rouge : l'orange est la couleur de Caléo
        public Color hot = new Color(1f, 0.42f, 0.12f);

        readonly HashSet<ChameleonCharacter> struck = new HashSet<ChameleonCharacter>();
        float revealedUntil = -1f, nextDust;
        int cycleDone = -1;
        Transform mark, fill, column;
        Material markMaterial, fillMaterial, columnMaterial;
        ParticleSystem sparks;
        Light glow;

        float Blow => kind == Kind.Needle ? NeedleFall : GeyserBurn;
        float Cycle => Mathf.Repeat(Time.time + phase, period);
        int CycleIndex => Mathf.FloorToInt((Time.time + phase) / period);
        /// <summary>Faux tant que son support n'est pas en place (pont encore au fond de l'abîme).</summary>
        public bool Armed { get; set; } = true;
        public bool Live => Armed && zone && zone.IsStarted && !zone.IsComplete;
        public bool IsStriking => Live && Cycle >= period - Blow;
        public bool IsWarning => Live && !IsStriking && Cycle >= period - Blow - warning;
        /// <summary>Temps avant que l'endroit soit dangereux.</summary>
        public float TimeToStrike => IsStriking ? 0f : period - Blow - Cycle;
        /// <summary>Caléa l'a montré à l'équipe (au moins une fois).</summary>
        public bool Foreseen { get; private set; }
        public int Hits { get; private set; }
        public int Blocked { get; private set; }

        public Vector3 DangerPosition => transform.position + Vector3.up * 0.2f;
        public bool IsDangerActive => isActiveAndEnabled && Live;
        public string DangerLabel => kind == Kind.Needle ? "Aiguille de la voûte" : "Jet de braise";
        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            Foreseen = true;
            revealedUntil = Time.time + duration + 2f;
        }

        public bool Threatens(Vector3 position, float horizon) =>
            Live && TimeToStrike < horizon && Mathf.Abs(position.y - transform.position.y) < HitHeight && Flat(position - transform.position) < radius + 0.4f;

        void Start()
        {
            if (needle) needleScale = needle.localScale;
            mark = Disc("Cercle", ProceduralMeshes.Ring(0.88f, 1f, 48), out markMaterial, 0.05f);
            fill = Disc("Compte_A_Rebours", ProceduralMeshes.Disc(1f, 40), out fillMaterial, 0.04f);
            if (kind != Kind.Geyser) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = "Colonne_De_Braise";
            column = go.transform;
            column.SetParent(transform, false);
            columnMaterial = new Material(MaterialLibrary.Unlit(hot));
            MaterialLibrary.MakeTransparent(columnMaterial, true);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = columnMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            sparks = FxFactory.CreateLoop(FxKind.Sparkle, transform, hot, 1.6f);
            sparks.Stop();
            glow = new GameObject("Lueur_Braise").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = Vector3.up * 1.2f;
            glow.type = LightType.Point;
            glow.color = hot;
            glow.range = 7f;
            glow.shadows = LightShadows.None;
            glow.intensity = 0f;
            column.gameObject.SetActive(false);
        }

        Transform Disc(string name, Mesh mesh, out Material material, float lift)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * lift;
            go.transform.localScale = Vector3.one * radius;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(MaterialLibrary.Unlit(Color.white));
            MaterialLibrary.MakeTransparent(material, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        void OnDestroy()
        {
            foreach (var m in new[] { markMaterial, fillMaterial, columnMaterial }) if (m) Destroy(m);
        }

        void Update()
        {
            bool striking = IsStriking, warned = IsWarning, foreseen = Live && Time.time < revealedUntil;
            Mark(foreseen, warned && TimeToStrike < LateMark || striking);
            if (kind == Kind.Needle) MoveNeedle(striking, warned); else MoveGeyser(striking, warned);
            if (warned && Time.time >= nextDust)
            {
                nextDust = Time.time + 0.35f;
                Vector3 at = kind == Kind.Needle ? transform.position + Vector3.up * 2.2f : transform.position + Vector3.up * 0.2f;
                FxFactory.Burst(FxKind.Dust, at, kind == Kind.Needle ? new Color(0.7f, 0.72f, 0.85f) : hot, 0.55f);
            }
            if (!striking) { if (struck.Count > 0) struck.Clear(); return; }
            if (kind == Kind.Geyser || TimeInBlow > NeedleFall * 0.75f) Strike();
        }

        float TimeInBlow => Cycle - (period - Blow);

        void Mark(bool foreseen, bool imminent)
        {
            bool on = foreseen || imminent;
            if (mark.gameObject.activeSelf != on) { mark.gameObject.SetActive(on); fill.gameObject.SetActive(on); }
            if (!on) return;
            // bleu : c'est Caléa qui le montre ; braise : le coup part maintenant
            Color c = imminent ? Danger : PowerBlue;
            float beat = 0.7f + 0.3f * Mathf.Sin(Time.time * (imminent ? 18f : 5f));
            markMaterial.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.9f * beat));
            fillMaterial.SetColor("_BaseColor", new Color(c.r, c.g, c.b, imminent ? 0.4f : 0.24f));
            fill.localScale = Vector3.one * radius * Mathf.Clamp01(1f - TimeToStrike / (period - Blow));
        }

        static readonly Color PowerBlue = Level01.PowerColors.Bleu;

        void MoveNeedle(bool striking, bool warned)
        {
            if (!needle) return;
            // elle sort du noir de la voûte à l'avertissement, tremble, puis tombe ; rien ne flotte au-dessus du chemin le reste du temps
            float shown = Mathf.MoveTowards(needleShown, striking || warned ? 1f : 0f, Time.deltaTime * 4f);
            if (needle.gameObject.activeSelf != shown > 0f) needle.gameObject.SetActive(shown > 0f);
            needleShown = shown;
            if (shown <= 0f) return;
            float y = NeedleHeight, x = 0f;
            if (striking) { float k = Mathf.Clamp01(TimeInBlow / NeedleFall); y = Mathf.Lerp(NeedleHeight, 2.1f, k * k); }
            else if (warned) x = 0.05f * Mathf.Sin(Time.time * 55f);
            else y = 2.1f;                                                     // plantée, elle s'effrite
            needle.localPosition = new Vector3(x, y, 0f);
            needle.localScale = needleScale * shown;
        }

        float needleShown;
        Vector3 needleScale = Vector3.one;

        void MoveGeyser(bool striking, bool warned)
        {
            if (column.gameObject.activeSelf != striking) column.gameObject.SetActive(striking);
            glow.intensity = Mathf.MoveTowards(glow.intensity, striking ? 3.2f : warned ? 1.2f : 0.25f, Time.deltaTime * 9f);
            if (striking)
            {
                float k = Mathf.Sin(Mathf.Clamp01(TimeInBlow / GeyserBurn) * Mathf.PI), h = 3.6f * Mathf.Sqrt(k) + 0.1f;
                float wide = radius * 1.35f * (0.92f + 0.08f * Mathf.Sin(Time.time * 40f));
                column.localScale = new Vector3(wide, h * 0.5f, wide);
                column.localPosition = Vector3.up * h * 0.5f;
                columnMaterial.SetColor("_BaseColor", new Color(hot.r, hot.g * (0.8f + 0.3f * k), hot.b, 0.55f * k));
                if (!sparks.isPlaying) { sparks.Play(); AudioManager.Play(Sfx.Hiss, transform.position, 0.7f); }
            }
            else if (sparks.isPlaying) sparks.Stop();
        }

        void Strike()
        {
            if (cycleDone != CycleIndex)
            {
                cycleDone = CycleIndex;
                if (kind == Kind.Needle)
                {
                    AudioManager.Play(Sfx.Crumble, transform.position, 0.8f);
                    FxFactory.Burst(FxKind.Dust, transform.position + Vector3.up * 0.3f, new Color(0.75f, 0.78f, 0.92f), 1.7f);
                    GroupCamera.Shake(0.06f, 0.18f);
                }
            }
            foreach (var c in ChameleonCharacter.All.ToArray())
            {
                if (!c || c.IsRespawning || struck.Contains(c)) continue;
                if (Flat(c.Feet - transform.position) > radius || Mathf.Abs(c.Feet.y - transform.position.y) > HitHeight) continue;
                struck.Add(c);
                if (c.ReceiveHit(new HitInfo { origin = transform.position, source = kind == Kind.Needle ? "aiguille" : "braise", sendToCheckpoint = true })) Hits++;
                else Blocked++;
            }
        }

        // ------------------------------------------------------------------ bots

        /// <summary>
        /// Un bot attend devant un danger qu'il n'a pas le temps de franchir (sauf sous le dôme, qui dure assez) : comme un joueur
        /// prudent, il passe juste après le coup. Celui qui est déjà dedans continue.
        /// </summary>
        public static bool MustWait(ChameleonCharacter bot, Vector3 next, CaveHazard[] hazards)
        {
            if (hazards == null) return false;
            foreach (var h in hazards)
            {
                if (!h || !h.Live) continue;
                float here = Flat(bot.Feet - h.transform.position);
                if (here < h.radius + 0.25f) continue;                              // dedans : sortir, pas s'arrêter
                Vector3 to = next - bot.Feet, d = h.transform.position - bot.Feet;
                to.y = d.y = 0f;
                float length = to.magnitude;
                if (length < 0.05f) continue;
                Vector3 dir = to / length;
                float along = Vector3.Dot(d, dir);
                if (along < 0f || along > length + h.radius || (d - dir * along).magnitude > h.radius + 0.35f) continue;
                if (along - h.radius > 1.6f) continue;                               // encore loin : on avance
                float cross = (along + h.radius) / Mathf.Max(1f, bot.Stats.walkSpeed) + HoldMargin;
                bool covered = bot.IsShielded && bot.Shield != null && bot.Shield.until - Time.time > cross;
                if (!covered && (h.IsStriking || h.TimeToStrike < cross)) return true;
            }
            return false;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
