using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Rideau de cascade (palier 2 des chutes, décembre 2026) : une chute tombe d'une arche en travers du pont et repousse quiconque
    /// n'est pas à l'abri. Le dôme de Caléon écarte l'eau : tout ce qu'il couvre passe au sec, dans les deux sens.
    /// L'axe Z local est le sens de la progression.
    /// </summary>
    public class SprayCurtain : MonoBehaviour
    {
        const float PushSpeed = 7f, AirPush = 20f, OpenSpeed = 3.5f, OpenScale = 0.16f, SayEvery = 6f;

        public Vector3 size = new Vector3(3.6f, 3.5f, 1.5f);
        [Tooltip("Les deux moitiés de la nappe, pivot sur leur pilier")] public Transform left, right;

        Vector3 leftScale, rightScale;
        float open, nextSay;
        ParticleSystem spray;

        /// <summary>Le dôme a écarté l'eau au moins une fois.</summary>
        public bool EverOpened { get; private set; }
        public bool IsOpen => DomeOver() != null;
        public int Pushes { get; private set; }

        /// <summary>Distance signée au rideau dans le sens de la progression (positive : passé).</summary>
        public float Along(Vector3 p) => Vector3.Dot(p - transform.position, transform.forward);
        public bool HasPassed(ChameleonCharacter c) => Along(c.Feet) > size.z * 0.5f;

        void Awake()
        {
            if (left) leftScale = left.localScale;
            if (right) rightScale = right.localScale;
        }

        void Start()
        {
            spray = FxFactory.CreateLoop(FxKind.Mist, transform, new Color(0.9f, 0.97f, 1f, 0.22f), 0.4f);
            spray.transform.position = transform.position + Vector3.down * (size.y * 0.5f - 0.3f);
            var shape = spray.shape;
            shape.scale = new Vector3(size.x, 0.3f, 1.2f);
            spray.Play();
        }

        ShieldPool DomeOver()
        {
            Vector3 foot = transform.position + Vector3.down * (size.y * 0.5f - 0.5f);
            foreach (var c in ChameleonCharacter.All)
                if (c && c.Shield != null && c.Shield.Covers(foot)) return c.Shield;
            return null;
        }

        void Update()
        {
            bool dome = IsOpen;
            if (dome && !EverOpened)
            {
                EverOpened = true;
                AudioManager.Play(Sfx.Splash, transform.position);
                FxFactory.Opened(transform.position, Level01.PowerColors.Vert);
            }
            open = Mathf.MoveTowards(open, dome ? 1f : 0f, Time.deltaTime * OpenSpeed);
            float k = Mathf.Lerp(1f, OpenScale, Mathf.SmoothStep(0f, 1f, open));
            if (left) left.localScale = new Vector3(leftScale.x * k, leftScale.y, leftScale.z);
            if (right) right.localScale = new Vector3(rightScale.x * k, rightScale.y, rightScale.z);
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || c.IsShielded || !CharacterQuery.InBox(c.Center, transform, size)) continue;
                Vector3 away = transform.forward * (Along(c.Feet) >= 0f ? 1f : -1f);
                if (c.State != CharacterState.Normal) continue;
                if (c.Motor.IsGrounded) c.MoveExternal(c.Feet + away * (PushSpeed * Time.deltaTime), true);
                else c.Motor.Velocity += away * (AirPush * Time.deltaTime);
                Pushes++;
                if (!c.IsHuman || Time.time < nextSay) continue;
                nextSay = Time.time + SayEvery;
                WorldBubble.Say(c, "Ça pousse trop fort !", 1.8f);
            }
        }
    }
}
