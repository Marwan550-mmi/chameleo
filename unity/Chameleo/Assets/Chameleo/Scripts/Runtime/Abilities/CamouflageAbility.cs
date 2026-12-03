using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Camouflage commun, à énergie limitée (décembre 2026) : actif tant que le bouton est maintenu ET que la jauge n'est pas vide.
    /// La jauge se vide pendant le camouflage (pleine : <see cref="GameplayTuning.CamouflageCapacity"/> s), se recharge après un court
    /// délai ; vide, le camouflage tombe et ne revient qu'une fois la jauge remontée (pas d'activations répétées abusives).
    /// Ralentit et rend invisible aux ennemis.
    /// </summary>
    public class CamouflageAbility : MonoBehaviour
    {
        ChameleonCharacter owner;
        bool wasOn, lowSignalled;
        float rechargeAt;
        const float BlendIn = 0.35f, BlendOut = 0.2f, Threshold = 0.9f;

        public float Amount { get; private set; }
        public bool IsCamouflaged => Amount >= Threshold;
        /// <summary>Énergie restante, de 0 à 1.</summary>
        public float Energy { get; private set; } = 1f;
        /// <summary>Jauge épuisée : il faut attendre qu'elle remonte avant de se camoufler de nouveau.</summary>
        public bool Locked { get; private set; }
        public bool IsLow => Energy < GameplayTuning.CamouflageLow;
        public Color EnvironmentColor => CamouflageTint.ColorAt(owner ? owner.Feet : Vector3.zero);

        public void Init(ChameleonCharacter character) => owner = character;

        public void Tick(bool held, float dt)
        {
            bool on = held && !Locked && Energy > 0f;
            if (on && !wasOn)
            {
                AudioManager.Play(Sfx.Camouflage, owner.Center, 0.6f);
                FxFactory.Burst(FxKind.Leaves, owner.Center, EnvironmentColor);
            }
            else if (!on && wasOn && Amount > 0.5f)
                FxFactory.Burst(FxKind.Dust, owner.Center, EnvironmentColor, 0.5f);       // on réapparaît : petit nuage de couleur
            wasOn = on;

            if (on)
            {
                Energy = Mathf.Max(0f, Energy - dt / GameplayTuning.CamouflageCapacity);
                rechargeAt = Time.time + GameplayTuning.CamouflageRechargeDelay;
                if (IsLow && !lowSignalled) { lowSignalled = true; GameEvents.RaiseCamouflageLow(owner); }
                if (Energy <= 0f) Exhaust();
            }
            else if (Time.time >= rechargeAt && Energy < 1f)
            {
                Energy = Mathf.Min(1f, Energy + dt / GameplayTuning.CamouflageRechargeTime);
                if (Locked && Energy >= GameplayTuning.CamouflageReactivate) Locked = false;
                if (!IsLow) lowSignalled = false;
            }
            Amount = Mathf.MoveTowards(Amount, on ? 1f : 0f, dt / (on ? BlendIn : BlendOut));
            owner.Motor.SpeedMultiplier = Mathf.Lerp(1f, owner.Stats.camouflageSpeedMultiplier, Amount);
        }

        void Exhaust()
        {
            Locked = true;
            wasOn = false;
            AudioManager.Play(Sfx.UiBack, owner.Center, 0.5f);
            FxFactory.Burst(FxKind.Sparkle, owner.Center + Vector3.up * 0.4f, EnvironmentColor, 0.6f);
            GameEvents.RaiseCamouflageExhausted(owner);
        }

        public void ForceOff()
        {
            Amount = 0f;
            wasOn = false;
            if (owner) owner.Motor.SpeedMultiplier = 1f;
        }

        /// <summary>Jauge pleine (nouveau palier, réapparition, tests).</summary>
        public void Refill() { Energy = 1f; Locked = false; lowSignalled = false; }
    }
}
