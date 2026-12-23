using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>Nénuphar-piège : noircit au contact, déséquilibre le caméléon puis s'enfonce ; il remonte après quelques secondes.</summary>
    public class LilyPadTrap : MonoBehaviour, IDanger
    {
        public Renderer pad;
        public Collider padCollider;
        public float blackenTime = 0.25f, sinkDelay = 0.4f, recoverTime = 4.5f;
        float triggeredAt = -1f;
        bool sunk;
        Vector3 rest;
        Quaternion restRot;
        Color baseColor = new Color(0.35f, 0.7f, 0.3f);
        public int TriggerCount { get; private set; }
        public bool IsBlack => triggeredAt >= 0f && Time.time - triggeredAt >= blackenTime;

        public Vector3 DangerPosition => transform.position;
        public bool IsDangerActive => isActiveAndEnabled && triggeredAt < 0f;
        public string DangerLabel => "Nénuphar fragile";

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        void Start()
        {
            rest = transform.localPosition;
            restRot = transform.localRotation;
            if (pad && pad.sharedMaterial && pad.sharedMaterial.HasProperty("_BaseColor")) baseColor = pad.sharedMaterial.GetColor("_BaseColor");
        }

        void Update()
        {
            if (triggeredAt < 0f)
            {
                foreach (var c in ChameleonCharacter.All)
                    if (CharacterQuery.StandsOn(c, transform)) { Trigger(c); break; }
                return;
            }
            float t = Time.time - triggeredAt;
            if (pad) MaterialLibrary.SetColor(pad, Color.Lerp(baseColor, new Color(0.04f, 0.04f, 0.05f), t / blackenTime));
            if (!sunk && t >= sinkDelay)
            {
                sunk = true;
                foreach (var c in ChameleonCharacter.All)
                {
                    if (!CharacterQuery.StandsOn(c, transform) && Vector3.Distance(c.Feet, transform.position) > 1.4f) continue;
                    Vector3 side = Random.insideUnitSphere;
                    side.y = 0f;
                    c.Motor.Velocity = side.normalized * 1.2f + Vector3.up * 2.5f;   // perd l'équilibre
                    c.Visual.Hurt();
                }
                if (padCollider) padCollider.enabled = false;
                AudioManager.Play(Sfx.Splash, transform.position, 0.7f);
            }
            if (sunk)
            {
                float k = Mathf.Clamp01((t - sinkDelay) / 0.5f);
                transform.localPosition = rest + Vector3.down * 0.45f * k;
                transform.localRotation = restRot * Quaternion.Euler(22f * k, 0f, 10f * k);
            }
            if (t >= recoverTime) ResetPad();
        }

        void Trigger(ChameleonCharacter c)
        {
            triggeredAt = Time.time;
            TriggerCount++;
            AudioManager.Play(Sfx.Crack, transform.position, 0.6f);           // il noircit et craque : pas besoin de texte
        }

        public void ResetPad()
        {
            triggeredAt = -1f;
            sunk = false;
            transform.localPosition = rest;
            transform.localRotation = restRot;
            if (padCollider) padCollider.enabled = true;
            if (pad) MaterialLibrary.SetColor(pad, baseColor);
        }

        public void Anticipate(float duration, ChameleonCharacter by) { }                 // l'anneau et la pastille viennent de la Vigilance
        public bool Threatens(Vector3 position, float horizon) => false;
    }
}
