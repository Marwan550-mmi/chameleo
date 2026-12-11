using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Présentation courte d'une épreuve, sur la télé uniquement : quand l'équipe arrive, la caméra montre l'élément clé (sans
    /// perdre l'équipe), l'élément s'illumine de la couleur du pouvoir attendu, un motif sonore court retentit et une carte
    /// présentée par Caléane montre qui est utile, le bouton de son pouvoir (selon sa manette) et une phrase très courte.
    /// Elle attend que l'équipe soit posée et au calme, retient les commandes le temps du regard (personne ne tombe pendant que la
    /// caméra est ailleurs) puis rend la main. ≈ 3 s, une seule fois par partie.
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

        public static event Action<TrialTeaser> Started;
        public static readonly List<TrialTeaser> History = new List<TrialTeaser>();
        static readonly HashSet<string> seen = new HashSet<string>();
        /// <summary>Nouvelle partie : les épreuves seront présentées de nouveau.</summary>
        public static void ForgetSeen() => seen.Clear();
        string Key => gameObject.scene.name + ":" + (zone ? zone.index.ToString() : name);

        public bool Played { get; private set; }
        public bool Playing { get; private set; }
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

        void OnDisable() => LetGo();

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

        IEnumerator Run()
        {
            Playing = true;
            if (hold) Hold();
            Presenter();
            Started?.Invoke(this);
            if (GroupCamera.Main) GroupCamera.Main.Peek(FocusPoint, duration, cameraPull);
            AudioManager.Play(Sfx.Teaser, FocusPoint);
            Opening();
            float t = 0f;
            bool shook = false;
            while (t < duration)
            {
                t += Time.deltaTime;
                if (held.Count > 0 && t > duration * 0.8f) LetGo();            // la caméra est déjà sur le retour
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7f);
                float envelope = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((duration - t) / 0.6f);
                foreach (var r in glow) if (r) MaterialLibrary.SetEmission(r, PowerColor * (0.4f + 1.6f * pulse) * envelope);
                if (style == Style.Fissures && !shook && t > duration * 0.25f) { shook = true; Aftershock(); }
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
