using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>Palier 3 — Traverser la rivière de la chute en se balançant aux points d'accroche (langue, 6 m).</summary>
    public class Palier3Langues : PuzzleZone
    {
        public TongueAnchor[] anchors = new TongueAnchor[0];
        public Transform takeoff, landing;
        const float PastLastAnchor = 1.8f;
        ChameleonCharacter turn;
        bool kept;

        protected override void Update()
        {
            base.Update();
            KeepAnchorsVisible(IsStarted && !IsComplete);
        }

        /// <summary>Tant qu'on traverse, l'indice écrit ne se pose pas sur l'accroche qu'il dit de viser.</summary>
        void KeepAnchorsVisible(bool on)
        {
            if (on == kept) return;
            kept = on;
            foreach (var a in anchors)
                if (on) HudForet.KeepPoints.Add(a.transform);
                else HudForet.KeepPoints.Remove(a ? a.transform : null);
        }

        void OnDestroy() => HudForet.KeepPoints.Clear();

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot) || Landed(bot)) return DefaultOrder(bot);
            if (turn && (turn.IsRespawning || Landed(turn) || (IsPastExit(turn) && turn.Motor.IsGrounded))) turn = null;
            if (turn == null && bot.Motor.IsGrounded) turn = bot;
            if (turn == bot || !bot.Motor.IsGrounded) return BotOrder.Swing(takeoff.position, anchors, landing.position, "traverse à la langue");
            return BotOrder.Stay(takeoff.position - takeoff.forward * 2.5f + Formation(bot), anchors[0].AttachPoint, "attend son tour");
        }

        /// <summary>Posé sur l'autre rive, même un peu court de la ligne de sortie : il marche. Avant, un bot qui se posait à 4,3 m au lieu de 5
        /// reprenait la traversée depuis le début, tombait, et recommençait sans fin (vu le 01/01/2027, une partie de bots sur deux).</summary>
        bool Landed(ChameleonCharacter c)
        {
            if (anchors.Length == 0 || !c.Motor.IsGrounded || c.State != CharacterState.Normal) return false;
            var last = anchors[anchors.Length - 1];
            return Vector3.Dot(c.Feet - last.AttachPoint, last.SwingDirection) > PastLastAnchor;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (c.State == CharacterState.Swinging) return "Langue sur l'accroche suivante, puis Saut pour lâcher !";
            return "Lance ta langue vers l'accroche dorée pour te balancer.";
        }
    }
}
