using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 1 de la grande forêt — Les pierres de couleur : quatre pierres hexagonales au-dessus du ruisseau ; seules la violette
    /// puis l'orange tiennent (Caléane les révèle, Caléa signale les deux pierres nues et fissurées, piégées). L'orange vacille : Caléo
    /// s'y pose le premier et la stabilise. Premier palier du jeu : on y apprend à sauter, que chaque frère a un rôle et que chaque
    /// couleur dit quel pouvoir sert (violet : révéler, orange : la force, bleu : les dangers).
    /// </summary>
    public class Palier1Couleurs : PuzzleZone, IPowerRelay
    {
        public SinkingPlatform[] path = new SinkingPlatform[0];       // bonnes pierres, dans l'ordre (violette, orange)
        public Transform startTakeoff, landing;

        SinkingPlatform Orange => path.Length > 1 ? path[1] : null;

        // ------------------------------------------------------------------ relais : Caléane révèle, Caléo stabilise
        static readonly CharacterId[] Relay = { CharacterId.Caleane, CharacterId.Caleo };
        RevealHint[] hints;
        bool firstReached;

        public CharacterId[] RelaySteps => Relay;
        public int RelayDone
        {
            get
            {
                var orange = Orange;
                if (orange && orange.Stable) return 2;
                hints ??= GetComponentsInChildren<RevealHint>(true);
                foreach (var h in hints) if (h && h.RevealCount > 0) return 1;
                if (!firstReached) foreach (var c in ChameleonCharacter.All) if (StoneIndex(c) >= 0) { firstReached = true; break; }
                return firstReached ? 1 : 0;                                // sans le prisme, la première pierre trouvée vaut révélation
            }
        }

        protected override void OnForceComplete() { foreach (var p in path) if (p) p.ForceStable(); }

        int StoneIndex(ChameleonCharacter c)
        {
            for (int i = path.Length - 1; i >= 0; i--)
                if (path[i] && c.Motor.IsGrounded && c.Motor.GroundCollider == path[i].surface) return i;
            return -1;
        }

        static Vector3 Center(SinkingPlatform p) => p.surface ? p.surface.bounds.center + Vector3.up * p.surface.bounds.extents.y : p.transform.position;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (!bot.Motor.IsGrounded) return BotOrder.Idle();
            int i = StoneIndex(bot);
            var orange = Orange;
            bool orangeOk = !orange || orange.Stable;
            if (i < 0)
            {
                if (bot.Feet.z > Center(path[path.Length - 1]).z) return DefaultOrder(bot);   // déjà sur l'autre rive
                if (Vector3.Distance(bot.Feet, startTakeoff.position) > 2.2f) return BotOrder.MoveTo(startTakeoff.position, 0.4f, note: "vers les pierres");
                if (path[0].IsDown) return BotOrder.Idle("attend que la pierre remonte");
                Vector3 d0 = Center(path[0]) - startTakeoff.position;
                d0.y = 0f;
                return BotOrder.Jump(startTakeoff.position, Center(path[0]) - d0.normalized * 0.75f + Vector3.up * 0.1f, "saute sur la pierre violette");
            }
            if (i == 0)
            {
                if (!orangeOk && bot.Id != CharacterId.Caleo)
                    return BotOrder.Stay(Center(path[0]) + Formation(bot) * 0.45f, Center(orange), "attend que Caléo stabilise la pierre orange");
                if (orange.IsDown) return BotOrder.Idle("attend que la pierre remonte");
                return Jump(Center(path[0]), Center(orange), "saute sur la pierre orange");
            }
            if (!orangeOk) return BotOrder.Idle("stabilise la pierre");
            return Jump(Center(path[i]), landing.position, "saute sur l'autre rive");
        }

        static BotOrder Jump(Vector3 from, Vector3 to, string note)
        {
            Vector3 dir = to - from;
            dir.y = 0f;
            float d = dir.magnitude;
            dir /= Mathf.Max(0.01f, d);
            // élan près du bord de la pierre (rayon 1,6 m), réception juste après le bord de la suivante : sauts de 2,2 à 2,6 m
            Vector3 takeoff = from + dir * Mathf.Min(1.05f, d * 0.3f);
            Vector3 landing = to - dir * Mathf.Min(0.75f, d * 0.2f) + Vector3.up * 0.1f;
            return BotOrder.Jump(takeoff, landing, note);
        }

        public override bool WantsReveal
        {
            get { foreach (var c in ChameleonCharacter.All) if (c.IsHuman && !IsPastExit(c)) return true; return false; }
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            var orange = Orange;
            if (orange && !orange.Stable)
            {
                if (c.Id == CharacterId.Caleo) return "Caléo : pose-toi le premier sur la pierre orange, ton poids la stabilise !";
                if (StoneIndex(c) == 0) return "La pierre orange vacille : laisse Caléo y aller d'abord.";
            }
            if (c.Id == CharacterId.Caleane) return "Caléane : ton prisme montre les pierres qui tiennent.";
            if (c.Id == CharacterId.Calea) return "Caléa : ton sixième sens repère les pierres piégées.";
            return "Caléa sent les pierres piégées, Caléane révèle celles qui tiennent.";
        }
    }
}
