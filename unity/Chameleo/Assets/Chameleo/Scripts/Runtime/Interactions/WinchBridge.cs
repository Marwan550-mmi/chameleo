using System.Collections;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Pont abaissé ou détendu (pont de corde de la map 4, pont de pierre de la map 3) : Caléo (Force, au contact du treuil
    /// ou du levier) le remonte ; il devient praticable. Les autres caméléons n'ont pas la force nécessaire.</summary>
    public class WinchBridge : MonoBehaviour, IForceInteractable
    {
        public Collider winch;
        public Transform bridge;
        public Collider[] deck = new Collider[0];
        public Vector3 slack = new Vector3(0f, -2.8f, 0f);
        public float riseTime = 1.4f;
        /// <summary>Treuil encore caché : personne ne peut le tirer (map 3, levier de cristal).</summary>
        public bool Hidden { get; set; }
        public bool IsTight { get; private set; }
        bool moving;
        Vector3 rest;

        public bool IsForceAvailable => !IsTight && !moving && !Hidden;
        public Vector3 ClosestPoint(Vector3 from) => winch ? winch.ClosestPoint(from) : transform.position;
        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        void Start()
        {
            rest = bridge.position;
            bridge.position = rest + slack;
            foreach (var c in deck) if (c) c.enabled = false;
        }

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (!IsForceAvailable) return false;
            if (by.Id != CharacterId.Caleo) { CaleaGuide.Say("trop-lourd", GameText.TooHeavy, GuideKind.Tip, by, 15f); return false; }
            StartCoroutine(Tighten());
            return true;
        }

        IEnumerator Tighten()
        {
            moving = true;
            AudioManager.Play(Sfx.LogRoll, transform.position);
            Vector3 from = bridge.position;
            for (float t = 0f; t < riseTime; t += Time.deltaTime)
            {
                bridge.position = Vector3.Lerp(from, rest, Mathf.SmoothStep(0f, 1f, t / riseTime));
                yield return null;
            }
            bridge.position = rest;
            foreach (var c in deck) if (c) c.enabled = true;
            moving = false;
            IsTight = true;
            FxFactory.Opened(bridge.position, new Color(1f, 0.6f, 0.2f));
        }

        public void ForceTight() { StopAllCoroutines(); bridge.position = rest; foreach (var c in deck) if (c) c.enabled = true; IsTight = true; moving = false; }
    }
}
