using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Danger générique signalé par une bulle « ! » quand Caléa l'anticipe.</summary>
    public class DangerMarker : MonoBehaviour, IDanger
    {
        public string label = "Danger";
        public float radius = 1.5f;
        public bool activeDanger = true;
        public Vector3 DangerPosition => transform.position;
        public bool IsDangerActive => activeDanger && isActiveAndEnabled;
        public string DangerLabel => label;
        public float AnticipatedUntil { get; private set; }

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            AnticipatedUntil = Time.time + duration;
            WorldBubble.ShowAlert(transform, duration);
        }

        public bool Threatens(Vector3 position, float horizon) => Vector3.Distance(position, transform.position) < radius;
    }
}
