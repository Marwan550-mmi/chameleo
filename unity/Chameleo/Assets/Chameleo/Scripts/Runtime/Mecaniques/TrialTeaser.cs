using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Mini-trailer d'une épreuve, sur la télé uniquement : bandes de cinéma, la caméra quitte l'équipe, tourne autour de l'obstacle
    /// puis descend vers la silhouette de lumière du caméléon utile, qui montre le geste à faire. Caléane commente d'une phrase très
    /// courte, avec le bouton du pouvoir (selon la manette). Un saut passe le trailer ; équipe en pleine action : simple coup d'œil.
    /// Elle attend que l'équipe soit posée et au calme, retient les commandes le temps du regard (personne ne tombe pendant que la
    /// caméra est ailleurs) puis rend la main. ≈ 5 s, une seule fois par partie.
    /// Les téléphones ne reçoivent rien (ils restent des manettes).
    /// </summary>
    public class TrialTeaser : MonoBehaviour
    {
        public enum Style
        {
            /// <summary>L'élément s'illumine doucement (mécanisme, porte, levier).</summary>
            Lueur,
            /// <summary>Menace : l'ennemi s'éveille, secousse, éclat rouge.</summary>
            Attaque,
            /// <summary>Quelque chose se cache : onde et étincelles violettes.</summary>
            Revelation,
            /// <summary>Le décor cède : poussière, craquements.</summary>
            Fissures
        }

        public Style style = Style.Lueur;
        public CharacterId featured = CharacterId.Caleon;
        [Tooltip("Titre court de l'épreuve (carte télé)")] public string title = "";
        [Tooltip("Une phrase : quel pouvoir et pourquoi")] public string line = "";
        public Transform focus;
        public Renderer[] glow = new Renderer[0];
        [Header("Déclenchement (monde, aligné sur les axes)")]
        public Vector3 zoneCenter;
        public Vector3 zoneSize = new Vector3(8f, 6f, 4f);
        [Tooltip("Palier présenté : le teaser se joue peu après son début (l'annonce du palier passe d'abord) ; vide = déclenché par la zone")]
        public PuzzleZone zone;
        public float afterStart = 1.6f;
        public float duration = 3f;
        [Range(0f, 1f)] public float cameraPull = 0.7f;

        public bool Skipped { get; private set; }
        public static event Action<TrialTeaser> Started;
        public static readonly List<TrialTeaser> History = new List<TrialTeaser>();
        static readonly HashSet<string> seen = new HashSet<string>();
        /// <summary>Nouvelle partie : les épreuves seront présentées de nouveau.</summary>
        public static void ForgetSeen() => seen.Clear();
        string Key => gameObject.scene.name + ":" + (zone ? zone.index.ToString() : name);

        public bool Played { get; private set; }
        public bool Playing { get; private set; }
        /// <summary>Une présentation est en cours quelque part : les épreuves attendent pour commencer leur jeu.</summary>
        public static bool AnyPlaying { get { foreach (var t in History) if (t && t.Playing) return true; return false; } }
        /// <summary>Filmé comme un mini-trailer (équipe au calme), et pas en simple coup d'œil.</summary>
        public bool IsTrailer { get; private set; }
        /// <summary>Durée réelle de cette présentation.</summary>
        public float Length => IsTrailer ? TrailerLength : duration;
        public TrialGhost Ghost { get; private set; }
        static float skipAskedAt = -10f;
        /// <summary>Un joueur appuie sur Saut pendant le trailer : on passe au jeu.</summary>
        public static void AskSkip() => skipAskedAt = Time.time;
        public Color PowerColor { get; private set; } = Color.white;
        public string PowerName { get; private set; } = "";
        public CharacterDefinition Definition { get; private set; }

        public Vector3 FocusPoint => focus ? focus.position : transform.position;

        void Update()
        {
            if (Played) return;
            if (zone)
            {
                if (zone.IsStarted && !zone.IsComplete && zone.Elapsed >= afterStart) WhenCalm();
                return;
            }
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsRespawning && Inside(c.Feet)) { WhenCalm(); return; }
        }

        const float CalmWait = 6f;
        float waitingSince = -1f;

        /// <summary>
        /// Jamais au milieu d'une action : on attend que chacun soit posé sur un sol sûr. Si l'équipe ne s'arrête pas, elle a déjà
        /// compris et avance : l'épreuve est présentée sans retenir personne.
        /// </summary>
        void WhenCalm()
        {
            if (seen.Contains(Key)) { Played = true; return; }
            if (FusionCinematic.Playing) return;
            if (waitingSince < 0f) waitingSince = Time.time;
            bool calm = true;
            foreach (var c in ChameleonCharacter.All)
                if (c && (c.IsRespawning || c.State != CharacterState.Normal || !c.Motor.IsGrounded || c.InputLocked || (c.Motor.LastSafePosition - c.Feet).sqrMagnitude > 2f)) calm = false;
            if (!calm && Time.time - waitingSince < CalmWait) return;
            hold = calm;
            Play();
        }

        bool hold;
        readonly List<ChameleonCharacter> held = new List<ChameleonCharacter>();

        void Hold()
        {
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.InputLocked) { c.InputLocked = true; held.Add(c); heldNow.Add(c); }
        }

        static readonly HashSet<ChameleonCharacter> heldNow = new HashSet<ChameleonCharacter>();
        /// <summary>Commandes retenues par une présentation en cours : aucun danger ne le frappe pendant ce temps.</summary>
        public static bool Holds(ChameleonCharacter c) => heldNow.Contains(c);

        void LetGo()
        {
            foreach (var c in held) { heldNow.Remove(c); if (c) c.InputLocked = false; }
            held.Clear();
        }

        void OnDisable() { LetGo(); Playing = false; if (Ghost) Destroy(Ghost.gameObject); }

        /// <summary>Caléane, la Rêveuse, présente l'épreuve : un geste et un éclat violet, si elle n'est pas occupée.</summary>
        static void Presenter()
        {
            var c = ChameleonCharacter.Find(CharacterId.Caleane);
            if (!c || c.IsRespawning || c.State != CharacterState.Normal) return;
            c.Visual.PlayOneShot("Magic", 1.2f);
            FxFactory.Pulse(c.Feet, 1.6f, c.Definition.color);
            FxFactory.Burst(FxKind.Sparkle, c.Center + Vector3.up * 0.6f, c.Definition.color, 1f);
        }

        bool Inside(Vector3 p)
        {
            Vector3 d = p - zoneCenter;
            return Mathf.Abs(d.x) <= zoneSize.x * 0.5f && Mathf.Abs(d.y) <= zoneSize.y * 0.5f && Mathf.Abs(d.z) <= zoneSize.z * 0.5f;
        }

        public void Play()
        {
            if (Played) return;
            Played = true;
            seen.Add(Key);
            var roster = CharacterRoster.Load();
            Definition = roster ? roster.Get(featured) : null;
            PowerColor = Definition ? Definition.color : Color.white;
            PowerName = Definition ? $"{Definition.power.name} de {Definition.displayName}" : "";
            History.Add(this);
            StartCoroutine(Run());
        }

        const float TrailerLength = 5.2f, GhostAt = 1.5f, SkipAfter = 0.8f, ShotFov = 40f, WideDistance = 10.5f, CloseDistance = 7f, MaxDistance = 17f;

        /// <summary>
        /// Deux plans liés sans coupe : l'épreuve en tournant autour, puis la silhouette et le geste. L'axe est celui de la caméra de
        /// jeu : on regarde toujours du même côté, personne n'est désorienté.
        /// </summary>
        TrailerCamera Film(Vector3 demo)
        {
            var cam = Camera.main;
            if (!cam) return null;
            Vector3 axis = -cam.transform.forward;
            axis.y = 0f;
            axis = axis.sqrMagnitude > 0.01f ? axis.normalized : Vector3.back;
            // on vise un peu sous le sujet : il se pose dans le haut de l'image, au-dessus de la carte
            float wide = WideDistance;
            foreach (var r in glow) if (r) wide = Mathf.Max(wide, r.bounds.size.magnitude * 1.9f);       // gros obstacle : on recule pour le voir entier
            wide = Mathf.Min(wide, MaxDistance);
            float close = Mathf.Max(CloseDistance, wide * 0.62f);
            Vector3 subject = FocusPoint + Vector3.down * 0.5f, hero = demo + Vector3.ClampMagnitude((FocusPoint - demo) * 0.35f, 1.5f) + Vector3.down * 0.35f;
            if ((FocusPoint - demo).sqrMagnitude > 16f) close = CloseDistance;                             // la silhouette est à l'entrée : plan serré sur elle
            return TrailerCamera.Film(cam, new[]
            {
                new FusionCamera.Key(0f, -26f, 32f, wide, subject, ShotFov),
                new FusionCamera.Key(2.1f, 6f, 26f, wide * 0.85f, subject, ShotFov),
                new FusionCamera.Key(3.3f, 24f, 22f, close, hero, ShotFov),
                new FusionCamera.Key(TrailerLength, 32f, 22f, close * 0.92f, hero, ShotFov),
            }, axis, TrailerLength);
        }

        Vector3 Entrance => zone && zone.checkpoint ? zone.checkpoint.transform.position : ChameleonCharacter.Find(featured) ? ChameleonCharacter.Find(featured).Feet : FocusPoint;
        TrialGhost Spirit() => TrialGhost.Create(ChameleonCharacter.Find(featured), FocusPoint, Entrance, TrailerLength - GhostAt - 0.5f);

        IEnumerator Run()
        {
            Playing = true;
            if (hold) Hold();
            IsTrailer = hold && Camera.main && GroupCamera.Main;
            Presenter();
            TrailerCamera film = null;
            if (IsTrailer) film = Film(TrialGhost.FindStand(ChameleonCharacter.Find(featured), FocusPoint, Entrance, out _, out var demo) ? demo : FocusPoint);
            else if (GroupCamera.Main) GroupCamera.Main.Peek(FocusPoint, duration, cameraPull);
            float length = Length, startedAt = Time.time;
            Started?.Invoke(this);
            AudioManager.Play(Sfx.Teaser, FocusPoint);
            Opening();
            float t = 0f;
            bool shook = false;
            while (t < length)
            {
                t += Time.deltaTime;
                if (IsTrailer && !Ghost && t > GhostAt && t < GhostAt + 0.2f) Ghost = Spirit();
                if (IsTrailer && t > SkipAfter && skipAskedAt > startedAt + SkipAfter * 0.5f && length - t > 0.8f)
                {
                    length = t + 0.75f;                                      // passé : la caméra revient tout de suite, en douceur
                    if (film) film.CutShort();
                    if (Ghost) Destroy(Ghost.gameObject);
                    Skipped = true;
                }
                if (held.Count > 0 && t > length - 0.35f) LetGo();            // la caméra finit son retour
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7f);
                float envelope = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((length - t) / 0.6f);
                foreach (var r in glow) if (r) MaterialLibrary.SetEmission(r, PowerColor * (0.15f + 0.6f * pulse) * envelope);
                if (style == Style.Fissures && !shook && t > length * 0.25f) { shook = true; Aftershock(); }
                yield return null;
            }
            foreach (var r in glow) if (r) MaterialLibrary.SetEmission(r, Color.black);
            LetGo();
            Playing = false;
        }

        /// <summary>Animation d'environnement propre à chaque style (variée d'une épreuve à l'autre).</summary>
        void Opening()
        {
            Vector3 p = FocusPoint;
            switch (style)
            {
                case Style.Lueur:
                    FxFactory.Pulse(p + Vector3.up * 0.1f, 2.6f, PowerColor);
                    FxFactory.Burst(FxKind.Sparkle, p + Vector3.up, PowerColor, 1.2f);
                    break;
                case Style.Attaque:
                    var guardian = focus ? focus.GetComponentInParent<StoneGuardian>() : null;
                    if (guardian) guardian.Glare(duration);
                    GroupCamera.Shake(0.12f, 0.35f);
                    FxFactory.Burst(FxKind.Dust, p, new Color(0.7f, 0.6f, 0.5f), 1.6f);
                    FxFactory.Pulse(p + Vector3.up * 0.1f, 3.4f, new Color(1f, 0.35f, 0.2f));
                    AudioManager.Play(Sfx.Rumble, p);
                    break;
                case Style.Revelation:
                    FxFactory.Pulse(p + Vector3.up * 0.1f, 4f, PowerColor);
                    FxFactory.Burst(FxKind.Sparkle, p + Vector3.up * 0.8f, PowerColor, 1.8f);
                    FxFactory.Burst(FxKind.Mist, p, PowerColor, 1.2f);
                    break;
                case Style.Fissures:
                    FxFactory.Burst(FxKind.Dust, p, new Color(0.65f, 0.55f, 0.45f), 1.4f);
                    AudioManager.Play(Sfx.Crack, p);
                    GroupCamera.Shake(0.07f, 0.25f);
                    break;
            }
        }

        void Aftershock()
        {
            FxFactory.Burst(FxKind.Dust, FocusPoint + Vector3.right * 0.8f, new Color(0.65f, 0.55f, 0.45f), 1.1f);
            AudioManager.Play(Sfx.Crumble, FocusPoint);
            GroupCamera.Shake(0.05f, 0.2f);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.4f);
            Gizmos.DrawWireCube(zoneCenter, zoneSize);
            Gizmos.DrawLine(zoneCenter, FocusPoint);
        }
    }
}
