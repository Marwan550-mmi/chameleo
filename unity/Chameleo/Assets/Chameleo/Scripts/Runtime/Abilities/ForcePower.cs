using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Caléo — Force : contact (1 m), recharge 3 s.</summary>
    public class ForcePower : PowerAbility
    {
        protected override float MissCooldown => 0.5f;

        public IForceInteractable FindTarget()
        {
            Vector3 c = Owner.Center;
            float reach = Settings.range + Owner.Motor.Controller.radius + 0.1f;
            IForceInteractable best = null;
            float bestScore = float.MaxValue;
            foreach (var f in Registry<IForceInteractable>.All)
            {
                if (f == null || !f.IsForceAvailable) continue;
                Vector3 cp = f.ClosestPoint(c);
                float d = Vector3.Distance(c, cp);
                if (d > reach) continue;
                Vector3 flat = Vector3.ProjectOnPlane(cp - c, Vector3.up);
                float angle = flat.sqrMagnitude > 0.001f ? Vector3.Angle(Owner.transform.forward, flat) : 0f;
                float score = d + angle / 90f;
                if (score < bestScore) { bestScore = score; best = f; }
            }
            return best;
        }

        protected override bool Execute()
        {
            var target = FindTarget();
            if (target == null)
            {
                Say("Rien à pousser ici");
                return false;
            }
            Vector3 cp = target.ClosestPoint(Owner.Center);
            Vector3 dir = Vector3.ProjectOnPlane(cp - Owner.Center, Vector3.up);
            dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Owner.transform.forward;
            Owner.FaceTowards(cp);
            if (!target.ApplyForce(Owner, dir)) return false;
            FxFactory.Burst(FxKind.Dust, cp, new Color(0.8f, 0.7f, 0.55f));
            AudioManager.Play(Sfx.Force, cp);
            return true;
        }
    }
}
