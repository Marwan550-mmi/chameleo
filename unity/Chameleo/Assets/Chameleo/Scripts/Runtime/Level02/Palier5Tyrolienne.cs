using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>Palier 5 — Plaque de pression et tyrolienne de Caléon.</summary>
    public class Palier5Tyrolienne : PuzzleZone
    {
        public ZiplineStation station;
        public Transform queuePoint, arrivalWait;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            bool across = IsPastExit(bot);
            if (bot.Id == CharacterId.Caleon)
            {
                if (across) return DefaultOrder(bot);
                if (station.Holder != null && station.Holder.Owner == bot)
                    return OthersAcross(bot) && station.Rider == null ? BotOrder.Release("rejoint le groupe") : BotOrder.Idle("tient la tyrolienne");
                if (!station.plate.IsOnPlate(bot))
                    return BotOrder.MoveTo(station.plate.transform.position, 0.3f, direct: Vector3.Distance(bot.Feet, station.plate.transform.position) < 4f, note: "va sur la plaque");
                return BotOrder.Hold(station.plate.transform.position, station, "langue vers l'anneau");
            }
            if (across) return BotOrder.Stay(arrivalWait.position + Formation(bot), station.ring.position, "attend Caléon");
            if (station.LineReady && station.Rider == null && IsNextRider(bot))
            {
                var board = BotOrder.Board(station.BoardPoint, "s'accroche");
                board.tongueTarget = station;
                return board;
            }
            return BotOrder.Stay(queuePoint.position + Formation(bot), station.ring.position, "attend son tour");
        }

        bool OthersAcross(ChameleonCharacter keeper)
        {
            foreach (var c in ChameleonCharacter.All) if (c != keeper && !IsPastExit(c)) return false;
            return true;
        }

        bool IsNextRider(ChameleonCharacter bot)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.Id == CharacterId.Caleon || IsPastExit(c) || c == bot) continue;
                if (c.IsHuman && Vector3.Distance(c.Feet, station.BoardPoint) < station.boardRadius) return false;   // un humain est prêt
                if (!c.IsHuman && (int)c.Id < (int)bot.Id) return false;
            }
            return true;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (c.Id == CharacterId.Caleon)
            {
                if (station.Holder != null && station.Holder.Owner == c) return "Tiens la tyrolienne. Quand tout le monde est passé : Langue pour traverser.";
                return station.plate.IsOnPlate(c) ? "Lance ta langue vers l'anneau !" : "Caléon : monte sur la plaque de pression.";
            }
            return station.LineReady ? "Saute près de Caléon pour t'accrocher à sa langue." : "Seul Caléon peut activer la plaque.";
        }
    }
}
