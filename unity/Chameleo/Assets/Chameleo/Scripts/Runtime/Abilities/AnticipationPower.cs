using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caléa — Sixième sens : rayon 8 m, 6 s, recharge 10 s. Elle pressent les dangers cachés (sa manette l'appelle) ; son onde les
    /// montre à toute l'équipe sur la télé : contours lumineux, trajectoires des tirs, piqués annoncés, pierres piégées.
    /// </summary>
    public class AnticipationPower : PowerAbility
    {
        const float DangerMarkRadius = 1.1f, GroundProbe = 6f, KnownFor = 25f;

        readonly Dictionary<IDanger, float> known = new Dictionary<IDanger, float>();   // dangers déjà montrés à l'équipe (et quand)

        protected override bool CanSense => true;

        /// <summary>Sixième sens : un danger actif à portée que l'équipe n'a pas encore vu (Caléa le pressent avant tout le monde).</summary>
        public override bool Senses
        {
            get
            {
                if (!IsReady || !Owner || Settings == null) return false;
                foreach (var d in Registry<IDanger>.All)
                    if (d != null && d.IsDangerActive && !Known(d) && Vector3.Distance(d.DangerPosition, Owner.Center) <= Settings.range) return true;
                return false;
            }
        }

        bool Known(IDanger d) => known.TryGetValue(d, out float at) && Time.time - at < KnownFor;

        public int LastDetectedCount { get; private set; }

        /// <summary>Pied du danger (le contour se pose au sol, même sous un danger en hauteur).</summary>
        static Vector3 Ground(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, GroundProbe, ~0, QueryTriggerInteraction.Ignore) ? hit.point : p;

        protected override bool Execute()
        {
            int count = 0;
            foreach (var d in Registry<IDanger>.All)
            {
                if (d == null || !d.IsDangerActive) continue;
                if (Vector3.Distance(d.DangerPosition, Owner.Center) > Settings.range) continue;
                d.Anticipate(Settings.duration, Owner);
                known[d] = Time.time;
                PowerMark.Outline(Ground(d.DangerPosition), DangerMarkRadius, Owner.Definition.color, Settings.duration);   // contour lumineux autour du danger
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
