using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Rondin ou bloc lourd : seul un personnage fort (Caléo) peut le déplacer.</summary>
    public class PushableLog : MonoBehaviour, IForceInteractable
    {
        public Vector3 pushDirection = Vector3.forward;
        public float pushDistance = 3.5f;
        public float rollDuration = 1.4f;
        public float radius = 0.8f;
        [Tooltip("Après la poussée, le rondin tombe à l'eau et dérive")] public bool fallsInWater;
        public float waterLevel;
        public Vector3 driftVelocity = new Vector3(1.6f, 0f, 0f);
        public Collider mainCollider;

        public bool IsCleared { get; private set; }
        public bool IsMoving { get; private set; }
        public event Action<PushableLog> Cleared;
        readonly Dictionary<ChameleonCharacter, float> heavyHint = new Dictionary<ChameleonCharacter, float>();

        public bool IsForceAvailable => !IsCleared && !IsMoving;
        public Vector3 ClosestPoint(Vector3 from) => mainCollider ? mainCollider.ClosestPoint(from) : transform.position;

        /// <summary>Point où Caléo doit se placer pour pousser.</summary>
        public Vector3 PushStand => transform.position - pushDirection.normalized * (radius + 0.55f);

        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (by.Id != CharacterId.Caleo) { TooHeavy(by); return false; }
            if (!IsForceAvailable) return false;
            StartCoroutine(Roll());
            return true;
        }

        void TooHeavy(ChameleonCharacter c)
        {
            if (heavyHint.TryGetValue(c, out float until) && Time.time < until) return;
            heavyHint[c] = Time.time + 4f;
            WorldBubble.Show(c.transform, "Trop lourd… Caléo ?", Color.white, 2.2f);
            StartCoroutine(Wiggle());
        }

        IEnumerator Wiggle()
        {
            Vector3 p = transform.position;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                transform.position = p + pushDirection.normalized * Mathf.Sin(t * 60f) * 0.03f;
                yield return null;
            }
            transform.position = p;
        }

        void Update()
        {
            if (IsCleared || IsMoving) return;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.Id == CharacterId.Caleo || c.State != CharacterState.Normal) continue;
                Vector3 cp = ClosestPoint(c.Center);
                if (Vector3.Distance(cp, c.Center) > c.Motor.Controller.radius + 0.25f) continue;
                if (Vector3.Dot(CharacterMotor.InputToWorld(c.CurrentInput.move), cp - c.Center) > 0.1f) TooHeavy(c);
            }
        }

        IEnumerator Roll()
        {
            IsMoving = true;
            AudioManager.Play(Sfx.LogRoll, transform.position);
            Vector3 dir = pushDirection.normalized;
            Vector3 axis = Vector3.Cross(Vector3.up, dir);
            Vector3 start = transform.position, end = start + dir * pushDistance;
            Quaternion r0 = transform.rotation;
            for (float t = 0f; t < rollDuration; t += Time.deltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / rollDuration, 2f);
                transform.position = Vector3.Lerp(start, end, k);
                transform.rotation = Quaternion.AngleAxis(k * pushDistance / radius * Mathf.Rad2Deg, axis) * r0;
                yield return null;
            }
            transform.position = end;
            IsMoving = false;
            IsCleared = true;
            foreach (var o in GetComponentsInChildren<NavMeshObstacle>()) o.enabled = false;
            Cleared?.Invoke(this);
            if (fallsInWater) yield return Drift();
        }

        IEnumerator Drift()
        {
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Vector3 start = transform.position;
            Vector3 fallen = new Vector3(start.x, waterLevel - radius * 0.35f, start.z) + pushDirection.normalized * radius;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(start, fallen, t / 0.5f);
                yield return null;
            }
            FxFactory.Burst(FxKind.Splash, transform.position, Color.white, 1.6f);
            AudioManager.Play(Sfx.Splash, transform.position);
            for (float t = 0f; t < 7f; t += Time.deltaTime)
            {
                transform.position += driftVelocity * Time.deltaTime + Vector3.down * (t > 5f ? 0.4f * Time.deltaTime : 0f);
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
