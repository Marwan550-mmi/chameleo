using System.Collections;
using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Feuille fragile (map 4, palier 1) : elle bascule sous le poids d'un caméléon, qui tombe ; elle se redresse ensuite.
    /// Caléa la signale (« ! »), les bots l'évitent (UnsafeGround).</summary>
    public class FragileLeaf : MonoBehaviour
    {
        public Collider surface;
        public Transform visual;
        public float delay = 0.3f, downTime = 3f, tilt = 75f;
        float pressedSince = -1f;
        bool dropped;
        Quaternion rest;

        void Start() { if (visual) rest = visual.localRotation; }

        void Update()
        {
            if (dropped || !surface) return;
            bool on = false;
            foreach (var c in ChameleonCharacter.All) if (c.Motor.IsGrounded && c.Motor.GroundCollider == surface) { on = true; break; }
            if (!on) { pressedSince = -1f; return; }
            if (pressedSince < 0f) pressedSince = Time.time;
            if (Time.time - pressedSince > delay) StartCoroutine(Drop());
        }

        IEnumerator Drop()
        {
            dropped = true;
            surface.enabled = false;
            AudioManager.Play(Sfx.Fall, transform.position, 0.7f);
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                if (visual) visual.localRotation = rest * Quaternion.Euler(tilt * t / 0.25f, 0f, 0f);
                yield return null;
            }
            yield return new WaitForSeconds(downTime);
            if (visual) visual.localRotation = rest;
            surface.enabled = true;
            pressedSince = -1f;
            dropped = false;
        }
    }
}
