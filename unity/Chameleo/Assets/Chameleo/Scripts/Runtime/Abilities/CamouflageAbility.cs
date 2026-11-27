using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Camouflage commun : actif tant que le bouton est maintenu. Ralentit et rend invisible aux ennemis.</summary>
    public class CamouflageAbility : MonoBehaviour
    {
        ChameleonCharacter owner;
        bool wasHeld;
        const float BlendIn = 0.25f, BlendOut = 0.15f, Threshold = 0.9f;

        public float Amount { get; private set; }
        public bool IsCamouflaged => Amount >= Threshold;
        public Color EnvironmentColor => CamouflageTint.ColorAt(owner ? owner.Feet : Vector3.zero);

        public void Init(ChameleonCharacter character) => owner = character;

        public void Tick(bool held, float dt)
        {
            if (held && !wasHeld)
            {
                AudioManager.Play(Sfx.Camouflage, owner.Center, 0.6f);
                FxFactory.Burst(FxKind.Leaves, owner.Center, EnvironmentColor);
            }
            wasHeld = held;
            Amount = Mathf.MoveTowards(Amount, held ? 1f : 0f, dt / (held ? BlendIn : BlendOut));
            owner.Motor.SpeedMultiplier = Mathf.Lerp(1f, owner.Stats.camouflageSpeedMultiplier, Amount);
        }

        public void ForceOff()
        {
            Amount = 0f;
            wasHeld = false;
            if (owner) owner.Motor.SpeedMultiplier = 1f;
        }
    }
}
