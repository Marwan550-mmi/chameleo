using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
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

        const float GuessAfter = 40f;
        /// <summary>Place du symbole au sol : devant le levier, côté caméra, au-delà de son socle.</summary>
        const float SignAhead = 1.5f;
        [Tooltip("Place au sol du symbole du pont, depuis le début du pont : au bord du ravin, côté caméra, à l'écart du passage")]
        public Vector2 bridgeSignOffset = new Vector2(4.05f, -0.75f);
        [Tooltip("Regard de la caméra vers les leviers quand les symboles apparaissent : durée (s) et part du chemin")]
        public float signsPeek = 7.5f, signsPull = 0.55f;
        [Tooltip("Le regard vise un peu plus près de la caméra (m) : le symbole du bas reste au-dessus des portraits")] public float signsLift = 2.4f;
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
        static readonly string[] Symbols = { UIIcon.Star, UIIcon.Heart, UIIcon.Drop };   // goutte : couché au sol, l'éclair ressemblait à une flèche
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
        /// Trois leviers identiques, le bon tiré au sort ; chacun reçoit un signe caché (étoile, cœur, goutte), le symbole du pont porte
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
            foreach (var l in levers) Contour(l);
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
            sign.transform.position = bridgeStart.position + new Vector3(bridgeSignOffset.x, 0f, bridgeSignOffset.y);
            sign.color = Revealed;
            sign.symbol = shapes[0];
            clues.Add(sign);
            foreach (var c in clues) c.together = clues;                     // les quatre signes d'un seul coup : on compare, on choisit
        }

        /// <summary>Tous les symboles de l'épreuve : ceux des leviers, puis celui du pont (tests).</summary>
        public IReadOnlyList<PrismClue> Signs => clues;
        int signsShown;

        /// <summary>Les symboles viennent d'apparaître : la caméra s'ouvre vers les leviers, l'équipe reste à l'image.</summary>
        void ShowSigns()
        {
            if (!sign || sign.RevealCount == signsShown) return;
            signsShown = sign.RevealCount;
            if (!GroupCamera.Main || bridge && bridge.IsDown) return;
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            foreach (var c in clues) { lo = Vector3.Min(lo, c.transform.position); hi = Vector3.Max(hi, c.transform.position); }
            GroupCamera.Main.Peek((lo + hi) * 0.5f - PowerFloorSign.ViewAway() * signsLift, signsPeek, signsPull);
        }

        /// <summary>Les bots contournent le socle là où il est, même si le levier a été rapproché depuis le calcul des chemins.</summary>
        static void Contour(Lever lever)
        {
            if (lever.GetComponent<NavMeshObstacle>()) return;
            var o = lever.gameObject.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Box;
            o.center = Vector3.up * 0.4f;
            o.size = new Vector3(0.9f, 0.8f, 0.9f);
            o.carving = true;
        }

        /// <summary>Symbole caché au sol, devant le levier côté caméra ; le levier s'illumine en violet une fois révélé.</summary>
        PrismClue Clue(Lever lever, string symbol)
        {
            var renderers = lever.GetComponentsInChildren<Renderer>();
            Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(lever.transform.position, Vector3.one);
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var clue = new GameObject("Couleur_" + lever.name).AddComponent<PrismClue>();
            clue.transform.SetParent(transform, true);
            clue.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            clue.ahead = SignAhead;
            clue.color = Revealed;
            clue.symbol = symbol;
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
            // retour immédiat et explicite : la télé dit quoi chercher, le téléphone de Caléo vibre fort
            string name = ColorsSeen ? GameText.SymbolName(sign.symbol) : "";
            NotificationCenter.Post(NoticeKind.Alert, ColorsSeen ? GameText.WrongLeverSeen(name) : GameText.WrongLeverUnseen, null, "levier-faux", 3f);
            PhoneFeedback.Send(ChameleonCharacter.Find(CharacterId.Caleo), PhoneFeedback.Strength.Strong, GameText.WrongLeverPhone(name), PhoneFeedback.Alert, true);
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

        // plus de carte d'étapes à la télé (retour de l'équipe, 18/12/2026 : grand panneau qui masquait le jeu) : le guidage est dans le
        // décor (repère au sol, symboles, leviers balisés) ; en cas de blocage, flèche au-dessus de celui qui doit agir et courte bulle
        const float HintAfter = 20f, HintEvery = 25f, LeverNear = 2.4f, BridgeLinger = 3.5f;
        bool crossed;
        float lastProgress = -1f, lastCall = -99f, bridgeDownAt = -1f;
        int progressMark = -1;

        protected override void Update()
        {
            base.Update();
            if (!IsStarted) return;
            if (IsComplete) Unguide();
            else Coach();
            ShowSigns();
            if (bridgeAnnounced || IsComplete || !bridge || !bridge.IsDown) return;
            bridgeAnnounced = true;
            foreach (var c in clues) if (c) c.solved = true;
            Refine(GameText.StepBridgeDown);
        }

        /// <summary>
        /// La règle en trois étapes : (1) Caléane révèle le symbole du pont, (2) Caléo franchit le ravin à la langue, (3) Caléo tire avec
        /// sa Force le levier qui porte ce symbole. Après <see cref="HintAfter"/> s sans progrès : flèche à sa couleur au-dessus du
        /// caméléon qui doit agir (<see cref="ActorArrow"/>), courte bulle d'appel, onde au sol et vibration de sa manette. Plus, à tout moment : un retour
        /// quand quelqu'un d'autre que Caléo s'approche d'un levier, ou quand Caléo y va avant d'avoir vu le symbole.
        /// </summary>
        void Coach()
        {
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            bool down = bridge && bridge.IsDown;
            if (down && bridgeDownAt < 0f) bridgeDownAt = Time.time;
            if (down && Time.time - bridgeDownAt > BridgeLinger) { Unguide(); return; }   // le pont est là : plus d'indication
            if (caleo && !caleo.IsRespawning && Across(caleo)) crossed = true;
            bool seen = ColorsSeen;
            crossed |= down;
            int mark = (seen ? 1 : 0) + (crossed ? 2 : 0) + (down ? 4 : 0) + tried.Count * 8;
            if (mark != progressMark || lastProgress < 0f) { progressMark = mark; lastProgress = Time.time; }
            string symbol = seen ? sign.symbol : null;
            int step = down ? 3 : !(seen || down) ? 0 : !crossed ? 1 : 2;
            bool stalled = !down && Time.time - lastProgress > HintAfter;
            CharacterId actor = step == 0 ? CharacterId.Caleane : CharacterId.Caleo;
            string call = null;
            if (stalled)
            {
                call = step == 0 ? GameText.LeverCall1 : step == 1 ? GameText.LeverCall2
                     : seen ? GameText.LeverCall3(GameText.SymbolName(symbol)) : GameText.LeverCall3Unseen;
                if (Time.time - lastCall > HintEvery)
                {
                    lastCall = Time.time;
                    var who = ChameleonCharacter.Find(actor);
                    if (who) FxFactory.Pulse(who.Feet, 1.4f, who.Definition ? who.Definition.color : Color.white);
                    PhoneFeedback.Send(who, PhoneFeedback.Strength.Medium, "À toi de jouer !", PhoneFeedback.Help, true);
                    if (who) CaleaGuide.Say("leviers-appel-" + step, call, GuideKind.Tip, who);   // courte bulle, elle s'en va seule
                }
            }
            if (!arrow) arrow = ActorArrow.Create(transform);
            arrow.Point(stalled && !down ? ChameleonCharacter.Find(actor) : null);
            LeverProximity(caleo, seen);
        }

        /// <summary>Retours « pas toi » / « pas encore » quand un joueur s'approche d'un levier ; jamais bloquants.</summary>
        void LeverProximity(ChameleonCharacter caleo, bool seen)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || !c.IsHuman || c.IsRespawning) continue;
                bool near = false;
                foreach (var l in colorOf.Keys)
                    if (l && Flat(c.Feet - l.transform.position) < LeverNear) { near = true; break; }
                if (!near) continue;
                if (c.Id != CharacterId.Caleo)
                {
                    if (NotificationCenter.Post(NoticeKind.Advice, GameText.OnlyCaleoLever, null, "levier-seul-caleo", 10f))
                        PhoneFeedback.Send(c, PhoneFeedback.Strength.Light, GameText.OnlyCaleoLeverPhone, PhoneFeedback.Info, true);
                }
                else if (!seen && NotificationCenter.Post(NoticeKind.Advice, GameText.LeverWaitSign, null, "levier-attendre-symbole", 20f))
                    PhoneFeedback.Send(c, PhoneFeedback.Strength.Light, GameText.LeverWaitSignPhone, PhoneFeedback.Info, true);
            }
        }

        protected override void OnForceComplete()
        {
            if (bridge) bridge.ForceDown();
            foreach (var c in clues) if (c) c.solved = true;
            Unguide();
        }

        ActorArrow arrow;

        /// <summary>Plus rien à indiquer : la flèche s'efface.</summary>
        void Unguide() { if (arrow) arrow.Point(null); }

        /// <summary>Caméléon montré par la flèche (tests) ; null si elle est éteinte.</summary>
        public ChameleonCharacter Pointed => arrow ? arrow.Target : null;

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
