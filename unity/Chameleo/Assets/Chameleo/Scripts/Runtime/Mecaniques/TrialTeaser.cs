using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Présentation courte d'une épreuve, sur la télé uniquement : quand l'équipe arrive, la caméra montre l'élément clé (sans
    /// perdre l'équipe), l'élément s'illumine de la couleur du pouvoir attendu, un motif sonore court retentit et une carte
    /// (portrait + pouvoir + une phrase) dit quel pouvoir sert ici et pourquoi. Pas de pause, pas de tutoriel : ≈ 3 s, une seule fois.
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
                if (zone.IsStarted && !zone.IsComplete && zone.Elapsed >= afterStart) Play();
                return;
            }
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsRespawning && Inside(c.Feet)) { Play(); return; }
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
            Started?.Invoke(this);
            if (GroupCamera.Main) GroupCamera.Main.Peek(FocusPoint, duration, cameraPull);
            AudioManager.Play(Sfx.Teaser, FocusPoint);
            Opening();
            float t = 0f;
            bool shook = false;
            while (t < duration)
            {
                t += Time.deltaTime;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7f);
                float envelope = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((duration - t) / 0.6f);
                foreach (var r in glow) if (r) MaterialLibrary.SetEmission(r, PowerColor * (0.4f + 1.6f * pulse) * envelope);
                if (style == Style.Fissures && !shook && t > duration * 0.25f) { shook = true; Aftershock(); }
                yield return null;
            }
            foreach (var r in glow) if (r) MaterialLibrary.SetEmission(r, Color.black);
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
