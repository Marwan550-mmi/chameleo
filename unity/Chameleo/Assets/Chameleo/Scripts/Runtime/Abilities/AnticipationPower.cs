using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caléa — Vigilance : rayon 10 m, 7 s, recharge 10 s. Elle pressent les dangers cachés (sa manette l'appelle, un signal
    /// apparaît au-dessus d'elle) ; son onde les montre à toute l'équipe sur la télé, même derrière un obstacle ou hors du cadre :
    /// ennemis invisibles révélés, cônes de vision et piqués annoncés, pièges et plateformes fragiles cerclés, pastille « ! »
    /// toujours visible. Un seul message au milieu de l'écran prévient l'équipe de ce qu'elle a vu ; les ennemis repérés mettent
    /// plus longtemps à remarquer les caméléons prévenus (voir <see cref="WarnedDetectFactor"/>).
    /// </summary>
    public class AnticipationPower : PowerAbility
    {
        const float DangerMarkRadius = 1.1f, GroundProbe = 6f, KnownFor = 25f, WarnCooldown = 12f, UsefulRange = 7f, SharedAlertRadius = 4.5f;
        /// <summary>Un ennemi repéré par Caléa met ce facteur de temps en plus à remarquer un caméléon (l'équipe sait où il regarde).</summary>
        public const float WarnedDetectFactor = 2.5f;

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
                return DormantPath() != null;
            }
        }

        /// <summary>
        /// Pour un bot : la recharge se dépense seulement pour un danger nouveau dont un coéquipier s'approche vraiment
        /// (pas pour un danger aperçu de loin, déjà montré, ou loin de tout le monde).
        /// </summary>
        public bool WorthUsing()
        {
            if (!IsReady || !Owner || Settings == null) return false;
            if (DormantPath() != null) return true;
            foreach (var d in Registry<IDanger>.All)
            {
                if (d == null || !d.IsDangerActive || Known(d) || Vector3.Distance(d.DangerPosition, Owner.Center) > Settings.range * 0.9f) continue;
                foreach (var c in ChameleonCharacter.All)
                {
                    if (!c || c.IsRespawning || c.IsCamouflaged) continue;
                    Vector3 to = d.DangerPosition - c.Center;
                    if (to.magnitude < UsefulRange && Vector3.Dot(to, c.Motor.HorizontalVelocity) > 0.5f) return true;
                }
            }
            return false;
        }

        /// <summary>Chemin endormi à portée : la Vigilance est le seul moyen de le voir.</summary>
        IHiddenPath DormantPath()
        {
            foreach (var p in Registry<IHiddenPath>.All) if (p != null && p.IsDormantNear(Owner.Center, Settings.range)) return p;
            return null;
        }

        bool Known(IDanger d) => known.TryGetValue(d, out float at) && Time.time - at < KnownFor;

        public int LastDetectedCount { get; private set; }

        /// <summary>Pied du danger (le contour se pose au sol, même sous un danger en hauteur).</summary>
        static Vector3 Ground(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, GroundProbe, ~0, QueryTriggerInteraction.Ignore) ? hit.point : p;

        protected override bool Execute()
        {
            var labels = new List<string>();
            int announced = 0;
            var marked = new List<Vector3>();
            foreach (var d in Registry<IDanger>.All)
            {
                if (d == null || !d.IsDangerActive) continue;
                if (Vector3.Distance(d.DangerPosition, Owner.Center) > Settings.range) continue;
                d.Anticipate(Settings.duration, Owner);
                known[d] = Time.time;
                announced++;
                if (d is ISelfAnnounced) continue;                         // le décor prévient déjà : rien de plus à l'écran
                labels.Add(d.DangerLabel);
                PowerMark.Outline(Ground(d.DangerPosition), DangerMarkRadius, Owner.Definition.color, Settings.duration);   // contour lumineux autour du danger
                // pastille « ! » dessinée par-dessus le décor : visible derrière un rocher, gardée au bord de l'écran hors du cadre
                // (une seule par groupe de dangers voisins : empilées, elles cachaient les personnages)
                bool alone = !marked.Exists(p => Vector3.Distance(p, d.DangerPosition) < SharedAlertRadius);
                marked.Add(d.DangerPosition);
                if (alone && d is Component c && c && !WorldBubble.HasAlert(c.transform)) WorldBubble.ShowAlert(c.transform, Settings.duration);
            }
            var path = DormantPath();
            path?.Awaken(Settings.duration, Owner);
            LastDetectedCount = announced;
            FxFactory.Pulse(Owner.Feet, Settings.range, Owner.Definition.color);
            AudioManager.Play(Sfx.Anticipate, Owner.Center);
            GameEvents.RaisePowerHit(Owner, PowerType.Anticipation, announced);
            if (labels.Count > 0)
            {
                string text = GameText.CaleaSpotted(Owner.Definition.displayName, labels);
                NotificationCenter.Post(NoticeKind.Alert, text, Owner.Definition.color, "vigilance:" + text, WarnCooldown);   // un seul message, au milieu
            }
            else if (path == null && announced == 0) Say("Rien à signaler");
            return true;
        }
    }
}
