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
    public class Palier4Leviers : CrossingCourse, IPowerRelay
    {
        public Lever good;
        public Lever[] decoys = new Lever[0];
        public Drawbridge bridge;
        public Transform caleoStand, waitPoint, bridgeStart, bridgeEnd;

        const float GuessAfter = 40f, SignHeight = 2.1f;
        [Tooltip("Recul depuis le début du pont-levis : l'équipe suit Caléo des yeux depuis le bord du ravin (le levier le plus loin reste dans l'image)")]
        public float edgeWatch = 0.75f;
        [Tooltip("Rayon coopératif ajouté (m) dès que Caléo est seul de l'autre côté : le cadre s'élargit pour qu'il atteigne " +
                 "le levier le plus lointain pendant que l'équipe le suit des yeux depuis le bord du ravin (sur un écran 16:9 ou 21:9, " +
                 "les portraits relèvent le bas de l'image et le cadre ordinaire le retenait à un demi-mètre du levier 03)")]
        public float splitSpreadBonus = 6f;

        /// <summary>Plus de recul tant que l'équipe est séparée par le ravin, jusqu'à la fin du palier.</summary>
        public override float CoopSpreadBonus
        {
            get
            {
                if (!IsStarted || IsComplete) return coopSpreadBonus;
                var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
                return caleo && Across(caleo) ? coopSpreadBonus + splitSpreadBonus : coopSpreadBonus;
            }
        }
        // la clé est une forme, révélée dans la couleur de Caléane (violet = révélation) : l'orange, le bleu et le vert gardent le sens
        // de leur pouvoir, et la forme se lit sans distinguer les couleurs
        static readonly string[] Symbols = { UIIcon.Star, UIIcon.Heart, UIIcon.Lightning };
        static readonly Color Revealed = new Color(0.72f, 0.42f, 1f);

        PrismClue sign;
        readonly List<PrismClue> clues = new List<PrismClue>();
        readonly Dictionary<Lever, PrismClue> colorOf = new Dictionary<Lever, PrismClue>();
        readonly HashSet<Lever> tried = new HashSet<Lever>();
        Vector3 standOffset;
        float caleoWaitingSince = -1f;

        // relais : Caléane révèle les signes, Caléo tire le levier qui porte celui du pont
        static readonly CharacterId[] Relay = { CharacterId.Caleane, CharacterId.Caleo };
        public CharacterId[] RelaySteps => Relay;
        public int RelayDone => bridge && bridge.IsDown ? 2 : ColorsSeen ? 1 : 0;

        /// <summary>L'équipe a vu les signes (le symbole du pont a été révélé au moins une fois).</summary>
        public bool ColorsSeen => sign && sign.RevealCount > 0;
        public PrismClue Sign => sign;

        /// <summary>
        /// Trois leviers identiques, le bon tiré au sort ; chacun reçoit un signe caché (étoile, cœur, éclair), le symbole du pont porte
        /// celui du bon. L'ancien indice doré (qui désignait directement le bon levier) est remplacé par ces signes.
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
            var shapes = Symbols.OrderBy(_ => Random.value).ToArray();
            colorOf[good] = Clue(good, shapes[0]);
            for (int i = 0; i < decoys.Length; i++) colorOf[decoys[i]] = Clue(decoys[i], shapes[(i + 1) % shapes.Length]);
            clues.AddRange(colorOf.Values);
            if (!bridgeStart) return;
            sign = new GameObject("Symbole_Couleur_Pont").AddComponent<PrismClue>();
            sign.transform.SetParent(transform, true);
            sign.transform.position = bridgeStart.position;
            sign.shape = PrismClue.Shape.Symbole;
            sign.color = Revealed;
            sign.symbol = shapes[0];
            sign.height = SignHeight;
            clues.Add(sign);
        }

        /// <summary>Bague cachée au pied du levier, signe au-dessus ; le levier s'illumine en violet une fois révélé.</summary>
        PrismClue Clue(Lever lever, string symbol)
        {
            var renderers = lever.GetComponentsInChildren<Renderer>();
            Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(lever.transform.position, Vector3.one);
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var clue = new GameObject("Couleur_" + lever.name).AddComponent<PrismClue>();
            clue.transform.SetParent(transform, true);
            clue.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            clue.shape = PrismClue.Shape.Bague;
            clue.color = Revealed;
            clue.symbol = symbol;
            clue.height = b.size.y + 0.35f;
            clue.glowRenderers = renderers;
            return clue;
        }

        void Start()
        {
            foreach (var l in colorOf.Keys)
            {
                var lever = l;
                lever.Toggled += _ => OnLever(lever);
            }
        }

        void OnLever(Lever lever)
        {
            if (lever == good) { if (bridge) bridge.Lower(); return; }
            tried.Add(lever);
            FxFactory.Burst(FxKind.Dust, lever.transform.position + Vector3.up, new Color(0.8f, 0.7f, 0.55f));
            CaleaGuide.Say("levier-faux:" + lever.name, GameText.WrongLever, GuideKind.Tip, ChameleonCharacter.Find(CharacterId.Caleo), 12f);
        }

        /// <summary>Leviers dans l'ordre de leur nom (01, 02, 03).</summary>
        public Lever[] Levers => colorOf.Keys.OrderBy(l => l.name).ToArray();

        /// <summary>
        /// Désigne le bon levier sans changer les signes des leviers : le symbole du pont prend le signe du nouveau bon levier
        /// (tests : chacun des trois doit pouvoir être tiré par Caléo, y compris le plus éloigné).
        /// </summary>
        public void ChooseGood(Lever lever)
        {
            if (!lever || !colorOf.ContainsKey(lever) || (bridge && bridge.IsDown)) return;
            good = lever;
            decoys = colorOf.Keys.Where(l => l != lever).ToArray();
            if (sign) sign.SetSymbol(colorOf[lever].symbol);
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

        BotOrder WalkAcross(ChameleonCharacter bot) => CrossNarrowBridge(bot, bridgeStart, bridgeEnd);

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (bridge && bridge.IsDown) return IsPastExit(bot) ? DefaultOrder(bot) : WalkAcross(bot);
            if (bot.Id == CharacterId.Caleo)
            {
                if (bot.State == CharacterState.Swinging || bot.Tongue.Target is TongueAnchor || !bot.Motor.IsGrounded || !Across(bot)) return base.GetOrder(bot);
                if (caleoWaitingSince < 0f) caleoWaitingSince = Time.time;
                // il tire le levier qui porte le signe du pont une fois les signes vus ; sans eux, il finit par tenter sa chance
                Lever target = ColorsSeen ? good : Time.time - caleoWaitingSince > GuessAfter ? Guess() : null;
                if (!target) return BotOrder.Stay(caleoStand.position, sign ? sign.RevealPosition : bridgeEnd.position, "attend les signes de Caléane");
                return BotOrder.Power(target.transform.position + standOffset, target.AttachPoint, ColorsSeen ? "tire le levier qui porte le signe du pont" : "tente un levier");
            }
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            if (caleo && !caleo.IsRespawning && Across(caleo))
                return BotOrder.Stay(EdgeWatch(bot), caleo.Feet, "suit Caléo depuis le bord du ravin");
            return BotOrder.Wait(waitPoint.position + Formation(bot), bridgeEnd.position, "attend que Caléo baisse le pont");
        }

        /// <summary>
        /// Caléo est de l'autre côté : l'équipe s'avance au bord du ravin, en rang serré, pour que la caméra de groupe le garde dans
        /// l'image jusqu'au levier le plus éloigné (sinon la limite de cadrage le retient avant le levier et tout le monde s'attend).
        /// </summary>
        Vector3 EdgeWatch(ChameleonCharacter bot)
        {
            Vector3 f = Formation(bot);
            return bridgeStart.position - Vector3.forward * edgeWatch + new Vector3(f.x * 0.9f, 0f, Mathf.Min(0f, f.z) * 0.5f);
        }

        Lever Guess() => decoys.Prepend(good).Where(l => l).OrderBy(l => l.name).FirstOrDefault(l => !tried.Contains(l)) ?? good;

        public override bool WantsReveal => bridge && !bridge.IsDown && !(sign && sign.IsRevealed);

        public override string HintFor(ChameleonCharacter c)
        {
            if (bridge && bridge.IsDown) return null;
            if (c.Id == CharacterId.Caleo)
                return !Across(c) ? "Caléo : vise l'anneau du poteau avec ta langue pour passer le ravin !"
                     : ColorsSeen ? "Caléo : tire le levier qui porte le même signe que le pont !"
                     : "Caléo : trois leviers identiques… demande à Caléane de révéler leurs signes.";
            if (c.Id == CharacterId.Caleane) return ColorsSeen ? null : "Caléane : ton prisme révèle le signe du pont et celui de chaque levier.";
            return ColorsSeen ? "Quel signe portait le pont ? Guidez Caléo !" : "Ces leviers sont trop lourds : seul Caléo peut les tirer.";
        }
    }
}
