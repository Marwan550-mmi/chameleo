using System.Collections;
using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Pont de corde détendu : Caléo (Force, au contact du treuil) le tend ; il devient praticable.</summary>
    public class WinchBridge : MonoBehaviour, IForceInteractable
    {
        public Collider winch;
        public Transform bridge;
        public Collider[] deck = new Collider[0];
        public Vector3 slack = new Vector3(0f, -2.8f, 0f);
        public bool IsTight { get; private set; }
        bool moving;
        Vector3 rest;

        public bool IsForceAvailable => !IsTight && !moving;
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
            if (by.Id != CharacterId.Caleo || !IsForceAvailable) return false;
            StartCoroutine(Tighten());
            return true;
        }

        IEnumerator Tighten()
        {
            moving = true;
            AudioManager.Play(Sfx.LogRoll, transform.position);
            Vector3 from = bridge.position;
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                bridge.position = Vector3.Lerp(from, rest, Mathf.SmoothStep(0f, 1f, t / 1.4f));
                yield return null;
            }
            bridge.position = rest;
            foreach (var c in deck) if (c) c.enabled = true;
            moving = false;
            IsTight = true;
            GameEvents.Notify("Caléo tend le pont de corde : traversez entre deux rafales !", new Color(1f, 0.6f, 0.2f));
        }

        public void ForceTight() { StopAllCoroutines(); bridge.position = rest; foreach (var c in deck) if (c) c.enabled = true; IsTight = true; moving = false; }
    }
}
