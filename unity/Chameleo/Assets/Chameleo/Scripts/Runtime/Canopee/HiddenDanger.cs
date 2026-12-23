using System;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>Danger que la Vigilance de Caléa dévoile (piège endormi, point de chute, mauvais chemin).</summary>
    public class HiddenDanger : MonoBehaviour, IDanger
    {
        public string label = "Danger";
        public bool armed = true;
        public Func<Vector3, float, bool> threatens;
        public float KnownUntil { get; private set; } = -1f;
        public bool IsKnown => Time.time < KnownUntil;
        public Vector3 DangerPosition => transform.position;
        public bool IsDangerActive => armed && isActiveAndEnabled;
        public string DangerLabel => label;
        public void Anticipate(float duration, ChameleonCharacter by) => KnownUntil = Time.time + duration;
        public bool Threatens(Vector3 position, float horizon) => IsDangerActive && threatens != null && threatens(position, horizon);
        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);
    }
}
