using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Chameleo.Level03;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 4 de la grande forêt — Les trois leviers : un ravin de 5 m. Caléo s'y hisse à la langue jusqu'à l'anneau du poteau
    /// d'en face ; là, trois leviers lourds, un seul abaisse le pont-levis. Caléane le révèle, Caléo le tire avec sa Force.
    /// </summary>
    public class Palier4Leviers : CrossingCourse
    {
        public Lever good;
        public Lever[] decoys = new Lever[0];
        public Drawbridge bridge;
        public Transform caleoStand, waitPoint, bridgeStart, bridgeEnd;

        const float GuessAfter = 40f, SignHeight = 2.1f;
        static readonly Color[] Palette = { new Color(1f, 0.55f, 0.15f), new Color(0.25f, 0.62f, 1f), new Color(0.35f, 0.88f, 0.35f) };   // orange, bleu, vert (le violet reste à Caléane)

        PrismClue sign;
        readonly List<PrismClue> clues = new List<PrismClue>();
        readonly HashSet<Lever> tried = new HashSet<Lever>();
        Vector3 standOffset;
        float caleoWaitingSince = -1f;

        /// <summary>L'équipe a vu les couleurs (le symbole du pont a été révélé au moins une fois).</summary>
        public bool ColorsSeen => sign && sign.RevealCount > 0;
        public PrismClue Sign => sign;

        /// <summary>
        /// Trois leviers identiques, le bon tiré au sort ; chacun reçoit une couleur cachée, le symbole du pont porte celle du bon.
        /// L'ancien indice doré (qui désignait directement le bon levier) est remplacé par ces couleurs.
        /// </summary>
        void Awake()
        {
            foreach (var h in GetComponentsInChildren<RevealHint>(true)) h.gameObject.SetActive(false);
            if (good && caleoStand) standOffset = caleoStand.position - good.transform.position;
            var levers = new List<Lever> { good };
            levers.AddRange(decoys);
            levers.RemoveAll(l => !l);
            if (levers.Count == 0) return;
            int pick = Random.Range(0, levers.Count);
            good = levers[pick];
            levers.RemoveAt(pick);
            decoys = levers.ToArray();
            var colors = Palette.OrderBy(_ => Random.value).ToArray();
            clues.Add(Clue(good, colors[0]));
            for (int i = 0; i < decoys.Length; i++) clues.Add(Clue(decoys[i], colors[(i + 1) % colors.Length]));
            if (!bridgeStart) return;
            sign = new GameObject("Symbole_Couleur_Pont").AddComponent<PrismClue>();
            sign.transform.SetParent(transform, true);
            sign.transform.position = bridgeStart.position;
            sign.shape = PrismClue.Shape.Symbole;
            sign.color = colors[0];
            sign.height = SignHeight;
            clues.Add(sign);
        }

        /// <summary>Bague de couleur cachée au pied du levier, gemme au-dessus ; le levier s'illumine de sa couleur une fois révélé.</summary>
        PrismClue Clue(Lever lever, Color color)
        {
            var renderers = lever.GetComponentsInChildren<Renderer>();
            Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(lever.transform.position, Vector3.one);
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var clue = new GameObject("Couleur_" + lever.name).AddComponent<PrismClue>();
            clue.transform.SetParent(transform, true);
            clue.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            clue.shape = PrismClue.Shape.Bague;
            clue.color = color;
            clue.height = b.size.y + 0.35f;
            clue.glowRenderers = renderers;
            return clue;
        }

        void Start()
        {
            if (good) good.Toggled += _ => { if (bridge) bridge.Lower(); };
            foreach (var d in decoys)
            {
                if (!d) continue;
                var lever = d;
                lever.Toggled += _ =>
                {
                    tried.Add(lever);
                    FxFactory.Burst(FxKind.Dust, lever.transform.position + Vector3.up, new Color(0.8f, 0.7f, 0.55f));
                    CaleaGuide.Say("levier-faux:" + lever.name, GameText.WrongLever, GuideKind.Tip, ChameleonCharacter.Find(CharacterId.Caleo), 12f);
                };
            }
        }

        bool bridgeAnnounced;

        protected override void Update()
        {
            base.Update();
            if (bridgeAnnounced || !IsStarted || IsComplete || !bridge || !bridge.IsDown) return;
            bridgeAnnounced = true;
            foreach (var c in clues) if (c) c.solved = true;
            Refine(GameText.StepBridgeDown);
        }

        protected override void OnForceComplete()
        {
            if (bridge) bridge.ForceDown();
            foreach (var c in clues) if (c) c.solved = true;
        }

        bool Across(ChameleonCharacter c) => c.Feet.z > bridgeEnd.position.z + 0.3f;

        BotOrder WalkAcross(ChameleonCharacter bot)
        {
            float z = bot.Feet.z;
            if (z < bridgeStart.position.z - 0.6f) return BotOrder.MoveTo(bridgeStart.position + Formation(bot) * 0.3f, 0.5f, note: "vers le pont-levis");
            if (z < bridgeEnd.position.z + 1.2f) return BotOrder.MoveTo(bridgeEnd.position + Vector3.forward * 1.8f, 0.5f, direct: true, note: "traverse le pont-levis");
            return DefaultOrder(bot);
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (bridge && bridge.IsDown) return IsPastExit(bot) ? DefaultOrder(bot) : WalkAcross(bot);
            if (bot.Id == CharacterId.Caleo)
            {
                if (bot.State == CharacterState.Swinging || bot.Tongue.Target is TongueAnchor || !bot.Motor.IsGrounded || !Across(bot)) return base.GetOrder(bot);
                if (caleoWaitingSince < 0f) caleoWaitingSince = Time.time;
                // il tire le levier de la couleur du pont une fois les couleurs vues ; sans elles, il finit par tenter sa chance
                Lever target = ColorsSeen ? good : Time.time - caleoWaitingSince > GuessAfter ? Guess() : null;
                if (!target) return BotOrder.Stay(caleoStand.position, sign ? sign.RevealPosition : bridgeEnd.position, "attend les couleurs de Caléane");
                return BotOrder.Power(target.transform.position + standOffset, target.AttachPoint, ColorsSeen ? "tire le levier de la couleur du pont" : "tente un levier");
            }
            return BotOrder.Stay(waitPoint.position + Formation(bot), bridgeEnd.position, "attend que Caléo baisse le pont");
        }

        Lever Guess() => decoys.Prepend(good).Where(l => l).OrderBy(l => l.name).FirstOrDefault(l => !tried.Contains(l)) ?? good;

        public override bool WantsReveal => bridge && !bridge.IsDown && !(sign && sign.IsRevealed);

        public override string HintFor(ChameleonCharacter c)
        {
            if (bridge && bridge.IsDown) return null;
            if (c.Id == CharacterId.Caleo)
                return !Across(c) ? "Caléo : vise l'anneau du poteau avec ta langue pour passer le ravin !"
                     : ColorsSeen ? "Caléo : tire le levier de la même couleur que le symbole du pont !"
                     : "Caléo : trois leviers identiques… demande à Caléane de révéler leurs couleurs.";
            if (c.Id == CharacterId.Caleane) return ColorsSeen ? null : "Caléane : ton prisme révèle la couleur du pont et celle de chaque levier.";
            return ColorsSeen ? "Quelle couleur avait le symbole du pont ? Guidez Caléo !" : "Ces leviers sont trop lourds : seul Caléo peut les tirer.";
        }
    }
}
