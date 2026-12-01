using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>Pont de cristal : il n'existe que tant qu'une de ses plaques est occupée (mécanisme synchronisé de part et d'autre du gouffre).</summary>
    public class HeldBridge : MonoBehaviour
    {
        public PressurePlate[] plates = new PressurePlate[0];
        public Collider[] colliders = new Collider[0];
        public Renderer[] solid = new Renderer[0];
        public GameObject ghost;
        [Tooltip("Pont maintenu sans plaque (palier déjà réussi, tests)")] public bool forcedOn;
        public bool IsActive { get; private set; }

        void Start() => Apply(false);

        void Update()
        {
            bool on = forcedOn;
            foreach (var p in plates) if (p && p.IsPressed) on = true;
            if (on == IsActive) return;
            Apply(on);
            AudioManager.Play(on ? Sfx.Ring : Sfx.Plate, transform.position, 0.7f);
        }

        void Apply(bool on)
        {
            IsActive = on;
            foreach (var c in colliders) if (c) c.enabled = on;
            foreach (var r in solid) if (r) r.enabled = on;
            if (ghost) ghost.SetActive(!on);
        }
    }

    /// <summary>Un passage au-dessus d'un gouffre : balancement (plusieurs accroches) ou traction vers un point d'arrivée.</summary>
    [System.Serializable]
    public class Crossing
    {
        public Transform takeoff, landing;
        public TongueAnchor[] anchors = new TongueAnchor[0];
        public bool grapple;
    }
}
