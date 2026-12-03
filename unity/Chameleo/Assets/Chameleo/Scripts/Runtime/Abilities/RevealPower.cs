using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Caléane — Révéler : rayon 10 m, 3 s, recharge 12 s. Fait briller l'indice le plus proche.</summary>
    public class RevealPower : PowerAbility
    {
        protected override float MissCooldown => 1f;
        public IRevealable LastRevealed { get; private set; }

        public IRevealable FindHint()
        {
            IRevealable best = null;
            float bestScore = float.MaxValue;
            foreach (var r in Registry<IRevealable>.All)
            {
                if (r == null || !r.IsRevealRelevant) continue;
                float d = Vector3.Distance(r.RevealPosition, Owner.Center);
                if (d > Settings.range) continue;
                float score = d - r.RevealPriority * 1.5f;
                if (score < bestScore) { bestScore = score; best = r; }
            }
            return best;
        }

        protected override bool Execute()
        {
            var hint = FindHint();
            FxFactory.Pulse(Owner.Feet, Settings.range, Owner.Definition.color);
            if (hint == null)
            {
                Say("Rien à révéler ici");
                return false;
            }
            hint.Reveal(Settings.duration, Owner);
            LastRevealed = hint;
            AudioManager.Play(Sfx.Reveal, hint.RevealPosition);
            FxFactory.Pulse(Owner.Feet + Vector3.up * 0.05f, 4f, Owner.Definition.color);
            FxFactory.Pulse(hint.RevealPosition, 2.5f, Owner.Definition.color);
            GameEvents.RaisePowerHit(Owner, PowerType.Revelation, 1);
            return true;
        }
    }
}
