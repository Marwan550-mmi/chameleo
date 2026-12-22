using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Point d'accroche de la langue : balancement ou traction vers un point d'arrivée.</summary>
    public class TongueAnchor : MonoBehaviour, ITongueTarget
    {
        public TongueTargetKind kind = TongueTargetKind.Swing;
        [Tooltip("Direction de sortie du balancement (aide automatique)")] public Vector3 swingDirection = Vector3.forward;
        public Transform landingPoint;
        public bool active = true;
        public Renderer highlight;
        /// <summary>Facultatif (posé par l'épreuve) : qui peut encore s'y accrocher. Vide : tout le monde.</summary>
        public Func<ChameleonCharacter, bool> admits;
        /// <summary>Facultatif : courte note sous le cadenas quand l'accroche est fermée à un caméléon (branche du palier 3 : « 2/2 passés »).</summary>
        public Func<string> shutNote;

        public Transform TargetTransform => transform;
        public Vector3 AttachPoint => transform.position;
        public TongueTargetKind TargetKind => kind;
        public Vector3 SwingDirection => swingDirection.sqrMagnitude > 0.001f ? swingDirection.normalized : Vector3.forward;
        public bool CanBeTargetedBy(ChameleonCharacter c) => active && isActiveAndEnabled && (admits == null || admits(c));

        /// <summary>Toutes les accroches actives (repères à l'écran, estompage du décor qui les cache).</summary>
        public static readonly List<TongueAnchor> All = new List<TongueAnchor>();

        void OnEnable() { Registry<ITongueTarget>.Add(this); All.Add(this); }
        void OnDisable() { Registry<ITongueTarget>.Remove(this); All.Remove(this); }

        /// <summary>Distance (bouche → accroche) du caméléon le plus proche, ce caméléon, et s'il est à portée de langue.</summary>
        public float Nearest(out ChameleonCharacter who, out bool inReach)
        {
            who = null;
            inReach = false;
            float best = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                float d = Vector3.Distance(c.Mouth, AttachPoint);
                if (d >= best) continue;
                best = d;
                who = c;
                inReach = d <= c.Stats.tongueRange;
            }
            return best;
        }

        void Update()
        {
            if (!highlight) return;
            Nearest(out var who, out bool near);
            bool closed = !active || (admits != null && who && !admits(who));   // fermée au plus proche : elle s'éteint presque
            // doré (jamais la couleur des cristaux du décor) : il respire doucement de loin et bat vite à portée de langue
            float pulse = closed ? 0.1f : near ? 0.8f + 0.5f * Mathf.Sin(Time.time * 5f) : 0.45f + 0.15f * Mathf.Sin(Time.time * 1.6f);
            MaterialLibrary.SetEmission(highlight, new Color(1f, 0.8f, 0.3f) * pulse * 2.4f);
        }
    }
}
