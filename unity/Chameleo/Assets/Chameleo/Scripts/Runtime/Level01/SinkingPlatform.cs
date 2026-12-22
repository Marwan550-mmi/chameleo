using System;
using System.Collections;
using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Pierre hexagonale du ruisseau (map 1, palier 1).
    /// Piège : elle s'enfonce sous le poids d'un caméléon, qui tombe dans le ruisseau ; elle remonte ensuite.
    /// Branlante : tant que Caléo ne l'a pas stabilisée (en s'y posant le premier ou par sa Force), elle s'enfonce sous les autres.
    /// </summary>
    public class SinkingPlatform : MonoBehaviour, IForceInteractable
    {
        public Collider surface;
        public Transform visual;
        public bool trap = true;
        public bool needsCaleo;
        [Tooltip("Piège : la pierre tremble ce temps-là avant de s'enfoncer")] public float delay = 0.7f;
        [Tooltip("Pierre à stabiliser : le temps laissé à un autre que Caléo pour en repartir")] public float caleoGrace = 1.2f;
        public float downTime = 3f, depth = 1.3f;
        public Color color = Color.white;

        bool stabilized, down;
        float pressedSince = -1f;
        Vector3 rest;
        Quaternion restRot;

        public bool Stable => !trap && (!needsCaleo || stabilized);
        public bool IsDown => down;
        public event Action<SinkingPlatform> Stabilized;
        public event Action<SinkingPlatform, ChameleonCharacter> Sank;

        public bool IsForceAvailable => needsCaleo && !stabilized && !trap;
        public Vector3 ClosestPoint(Vector3 from) => surface ? surface.ClosestPoint(from) : transform.position;

        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        void Start()
        {
            if (!visual) return;
            rest = visual.position;
            restRot = visual.rotation;
        }

        ChameleonCharacter Standing(bool ignoreCaleo)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c.Motor.IsGrounded || c.Motor.GroundCollider != surface) continue;
                if (ignoreCaleo && c.Id == CharacterId.Caleo) continue;
                return c;
            }
            return null;
        }

        void Update()
        {
            if (down || !surface) return;
            if (needsCaleo && !stabilized && !trap)
            {
                foreach (var c in ChameleonCharacter.All)
                    if (c.Id == CharacterId.Caleo && c.Motor.IsGrounded && c.Motor.GroundCollider == surface) { Stabilize(); break; }
                if (visual && !stabilized) visual.rotation = restRot * Quaternion.Euler(Mathf.Sin(Time.time * 7f) * 2.2f, 0f, Mathf.Cos(Time.time * 5f) * 1.8f);
            }
            bool shaky = trap || (needsCaleo && !stabilized);
            if (!shaky) { pressedSince = -1f; return; }
            var who = Standing(!trap);
            if (!who) { pressedSince = -1f; if (trap && visual) visual.rotation = restRot; return; }
            if (pressedSince < 0f) pressedSince = Time.time;
            float wait = trap ? delay : caleoGrace, held = Time.time - pressedSince;
            if (visual && wait > 0f)                                      // (sans délai, 0 / 0 donnait une rotation invalide) elle tremble de plus en plus : il est encore temps d'en repartir
            {
                float k = Mathf.Clamp01(held / wait) * 4f;
                visual.rotation = restRot * Quaternion.Euler(Mathf.Sin(Time.time * 31f) * k, 0f, Mathf.Cos(Time.time * 27f) * k);
            }
            if (trap ? held >= wait : held > wait) StartCoroutine(Drop(who));        // piège sans délai : il cède à la première image
        }

        public void Stabilize()
        {
            if (stabilized) return;
            stabilized = true;
            if (visual) visual.rotation = restRot;
            FxFactory.Burst(FxKind.Sparkle, transform.position + Vector3.up * 0.6f, color, 1.2f);
            AudioManager.Play(Sfx.Force, transform.position, 0.6f);
            Stabilized?.Invoke(this);
        }

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (!IsForceAvailable || by.Id != CharacterId.Caleo) return false;
            Stabilize();
            return true;
        }

        IEnumerator Drop(ChameleonCharacter who)
        {
            down = true;
            surface.enabled = false;
            Sank?.Invoke(this, who);
            AudioManager.Play(Sfx.Fall, transform.position, 0.7f);
            Vector3 low = rest + Vector3.down * depth;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                if (visual) visual.position = Vector3.Lerp(rest, low, t / 0.3f);
                yield return null;
            }
            yield return new WaitForSeconds(downTime);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                if (visual) visual.position = Vector3.Lerp(low, rest, Mathf.SmoothStep(0f, 1f, t / 0.6f));
                yield return null;
            }
            if (visual) { visual.position = rest; visual.rotation = restRot; }
            surface.enabled = true;
            pressedSince = -1f;
            down = false;
        }

        public void ForceStable() { stabilized = true; if (visual) visual.rotation = restRot; }
    }
}
