using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>
    /// Palier 1 — Le courant coloré : nénuphars-pièges, pont et sauvetage à la langue. Trois indices de Caléane
    /// (discret, plus clair, explicite) montent avec le temps passé bloqué et les chutes.
    /// </summary>
    public class Palier1Nenuphars : PuzzleZone
    {
        public WaterVolume current;
        public HintDirector hints;
        public Transform bridgeStart, bridgeEnd;
        public LilyPadTrap[] pads = new LilyPadTrap[0];
        bool warned;

        public override void Begin()
        {
            base.Begin();
            if (hints) hints.Begin();
            if (current) current.CharacterFell += OnFell;
        }

        void OnFell(ChameleonCharacter c)
        {
            if (hints) hints.AddFailure();
            if (warned) return;
            warned = true;
            NotificationCenter.Post(NoticeKind.Alert, GameText.InCurrent(c.DisplayName), c.Definition.color, "courant:" + c.Id, 6f);
            CaleaGuide.Say("courant:" + c.Id, GameText.RescueTip(c.DisplayName), GuideKind.Warning, null, 20f);
        }

        protected override void OnCompleted()
        {
            if (hints) hints.Solved = true;
        }

        public override bool WantsReveal
        {
            get
            {
                if (!hints || hints.Solved || hints.CurrentLevel < 2) return false;
                foreach (var c in ChameleonCharacter.All) if (c.IsHuman && !IsPastExit(c) && c.Feet.z < bridgeStart.position.z) return true;
                return false;
            }
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            float z = bot.Feet.z;
            if (z < bridgeStart.position.z - 0.4f) return BotOrder.MoveTo(bridgeStart.position + Vector3.right * Lane(bot), 0.5f, note: "vers le pont");
            if (z < bridgeEnd.position.z) return BotOrder.MoveTo(bridgeEnd.position + Vector3.right * Lane(bot), 0.5f, direct: true, note: "traverse le pont");
            return DefaultOrder(bot);
        }

        static float Lane(ChameleonCharacter c) => ((int)c.Id - 1.5f) * 0.5f;

        public override string HintFor(ChameleonCharacter c)
        {
            foreach (var other in ChameleonCharacter.All)
                if (other != c && other.State == CharacterState.InWater) return $"Lance ta langue vers {other.DisplayName} pour le sauver !";
            if (c.Id == CharacterId.Caleane && hints && hints.CurrentLevel >= 2 && !IsPastExit(c)) return "Bloqués ? Utilise Révéler pour trouver un indice.";
            return null;
        }
    }
}
