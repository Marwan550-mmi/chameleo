using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 1 de la grande forêt — Les pierres du ruisseau : quatre pierres hexagonales de la même roche au-dessus de l'eau. Les deux
    /// intactes tiennent pour tout le monde (Caléane les révèle) ; les deux fissurées sont des pièges qui cèdent aussitôt (Caléa les
    /// signale). Ordre libre (décision de décembre 2026) : personne n'attend Caléo, les deux pouvoirs sont des aides. Les pierres ne
    /// portent la couleur d'aucun caméléon : elle laissait croire à un ordre entre eux.
    /// </summary>
    public class Palier1Couleurs : PuzzleZone, IPowerRelay
    {
        public SinkingPlatform[] path = new SinkingPlatform[0];       // bonnes pierres, dans l'ordre
        public Transform startTakeoff, landing;

        // ------------------------------------------------------------------ repère : Caléane aide (rien n'est obligatoire)
        static readonly CharacterId[] Relay = { CharacterId.Caleane };
        RevealHint[] hints;
        bool firstReached;

        public CharacterId[] RelaySteps => Relay;
        public int RelayDone
        {
            get
            {
                hints ??= GetComponentsInChildren<RevealHint>(true);
                foreach (var h in hints) if (h && h.RevealCount > 0) return 1;
                if (!firstReached) foreach (var c in ChameleonCharacter.All) if (StoneIndex(c) >= 0) { firstReached = true; break; }
                return firstReached ? 1 : 0;                                // sans le prisme, la première pierre trouvée vaut révélation
            }
        }

        // ------------------------------------------------------------------ bots : un seul par pierre
        const float ClaimLasts = 1.5f, ActiveHuman = 3f, ClaimReach = 4f, WaitBehind = 1.7f;
        ChameleonCharacter[] holders = new ChameleonCharacter[0];
        float[] heldAt = new float[0];

        /// <summary>
        /// Réserve la pierre pour ce bot (il y saute ou s'y tient) ; faux si un autre l'occupe. La réservation tombe dès qu'il passe à la
        /// suite, ou d'elle-même s'il est tombé. Un joueur immobile sur la pierre ne bloque personne : on s'y pose à côté de lui.
        /// </summary>
        bool Claim(int stone, ChameleonCharacter bot)
        {
            if (holders.Length != path.Length) { holders = new ChameleonCharacter[path.Length]; heldAt = new float[path.Length]; }
            var holder = holders[stone];
            if (holder && holder != bot && Time.time - heldAt[stone] < ClaimLasts) return false;
            foreach (var c in ChameleonCharacter.All)
                if (c != bot && c.IsHuman && c.IdleTime < ActiveHuman && StoneIndex(c) == stone) return false;
            holders[stone] = bot;
            heldAt[stone] = Time.time;
            return true;
        }

        void Release(ChameleonCharacter bot, int except)
        {
            for (int i = 0; i < holders.Length; i++) if (i != except && holders[i] == bot) holders[i] = null;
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
            if (IsPastExit(bot)) { Release(bot, -1); return DefaultOrder(bot); }
            if (!bot.Motor.IsGrounded) return BotOrder.Idle();
            int i = StoneIndex(bot), last = path.Length - 1;
            if (i < 0)
            {
                if (bot.Feet.z > Center(path[last]).z) { Release(bot, -1); return DefaultOrder(bot); }   // déjà sur l'autre rive
                Vector3 d0 = Center(path[0]) - startTakeoff.position;
                d0.y = 0f;
                d0.Normalize();
                Vector3 offset = bot.Feet - startTakeoff.position;
                offset.y = 0f;
                if (path[0].IsDown || offset.magnitude > ClaimReach || !Claim(0, bot))
                    return BotOrder.Stay(startTakeoff.position - d0 * WaitBehind + Formation(bot) * 0.5f, Center(path[0]), "attend que la pierre se libère");
                if (offset.magnitude > 2.2f) return BotOrder.MoveTo(startTakeoff.position, 0.4f, note: "vers les pierres");
                return BotOrder.Jump(startTakeoff.position, Center(path[0]) - d0 * 0.75f + Vector3.up * 0.1f, "saute sur la première pierre");
            }
            Release(bot, i);
            Claim(i, bot);
            if (i == last) return Jump(Center(path[i]), landing.position, "saute sur l'autre rive");
            if (path[i + 1].IsDown || !Claim(i + 1, bot)) return BotOrder.Idle("attend que la pierre se libère");
            return Jump(Center(path[i]), Center(path[i + 1]), "saute sur la pierre suivante");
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
            if (c.Id == CharacterId.Caleane) return "Caléane : ton prisme montre les pierres qui tiennent.";
            if (c.Id == CharacterId.Calea) return "Caléa : ton sixième sens repère les pièges. Regarde les fissures !";
            return "Les pierres fissurées cèdent tout de suite : passez par les pierres intactes.";
        }
    }
}
