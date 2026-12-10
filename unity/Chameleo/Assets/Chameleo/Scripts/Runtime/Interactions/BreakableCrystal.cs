using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Cristal fragile : Caléo le brise d'un coup de Force (prévu pour la map 3).</summary>
    public class BreakableCrystal : MonoBehaviour, IForceInteractable
    {
        public Collider mainCollider;
        public Color color = new Color(0.6f, 0.8f, 1f);
        [Tooltip("Coups de Force nécessaires (1 = cède au premier coup) ; chaque coup qui ne suffit pas fissure et secoue le cristal")]
        public int strength = 1;
        public bool IsBroken { get; private set; }
        public int HitsTaken { get; private set; }
        public int HitsLeft => Mathf.Max(0, strength - HitsTaken);
        public event Action<BreakableCrystal> Cracked;
        public event Action<BreakableCrystal> Broken;

        public bool IsForceAvailable => !IsBroken;
        public Vector3 ClosestPoint(Vector3 from) => mainCollider ? mainCollider.ClosestPoint(from) : transform.position;
        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (IsBroken || by.Id != CharacterId.Caleo) return false;
            HitsTaken++;
            if (HitsTaken < strength)
            {
                FxFactory.Burst(FxKind.Dust, ClosestPoint(by.Center), color, 1.2f);
                FxFactory.Burst(FxKind.Sparkle, ClosestPoint(by.Center) + Vector3.up * 0.5f, color, 1f);
                AudioManager.Play(Sfx.Crack, transform.position);
                GroupCamera.Shake(0.1f, 0.2f);
                StartCoroutine(Shudder());
                Cracked?.Invoke(this);
                return true;
            }
            IsBroken = true;
            GroupCamera.Shake(0.16f, 0.3f);
            FxFactory.Burst(FxKind.Sparkle, transform.position + Vector3.up, color, 2f);
            AudioManager.Play(Sfx.Force, transform.position);
            Broken?.Invoke(this);
            gameObject.SetActive(false);
            return true;
        }

        /// <summary>Le cristal encaisse le coup : il tremble un instant (réaction physique visible).</summary>
        IEnumerator Shudder()
        {
            Vector3 home = transform.position;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                transform.position = home + UnityEngine.Random.insideUnitSphere * 0.06f * (1f - t / 0.35f);
                yield return null;
            }
            transform.position = home;
        }
    }
}
