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

        public Transform TargetTransform => transform;
        public Vector3 AttachPoint => transform.position;
        public TongueTargetKind TargetKind => kind;
        public Vector3 SwingDirection => swingDirection.sqrMagnitude > 0.001f ? swingDirection.normalized : Vector3.forward;
        public bool CanBeTargetedBy(ChameleonCharacter c) => active && isActiveAndEnabled;

        void OnEnable() => Registry<ITongueTarget>.Add(this);
        void OnDisable() => Registry<ITongueTarget>.Remove(this);

        void Update()
        {
            if (!highlight) return;
            bool near = false;
            foreach (var c in ChameleonCharacter.All)
                if (Vector3.Distance(c.Mouth, AttachPoint) <= c.Stats.tongueRange) { near = true; break; }
            float pulse = near && active ? 0.6f + 0.4f * Mathf.Sin(Time.time * 5f) : 0.1f;
            MaterialLibrary.SetEmission(highlight, new Color(1f, 0.85f, 0.4f) * pulse * 2f);
        }
    }
}
