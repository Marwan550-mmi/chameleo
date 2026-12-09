using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Souche creuse : un coup de Force de Caléo la fait résonner comme un tambour. Le bruit attire les créatures qui écoutent
    /// (serpent sentinelle) vers la souche pendant quelques secondes : une diversion pour faire passer l'équipe. Indestructible.
    /// </summary>
    public class HollowStump : MonoBehaviour, IForceInteractable
    {
        public Collider body;
        [Tooltip("Partie qui rebondit au coup (couronne de la souche)")] public Transform top;
        [Tooltip("Portée du bruit (m)")] public float loudness = 16f;
        [Tooltip("Délai avant de pouvoir refrapper (s)")] public float rearm = 3f;

        static readonly Color SoundColor = new Color(1f, 0.78f, 0.38f);
        float readyAt, bounce;
        Vector3 topScale = Vector3.one;

        public int Hits { get; private set; }
        public float LastHitTime { get; private set; } = -99f;
        public bool IsForceAvailable => Time.time >= readyAt;
        public Vector3 ClosestPoint(Vector3 from) => body ? body.ClosestPoint(from) : transform.position;

        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);
        void Start() { if (top) topScale = top.localScale; }

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (!IsForceAvailable) return false;
            readyAt = Time.time + rearm;
            Hits++;
            LastHitTime = Time.time;
            bounce = 1f;
            Vector3 p = transform.position + Vector3.up * 0.6f;
            AudioManager.Play(Sfx.Drum, p);
            FxFactory.Pulse(transform.position + Vector3.up * 0.1f, 3.5f, SoundColor);       // l'onde sonore se voit
            FxFactory.Pulse(transform.position + Vector3.up * 0.1f, 6f, SoundColor * 0.8f);
            FxFactory.Burst(FxKind.Leaves, p + Vector3.up * 0.6f, new Color(0.55f, 0.7f, 0.3f));
            Noise.Emit(transform.position, loudness, by);
            return true;
        }

        void Update()
        {
            if (!top || bounce <= 0f) return;
            bounce = Mathf.Max(0f, bounce - Time.deltaTime * 2.5f);
            float s = 1f + Mathf.Sin(bounce * Mathf.PI * 3f) * 0.12f * bounce;
            top.localScale = new Vector3(topScale.x * s, topScale.y / s, topScale.z * s);
        }
    }
}
