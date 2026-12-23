using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Anneau voilé (palier 5 des chutes, décembre 2026) : les embruns cachent l'anneau de la tyrolienne. Le prisme de Caléane dissipe
    /// la brume pour de bon ; Caléon peut alors y lancer sa langue.
    /// </summary>
    public class VeiledRing : MonoBehaviour, IRevealable
    {
        public ZiplineStation station;
        public Color color = new Color(0.66f, 0.38f, 0.98f);
        ParticleSystem mist;

        public bool Veiled => station && station.veiled;

        void Awake()
        {
            if (!station) return;
            station.veiled = true;
            if (station.ringRenderer) station.ringRenderer.enabled = false;
        }

        void Start()
        {
            if (!Veiled) return;
            mist = FxFactory.CreateLoop(FxKind.Mist, transform, new Color(0.92f, 0.95f, 1f, 0.22f), 0.4f);
            mist.transform.position = transform.position;
            var shape = mist.shape;
            shape.scale = Vector3.one * 1.1f;
            mist.Play();
        }

        void OnEnable() => Registry<IRevealable>.Add(this);
        void OnDisable() => Registry<IRevealable>.Remove(this);

        public Vector3 RevealPosition => transform.position;
        public bool IsRevealRelevant => isActiveAndEnabled && Veiled;
        /// <summary>Passe devant le serpent caché voisin : le prisme ne montre qu'un indice à la fois, et l'équipe attend celui-ci.</summary>
        public int RevealPriority => 8;

        public void Reveal(float duration, ChameleonCharacter by) => Unveil();

        public void Unveil()
        {
            if (!Veiled) return;
            station.veiled = false;
            if (station.ringRenderer) station.ringRenderer.enabled = true;
            if (mist) mist.Stop();
            FxFactory.Burst(FxKind.Sparkle, transform.position, color, 1.4f);
            AudioManager.Play(Sfx.Reveal, transform.position);
        }
    }
}
