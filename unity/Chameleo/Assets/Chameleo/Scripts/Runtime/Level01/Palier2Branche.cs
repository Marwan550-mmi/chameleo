using System.Collections.Generic;
using UnityEngine;
using Chameleo.Level03;

namespace Chameleo.Level01
{
    /// <summary>
    /// Palier 2 de la grande forêt — La branche : un trou de 4 m coupe le sentier. Un premier caméléon se balance à la langue sous la
    /// branche, tire le levier de l'autre côté (à la langue) et le pont-levis s'abaisse pour les autres. On y apprend la langue.
    /// Deux au plus passent par la branche (décembre 2026) : dès que deux caméléons sont de l'autre côté, ou en route au bout de la
    /// langue, l'accroche se ferme aux autres (elle s'éteint presque) jusqu'à ce que le pont soit abaissé ; elle se rouvre si l'un
    /// d'eux retombe. Un caméléon déjà accroché n'est jamais lâché au-dessus du trou.
    /// </summary>
    public class Palier2Branche : CrossingCourse
    {
        public Lever lever;
        public Drawbridge bridge;
        public Transform leverStand, waitPoint, bridgeStart, bridgeEnd;
        static readonly CharacterId[] SwingOrder = { CharacterId.Caleon, CharacterId.Calea, CharacterId.Caleane, CharacterId.Caleo };
        /// <summary>Caméléons qui peuvent passer par la branche avant que le pont soit abaissé.</summary>
        public const int MaxBeforeBridge = 2;

        readonly HashSet<ChameleonCharacter> committed = new HashSet<ChameleonCharacter>();   // accrochés, en vol vers l'autre rive
        readonly List<TongueAnchor> branch = new List<TongueAnchor>();

        // ------------------------------------------------------------------ lisibilité (audit UX du 18/12/2026)
        // Un débutant ne reliait pas le levier au pont : une corde dorée les relie, une lueur la parcourt du levier vers le pont
        // (« ceci commande cela »), et quand on tire, la lumière file jusqu'au pont et la caméra montre sa descente. Le panneau du
        // sentier disait « Active le mécanisme » : c'est la langue qu'il faut.
        const int RopePoints = 18;
        const float RunTime = 0.45f;
        LineRenderer rope;
        float pulledAt = -9f;

        void Awake()
        {
            foreach (var sign in GetComponentsInChildren<TrailSign>(true))
            {
                sign.icon = UIIcon.HandGrabbing;
                sign.text = "Utilise ta langue";
                sign.color = new Color(0.9f, 0.36f, 0.5f);
            }
        }

        void BuildRope()
        {
            if (!lever || !bridge) return;
            var go = new GameObject("Corde_Levier_Pont", typeof(LineRenderer));
            go.transform.SetParent(transform, false);
            rope = go.GetComponent<LineRenderer>();
            rope.positionCount = RopePoints;
            rope.useWorldSpace = true;
            rope.widthMultiplier = 0.09f;
            rope.sharedMaterial = MaterialLibrary.Particle(true);
            rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rope.colorGradient = new Gradient();
        }

        /// <summary>Haut du pont dressé (là où la corde s'attache).</summary>
        Vector3 BridgeTop()
        {
            if (bridge.raisedBlock) { var b = bridge.raisedBlock.bounds; return new Vector3(b.center.x, b.max.y - 0.2f, b.center.z); }
            return bridge.transform.position + Vector3.up * 2f;
        }

        void Rope()
        {
            if (!rope) return;
            bool down = bridge.IsDown;
            float since = Time.time - pulledAt;
            if (down && since > 1.2f) { rope.gameObject.SetActive(false); return; }
            Vector3 a = lever.AttachPoint, b = down ? bridge.leaf.position + Vector3.up * 0.3f : BridgeTop();
            float sag = down ? 0.05f : 0.35f;
            for (int i = 0; i < RopePoints; i++)
            {
                float k = i / (RopePoints - 1f);
                rope.SetPosition(i, Vector3.Lerp(a, b, k) + Vector3.down * (Mathf.Sin(k * Mathf.PI) * sag));
            }
            // une lueur parcourt la corde du levier vers le pont : lente au repos, vive à portée, éclair quand on tire
            bool near = false;
            foreach (var c in ChameleonCharacter.All) if (c && Across(c) && Vector3.Distance(c.Mouth, a) < 6f) near = true;
            float head = since < RunTime ? since / RunTime : Mathf.Repeat(Time.time * (near ? 0.9f : 0.35f), 1f);
            float bright = since < RunTime + 0.6f ? 1f : near ? 0.85f : 0.45f;
            var rest = new Color(1f, 0.78f, 0.3f);
            var g = rope.colorGradient;
            g.SetKeys(new[] { new GradientColorKey(rest, 0f), new GradientColorKey(Color.white, Mathf.Clamp(head, 0.01f, 0.99f)), new GradientColorKey(rest, 1f) },
                      new[] { new GradientAlphaKey(0.55f * bright, 0f), new GradientAlphaKey(bright, Mathf.Clamp(head, 0.01f, 0.99f)), new GradientAlphaKey(0.55f * bright, 1f) });
            rope.colorGradient = g;
        }

        void Pulled()
        {
            if (!bridge || bridge.IsDown) return;
            pulledAt = Time.time;
            AudioManager.Play(Sfx.Zip, lever.transform.position);
            if (GroupCamera.Main) GroupCamera.Main.Peek(bridge.transform.position, 1.6f, 0.45f);   // on voit le pont tomber
            if (bridge) bridge.Lower();
        }

        void Start()
        {
            BuildRope();
            if (lever)
            {
                lever.Toggled += _ => Pulled();
                lever.admits = Across;                                         // rapproché du pont : on ne le tire que de l'autre rive
            }
            foreach (var crossing in crossings)
                foreach (var a in crossing.anchors)
                    if (a) { a.admits = Admits; a.shutNote = ShutNote; branch.Add(a); }
            BuildGrip();
        }

        /// <summary>Sous le cadenas de la branche fermée : combien sont déjà passés (« 2/2 passés »).</summary>
        string ShutNote() => $"{Mathf.Min(Committed, MaxBeforeBridge)}/{MaxBeforeBridge} passés";

        // ------------------------------------------------------------------ anneau de la poignée (audit UX du 18/12/2026)
        // Le levier du pont se tire à la langue, ceux du palier 6 à la Force de Caléo : on le reconnaissait seulement à sa couleur.
        // La poignée porte le même anneau doré que la branche (« ici, la langue »), tourné vers la caméra ; il s'en va une fois tiré.
        const float GripScale = 0.8f;
        Transform grip;

        /// <summary>Anneau doré au bout de la poignée : copie de celui de la branche (même maillage, même matière), à côté du levier.</summary>
        void BuildGrip()
        {
            if (!lever || grip) return;
            MeshFilter model = null;
            foreach (var a in branch)
                if (a && a.highlight && a.highlight.TryGetComponent(out MeshFilter mf) && mf.sharedMesh) { model = mf; break; }
            if (!model) return;
            grip = new GameObject("Anneau_Poignee", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            grip.SetParent(transform, false);                                 // pas sous le levier : le liseré de sa balise copie ses maillages
            grip.GetComponent<MeshFilter>().sharedMesh = model.sharedMesh;
            var r = grip.GetComponent<MeshRenderer>();
            r.sharedMaterial = model.GetComponent<MeshRenderer>().sharedMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Grip();
        }

        void Grip()
        {
            if (!grip) return;
            bool waiting = lever && !lever.IsOn && !(bridge && bridge.IsDown);
            if (grip.gameObject.activeSelf != waiting) grip.gameObject.SetActive(waiting);
            if (!waiting) return;
            grip.position = lever.AttachPoint;
            var cam = Camera.main;
            Vector3 face = cam ? cam.transform.forward : Vector3.forward;
            face.y = 0f;
            if (face.sqrMagnitude > 0.001f) grip.rotation = Quaternion.LookRotation(face.normalized);
            float parent = transform.lossyScale.x > 0.001f ? transform.lossyScale.x : 1f;
            grip.localScale = Vector3.one * (GripScale / parent);
        }

        /// <summary>Caméléons de l'autre côté ou en route par la branche (pont pas encore abaissé).</summary>
        public int Committed
        {
            get
            {
                int n = 0;
                foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning && (Across(c) || committed.Contains(c))) n++;
                return n;
            }
        }

        /// <summary>La branche est fermée : deux sont déjà passés et le pont n'est pas abaissé.</summary>
        public bool BranchClosed => !(bridge && bridge.IsDown) && Committed >= MaxBeforeBridge;

        bool Admits(ChameleonCharacter c)
        {
            if (bridge && bridge.IsDown) return true;
            if (c && (committed.Contains(c) || Across(c))) return true;       // déjà compté : on ne le lâche jamais en route
            return Committed < MaxBeforeBridge;
        }

        bool OnBranch(ChameleonCharacter c) => c.Tongue.Target is TongueAnchor a && branch.Contains(a);

        /// <summary>Suit ceux qui se sont accrochés à la branche jusqu'à ce qu'ils arrivent de l'autre côté ou retombent.</summary>
        void TrackCommitted()
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c) continue;
                if (!c.IsRespawning && OnBranch(c)) committed.Add(c);
                else if (committed.Contains(c) && (c.IsRespawning || Across(c) || (c.Motor.IsGrounded && c.State == CharacterState.Normal)))
                    committed.Remove(c);
            }
        }

        bool bridgeAnnounced;

        protected override void Update()
        {
            base.Update();
            TrackCommitted();
            Rope();
            Grip();
            if (bridgeAnnounced || !IsStarted || IsComplete || !bridge || !bridge.IsDown) return;
            bridgeAnnounced = true;
            Refine(GameText.StepBridgeDown);
        }

        protected override void OnForceComplete() { if (bridge) bridge.ForceDown(); }

        const float FarBankFromBridgeEnd = 0.4f, PitDepth = 0.5f;

        /// <summary>
        /// Pieds sur la rive d'en face (au-delà de la charnière du pont, pas dans le trou). Avant décembre 2026 il fallait être 0,3 m
        /// après le bout du pont : un caméléon posé juste au bord de l'autre rive n'était compté ni passé ni en route, et un troisième
        /// pouvait traverser.
        /// </summary>
        public bool Across(ChameleonCharacter c) =>
            c && c.Feet.z > bridgeEnd.position.z - FarBankFromBridgeEnd && c.Feet.y > bridgeEnd.position.y - PitDepth;

        static ChameleonCharacter FirstBot(CharacterId[] order, System.Func<ChameleonCharacter, bool> ok)
        {
            foreach (var id in order)
            {
                var c = ChameleonCharacter.Find(id);
                if (c && !c.IsHuman && ok(c)) return c;
            }
            return null;
        }

        protected BotOrder WalkAcross(ChameleonCharacter bot) => CrossNarrowBridge(bot, bridgeStart, bridgeEnd);

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (bridge && bridge.IsDown) return IsPastExit(bot) ? DefaultOrder(bot) : WalkAcross(bot);
            if (bot.State == CharacterState.Swinging || bot.Tongue.Target is TongueAnchor || !bot.Motor.IsGrounded) return base.GetOrder(bot);
            if (Across(bot))
            {
                var puller = FirstBot(SwingOrder, Across);
                if (puller == bot) return BotOrder.Tongue(leverStand.position, lever, "tire le levier à la langue");
                return BotOrder.Wait(waitPoint.position + Formation(bot), lever.transform.position, "attend le pont-levis");
            }
            bool someoneAcross = false;
            foreach (var c in ChameleonCharacter.All) if (Across(c)) someoneAcross = true;
            if (!someoneAcross && FirstBot(SwingOrder, c => !Across(c)) == bot && !HumanTrying()) return base.GetOrder(bot);
            // au bord du trou (pas en retrait) : celui qui est passé doit pouvoir atteindre le levier sans que le cadre le retienne
            return BotOrder.Wait(bridgeStart.position - Vector3.forward * 1.2f + Formation(bot) * 0.7f, bridgeEnd.position, "attend le pont-levis");
        }

        /// <summary>Un joueur humain est déjà au bord du trou ou se balance : on lui laisse le premier essai.</summary>
        bool HumanTrying()
        {
            foreach (var c in ChameleonCharacter.All)
                if (c.IsHuman && (c.State == CharacterState.Swinging || Flat(c.Feet - bridgeStart.position) < 2.5f) && Elapsed < 25f) return true;
            return false;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (bridge && bridge.IsDown) return null;
            if (c.State == CharacterState.Swinging) return "Saute pour lâcher la branche au-dessus de l'autre rive !";
            if (Across(c)) return "Tire le levier avec ta langue : le pont-levis va s'abaisser.";
            if (BranchClosed) return "Deux sont déjà passés : attends que le pont-levis s'abaisse.";
            return "Lance ta langue sur la branche pour te balancer de l'autre côté !";
        }
    }
}
