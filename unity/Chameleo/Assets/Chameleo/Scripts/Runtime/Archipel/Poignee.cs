using System;
using System.Collections.Generic;
using Chameleo.Canopee;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>Nœud de corde que l'on tient avec la langue, tant qu'on ne la relâche pas ; il peut être réservé à un caméléon.</summary>
    public class Poignee : MonoBehaviour, ITongueTarget, ITongueReactive
    {
        public bool available = true;
        [Tooltip("Réservé à un seul caméléon")] public bool personal;
        public CharacterId owner;
        public Renderer[] glow = Array.Empty<Renderer>();
        public Color color = new Color(1f, 0.8f, 0.3f);
        readonly List<TongueAbility> holders = new List<TongueAbility>();

        public ChameleonCharacter Holder => holders.Count > 0 ? holders[0].Owner : null;
        public bool IsHeld => holders.Count > 0;
        public Transform TargetTransform => transform;
        public Vector3 AttachPoint => transform.position;
        public TongueTargetKind TargetKind => TongueTargetKind.Ring;
        public bool CanBeTargetedBy(ChameleonCharacter c) =>
            available && isActiveAndEnabled && (!personal || c.Id == owner) && (Holder == null || Holder == c);

        void OnEnable() => Registry<ITongueTarget>.Add(this);
        void OnDisable() => Registry<ITongueTarget>.Remove(this);
        public void OnTongueAttached(TongueAbility tongue) { if (!holders.Contains(tongue)) holders.Add(tongue); }
        public void OnTongueReleased(TongueAbility tongue) => holders.Remove(tongue);
        public bool RequestRelease(TongueAbility tongue) => true;

        void Update()
        {
            holders.RemoveAll(t => !t || !t.IsAttached || !ReferenceEquals(t.Target, this));
            Cue.Glow(glow, IsHeld ? color * 1.3f : available ? color * (0.25f + 0.75f * Cue.Breath(4f)) : Color.black);
        }
    }
}
