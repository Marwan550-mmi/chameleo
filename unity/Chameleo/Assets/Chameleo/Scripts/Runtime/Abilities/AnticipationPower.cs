using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Caléa — Anticiper le danger : rayon 8 m, 5 s, recharge 10 s.</summary>
    public class AnticipationPower : PowerAbility
    {
        public int LastDetectedCount { get; private set; }

        protected override bool Execute()
        {
            int count = 0;
            foreach (var d in Registry<IDanger>.All)
            {
                if (d == null || !d.IsDangerActive) continue;
                if (Vector3.Distance(d.DangerPosition, Owner.Center) > Settings.range) continue;
                d.Anticipate(Settings.duration, Owner);
                count++;
            }
            LastDetectedCount = count;
            FxFactory.Pulse(Owner.Feet, Settings.range, Owner.Definition.color);
            AudioManager.Play(Sfx.Anticipate, Owner.Center);
            GameEvents.RaisePowerHit(Owner, PowerType.Anticipation, count);
            Say(count > 0 ? $"Attention ! {count} danger{(count > 1 ? "s" : "")}" : "Rien à signaler");
            return true;
        }
    }
}
