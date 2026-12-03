using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Caléon — Bouclier : rayon 2 m, 1 coup absorbé, 4 s, recharge 15 s.</summary>
    public class ShieldPower : PowerAbility
    {
        ShieldPool pool;
        public ChameleonCharacter LastProtectedAlly { get; private set; }

        protected override bool Execute()
        {
            pool = new ShieldPool { guardian = Owner, hits = Mathf.Max(1, Settings.hits), until = Time.time + Settings.duration };
            Owner.ApplyShield(pool);
            LastProtectedAlly = NearestAlly();
            if (LastProtectedAlly)
            {
                LastProtectedAlly.ApplyShield(pool);
                AffectionGauge.Add(3f, Owner);
            }
            AudioManager.Play(Sfx.ShieldUp, Owner.Center);
            FxFactory.Pulse(Owner.Feet + Vector3.up * 0.05f, Settings.range + 0.5f, Owner.Definition.color);   // la bulle s'ouvre : bien visible
            return true;
        }

        public ChameleonCharacter NearestAlly()
        {
            ChameleonCharacter best = null;
            float bestD = Settings.range;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c == Owner || c.IsRespawning) continue;
                float d = Vector3.Distance(c.Center, Owner.Center);
                if (d <= bestD) { bestD = d; best = c; }
            }
            return best;
        }

        protected override void OnEnd()
        {
            pool?.End();
            pool = null;
        }
    }
}
