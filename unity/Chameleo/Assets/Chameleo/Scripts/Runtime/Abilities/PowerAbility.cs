using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Pouvoir spécial : recharge comptée depuis l'activation, durée d'effet, retour visuel.</summary>
    public abstract class PowerAbility : MonoBehaviour
    {
        public ChameleonCharacter Owner { get; private set; }
        public PowerSettings Settings { get; private set; }
        public float CooldownRemaining { get; protected set; }
        public float ActiveRemaining { get; protected set; }
        public bool IsActive => ActiveRemaining > 0f;
        public bool IsReady => CooldownRemaining <= 0f && !IsActive;
        public float CooldownNormalized => Settings != null && Settings.cooldown > 0f ? Mathf.Clamp01(CooldownRemaining / Settings.cooldown) : 0f;
        public int UseCount { get; private set; }
        public event Action Activated;
        public event Action Ended;

        protected virtual float MissCooldown => 0.75f;

        /// <summary>
        /// Le pouvoir « appelle » son joueur : quelque chose que lui seul peut percevoir ou révéler est à portée et n'a pas encore été
        /// montré à l'équipe. La manette s'illumine et vibre une fois, un signe apparaît au-dessus de sa tête à la télé (sans dire quoi).
        /// </summary>
        public virtual bool Senses => false;
        protected virtual bool CanSense => false;

        public void Init(ChameleonCharacter owner, PowerSettings settings)
        {
            Owner = owner;
            Settings = settings;
            if (CanSense && owner && !owner.GetComponent<PowerCallCue>()) owner.gameObject.AddComponent<PowerCallCue>().Init(this);
        }

        public bool TryActivate()
        {
            if (!IsReady) return false;
            if (!Execute())
            {
                CooldownRemaining = MissCooldown;
                return false;
            }
            UseCount++;
            ActiveRemaining = Settings.duration;
            CooldownRemaining = Settings.cooldown;
            Owner.Visual.PlayOneShot(Owner.Definition.powerClip, 0.9f);
            GameEvents.RaisePowerUsed(Owner, Settings.type);
            Activated?.Invoke();
            return true;
        }

        public void Tick(float dt)
        {
            if (CooldownRemaining > 0f) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - dt);
            if (ActiveRemaining <= 0f) return;
            ActiveRemaining -= dt;
            OnActiveTick(dt);
            if (ActiveRemaining <= 0f)
            {
                ActiveRemaining = 0f;
                OnEnd();
                Ended?.Invoke();
            }
        }

        /// <summary>Remet le pouvoir à zéro (tests, nouvelle partie).</summary>
        public void ResetCooldown() { CooldownRemaining = 0f; ActiveRemaining = 0f; }

        protected abstract bool Execute();
        protected virtual void OnActiveTick(float dt) { }
        protected virtual void OnEnd() { }

        protected void Say(string text) => WorldBubble.Say(Owner, text, 1.8f);
    }
}
