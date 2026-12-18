using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Levier : activé à la langue (tous) ou à la Force (levier lourd, Caléo seul).</summary>
    public class Lever : MonoBehaviour, ITongueTarget, ITongueReactive, IForceInteractable
    {
        public bool heavy;
        public Transform handle;
        public bool IsOn { get; private set; }
        public event Action<bool> Toggled;
        /// <summary>Facultatif (posé par l'épreuve) : qui peut l'actionner à la langue. Vide : tout le monde.</summary>
        public Func<ChameleonCharacter, bool> admits;

        public Transform TargetTransform => transform;
        public Vector3 AttachPoint => handle ? handle.position : transform.position + Vector3.up;
        public TongueTargetKind TargetKind => TongueTargetKind.Lever;
        public bool CanBeTargetedBy(ChameleonCharacter c) => !heavy && (admits == null || admits(c));
        public bool IsForceAvailable => true;
        public Vector3 ClosestPoint(Vector3 from) => AttachPoint;

        void OnEnable() { Registry<ITongueTarget>.Add(this); Registry<IForceInteractable>.Add(this); }
        void OnDisable() { Registry<ITongueTarget>.Remove(this); Registry<IForceInteractable>.Remove(this); }

        public void Toggle()
        {
            IsOn = !IsOn;
            if (handle) handle.localRotation = Quaternion.Euler(IsOn ? -35f : 35f, 0f, 0f);
            AudioManager.Play(Sfx.Plate, transform.position);
            Toggled?.Invoke(IsOn);
        }

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (by.Id != CharacterId.Caleo) return false;
            Toggle();
            return true;
        }

        public void OnTongueAttached(TongueAbility tongue) => Toggle();
        public void OnTongueReleased(TongueAbility tongue) { }
        public bool RequestRelease(TongueAbility tongue) => true;
    }
}
