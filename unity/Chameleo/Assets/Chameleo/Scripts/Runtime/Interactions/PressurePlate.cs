using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Plaque de pression, éventuellement réservée à un personnage.</summary>
    public class PressurePlate : MonoBehaviour
    {
        public bool requireSpecific;
        public CharacterId requiredCharacter;
        public Transform plateTop;
        public Vector2 size = new Vector2(1.6f, 1.6f);
        public Renderer glow;
        public Color activeColor = new Color(0.4f, 1f, 0.5f);

        public bool IsPressed { get; private set; }
        public ChameleonCharacter Presser { get; private set; }
        public event Action<ChameleonCharacter> Pressed;
        public event Action Released;

        float wrongHintUntil;
        Vector3 topRest;

        void Start() { if (plateTop) topRest = plateTop.localPosition; }

        public bool IsOnPlate(ChameleonCharacter c)
        {
            if (c.IsRespawning) return false;
            Vector3 l = transform.InverseTransformPoint(c.Feet);
            return Mathf.Abs(l.x) <= size.x * 0.5f && Mathf.Abs(l.z) <= size.y * 0.5f && l.y > -0.3f && l.y < 0.6f
                   && (c.Motor.IsGrounded || c.State == CharacterState.Rooted);
        }

        public bool Accepts(ChameleonCharacter c) => !requireSpecific || c.Id == requiredCharacter;

        void Update()
        {
            ChameleonCharacter found = null, wrong = null;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!IsOnPlate(c)) continue;
                if (Accepts(c)) { if (found == null || c == Presser) found = c; }
                else wrong = c;
            }
            if (found && !IsPressed)
            {
                IsPressed = true;
                Presser = found;
                AudioManager.Play(Sfx.Plate, transform.position);
                Pressed?.Invoke(found);
            }
            else if (!found && IsPressed)
            {
                IsPressed = false;
                Presser = null;
                AudioManager.Play(Sfx.Plate, transform.position, 0.5f);
                Released?.Invoke();
            }
            if (wrong && !found && Time.time > wrongHintUntil)
            {
                var who = ChameleonCharacter.Find(requiredCharacter);
                WorldBubble.Show(wrong.transform, $"Seul {(who ? who.DisplayName : requiredCharacter.ToString())} peut activer cette plaque", Color.white, 2.5f);
                wrongHintUntil = Time.time + 5f;
            }
            if (plateTop) plateTop.localPosition = Vector3.Lerp(plateTop.localPosition, topRest + (IsPressed ? Vector3.down * 0.07f : Vector3.zero), Time.deltaTime * 10f);
            if (glow) MaterialLibrary.SetEmission(glow, IsPressed ? activeColor * 2.2f : activeColor * 0.15f);
        }
    }
}
