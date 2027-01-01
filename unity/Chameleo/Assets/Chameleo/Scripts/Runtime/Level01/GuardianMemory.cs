using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Le réveil du gardien en jeu de mémoire (palier 7, map 1, refonte du 18/12/2026, demandée après l'audit UX du niveau 1).
    /// À l'arrivée de l'équipe, une courte mise en scène : la caméra glisse vers le géant, il remue, les quatre pierres sortent de
    /// la mousse (une par pouvoir, à sa couleur). Puis il montre une suite de signes : chaque signe s'allume au-dessus de lui, la
    /// pierre du même signe brille et sonne sa note. Les joueurs la refont en marchant sur les pierres. Trois manches très courtes
    /// (2, 3 puis 4 signes, la suite s'allonge d'un signe) ; une erreur fait gronder le géant et rejoue la même manche, sans autre
    /// punition. Les cases au-dessus du géant se remplissent à chaque bon pas, trois gemmes comptent les manches gagnées.
    /// Réussi : une coulée de lumière court des pierres au cœur du géant, qui ouvre les yeux, se lève, s'écarte et salue.
    /// Les commandes ne sont jamais bloquées. Avec au moins un joueur humain, seuls les humains jouent (les bots regardent) ;
    /// sans humain (démo, tests), chaque bot marche sur la pierre de sa couleur quand vient son signe.
    /// </summary>
    public class GuardianMemory : MonoBehaviour
    {
        public enum Phase { Waiting, Intro, Showing, Listening, Wrong, RoundWon, Solving, Solved }

        /// <summary>Longueur de la suite à chaque manche.</summary>
        public static readonly int[] RoundLengths = { 2, 3, 4 };
        const float IntroTime = 2.4f, ReadTime = 2f,                    // un joueur lit d'abord la consigne, puis regarde les signes
                    ShowOn = 0.55f, ShowGap = 0.2f, AfterShow = 0.35f, AfterWrong = 1.4f, AfterRound = 1.2f,
                    ReplayIdle = 12f, CardGap = 1.25f, FlowTime = 0.7f,
                    BoardScale = 1.25f;                                   // cases agrandies le 22/12 : lisibles sur une télé vue de loin
        static readonly float[] Notes = { 1f, 1.26f, 1.5f, 2f };             // do, mi, sol, do : une note par pierre
        static readonly Color Gold = new Color(1f, 0.82f, 0.3f), Red = new Color(1f, 0.3f, 0.25f), Slate = new Color(0.32f, 0.33f, 0.38f), Waiting = new Color(0.88f, 0.89f, 0.94f);

        public RuneDial[] stones = new RuneDial[0];
        public Transform display;
        public StoneGiant giant;
        public int seed = -1;

        public Phase State { get; private set; } = Phase.Waiting;
        /// <summary>Manche en cours (0 à 2) ; 3 une fois réussi.</summary>
        public int Round { get; private set; }
        /// <summary>Bons pas dans la manche en cours.</summary>
        public int Progress { get; private set; }
        public int Mistakes { get; private set; }
        public int Replays { get; private set; }
        /// <summary>Ordre complet des pierres (indices dans <see cref="stones"/>) ; la manche n utilise les RoundLengths[n] premières.</summary>
        public int[] Sequence { get; private set; } = new int[0];
        public bool IsSolved => State == Phase.Solving || State == Phase.Solved;
        public int Length => Round < RoundLengths.Length ? Mathf.Min(RoundLengths[Round], Sequence.Length) : 0;
        public event Action<int> RoundWon;
        public event Action Solved;

        /// <summary>Pierre attendue maintenant (null hors de l'écoute).</summary>
        public RuneDial NextStone => State == Phase.Listening && Progress < Length ? stones[Sequence[Progress]] : null;

        public static bool HumansPlay
        {
            get { foreach (var c in ChameleonCharacter.All) if (c && c.IsHuman) return true; return false; }
        }

        readonly List<Material> owned = new List<Material>();
        readonly List<TextMeshPro> cards = new List<TextMeshPro>();
        readonly List<Renderer> gems = new List<Renderer>();
        Transform board;
        LineRenderer flow;
        float phaseAt, lastPress, intro = IntroTime;
        int shownSteps;
        bool built;

        // ------------------------------------------------------------------ déroulé

        /// <summary>L'équipe arrive : mise en scène, puis première manche.</summary>
        public void Begin()
        {
            if (State != Phase.Waiting) return;
            Build();
            Enter(Phase.Intro);
            if (HumansPlay) intro += ReadTime;
            KeepVisible(true);                                                // aucun message ne cache les cases ni les pierres
            if (giant) giant.quietSnores = true;                              // ses « z » passeraient devant les cases
            foreach (var s in stones) if (s) s.Wake();
            if (GroupCamera.Main && giant) GroupCamera.Main.Peek(giant.HeadPosition, intro + ShowLength(0) + 0.6f, 0.55f);
            GroupCamera.Shake(0.12f, 0.6f);
            AudioManager.Play(Sfx.Rumble, giant ? giant.Core.position : transform.position);
            if (giant) FxFactory.Burst(FxKind.Dust, giant.transform.position, new Color(0.62f, 0.58f, 0.55f), 1.4f);
        }

        /// <summary>Reprise directe (fin de palier forcée, point de contrôle) : énigme réussie, sans mise en scène.</summary>
        public void ForceSolve()
        {
            Build();
            foreach (var s in stones) if (s) { s.Wake(); s.Lock(); }
            Round = RoundLengths.Length;
            Enter(Phase.Solved);
            if (board) board.gameObject.SetActive(false);
            KeepVisible(false);
        }

        /// <summary>Cases du gardien et pierres au sol : les messages leur laissent la place tant que l'énigme dure.</summary>
        void KeepVisible(bool on)
        {
            if (on && board) HudForet.KeepInView.Add(board);
            else HudForet.KeepInView.Remove(board);
            foreach (var s in stones)
            {
                if (!s) continue;
                if (on) HudForet.KeepSpots[s.transform] = s.radius;
                else HudForet.KeepSpots.Remove(s.transform);
            }
        }

        void Enter(Phase p)
        {
            State = p;
            phaseAt = Time.time;
        }

        static float ShowLength(int round) => RoundLengths[Mathf.Clamp(round, 0, RoundLengths.Length - 1)] * (ShowOn + ShowGap);

        void StartShow()
        {
            Progress = 0;
            shownSteps = 0;
            Enter(Phase.Showing);
            Layout(Length);
            for (int i = 0; i < cards.Count; i++) Card(i, null, Waiting);
        }

        void Update()
        {
            if (!built) return;
            float t = Time.time - phaseAt;
            switch (State)
            {
                case Phase.Intro:
                    if (t >= intro) StartShow();
                    break;
                case Phase.Showing:
                    Show(t);
                    break;
                case Phase.Listening:
                    if (Progress == 0 && Time.time - lastPress > ReplayIdle) { Replays++; StartShow(); }   // personne n'a bougé : il remontre
                    break;
                case Phase.Wrong:
                    if (t >= AfterWrong) StartShow();
                    break;
                case Phase.RoundWon:
                    if (t >= AfterRound) StartShow();
                    break;
                case Phase.Solving:
                    Flow(t);
                    break;
            }
            Face();
        }

        void Show(float t)
        {
            int n = Length;
            while (shownSteps < n && t >= shownSteps * (ShowOn + ShowGap))
            {
                int k = shownSteps++;
                int stone = Sequence[k];
                var id = RuneDial.Symbols[stones[stone].Current];
                Card(k, PowerColors.Icon(id), PowerColors.Of(id));
                stones[stone].Flash(Color.white, ShowOn);
                AudioManager.PlayNote(Sfx.Ring, Notes[stone % Notes.Length], 0.9f);
            }
            // chaque signe ne reste allumé que le temps de sa note : la suite se retient, elle ne se lit pas
            for (int i = 0; i < shownSteps; i++)
                if (t - i * (ShowOn + ShowGap) > ShowOn) Card(i, "?", Waiting);
            if (t < n * (ShowOn + ShowGap) + AfterShow) return;
            for (int i = 0; i < n; i++) Card(i, "?", Waiting);
            foreach (var s in stones) if (s) { s.Rearm(); FxFactory.Pulse(s.transform.position, s.radius * 2.4f, Color.white); }
            AudioManager.PlayUI(Sfx.UiObjective, 0.7f);
            lastPress = Time.time;
            Enter(Phase.Listening);
        }

        void OnPressed(RuneDial stone, ChameleonCharacter by)
        {
            if (State != Phase.Listening || !by) return;
            if (HumansPlay && !by.IsHuman) return;                 // les bots regardent : le joueur garde l'énigme
            lastPress = Time.time;
            int index = Array.IndexOf(stones, stone);
            if (index == Sequence[Progress])
            {
                var id = RuneDial.Symbols[stone.Current];
                Card(Progress, PowerColors.Icon(id), Gold);
                stone.Flash(Gold, 0.45f);
                AudioManager.PlayNote(Sfx.Ring, Notes[index % Notes.Length], 1f);
                Progress++;
                if (Progress < Length) return;
                gems[Round].sharedMaterial.color = Gold;
                FxFactory.Burst(FxKind.Sparkle, gems[Round].transform.position, Gold, 1f);
                AudioManager.Play(Sfx.Success, stone.transform.position);
                RoundWon?.Invoke(Round);
                Round++;
                if (Round >= RoundLengths.Length) Solve();
                else Enter(Phase.RoundWon);
                return;
            }
            Mistakes++;
            stone.Flash(Red, 0.6f);
            for (int i = 0; i < Length; i++) Card(i, i < Progress ? cards[i].text : UIIcon.X, Red);
            AudioManager.Play(Sfx.Wrong, stone.transform.position);
            AudioManager.Play(Sfx.Rumble, giant ? giant.Core.position : stone.transform.position, 0.6f);
            GroupCamera.Shake(0.08f, 0.3f);
            Enter(Phase.Wrong);
        }

        void Solve()
        {
            Enter(Phase.Solving);
            foreach (var s in stones) if (s) s.Lock();
            if (flow) flow.gameObject.SetActive(true);
            AudioManager.Play(Sfx.Reveal, giant ? giant.Core.position : transform.position);
        }

        /// <summary>Coulée de lumière des pierres au cœur du géant, puis il se réveille, apaisé.</summary>
        void Flow(float t)
        {
            Vector3 a = Center() + Vector3.up * 0.2f, b = giant ? giant.Core.position : a + Vector3.up * 3f;
            float u = Mathf.Clamp01(t / FlowTime);
            if (flow)
            {
                for (int i = 0; i < flow.positionCount; i++)
                {
                    float k = u * i / (flow.positionCount - 1f);
                    flow.SetPosition(i, Vector3.Lerp(a, b, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.2f));
                }
                float fade = Mathf.Clamp01(2.6f - t);
                flow.startColor = new Color(Gold.r, Gold.g, Gold.b, 0.9f * fade);
                flow.endColor = new Color(1f, 1f, 1f, 0.9f * fade);
            }
            if (u < 1f || !giant) { if (!giant && u >= 1f) Finish(); return; }
            if (giant.State == StoneGiant.Mood.Asleep) giant.Wake();
            if (giant.State == StoneGiant.Mood.Waking && giant.EyesOpen >= 0.95f) giant.Calm();   // il se réveille apaisé : il ne tire pas
            if (giant.State >= StoneGiant.Mood.Calming) Finish();
        }

        void Finish()
        {
            Enter(Phase.Solved);
            if (flow) flow.gameObject.SetActive(false);
            if (board) board.gameObject.SetActive(false);
            KeepVisible(false);
            Solved?.Invoke();
        }

        // ------------------------------------------------------------------ affichage au-dessus du géant

        void Card(int i, string text, Color color)
        {
            if (i < 0 || i >= cards.Count) return;
            var c = cards[i];
            if (text == null) text = "?";
            if (c.text != text) c.transform.localScale = Vector3.one * 1.35f;
            c.text = text;
            c.font = text == "?" ? UITheme.DisplayFont : UITheme.IconFont;
            c.color = color;
        }

        void Layout(int n)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i].transform.parent;
                card.gameObject.SetActive(i < n);
                card.localPosition = new Vector3((i - (n - 1) * 0.5f) * CardGap, 0f, 0f);
            }
        }

        void Face()
        {
            if (!board || !board.gameObject.activeSelf) return;
            var cam = Camera.main;
            if (cam) board.rotation = Quaternion.LookRotation(board.position - cam.transform.position, Vector3.up);
            foreach (var c in cards)
                c.transform.localScale = Vector3.MoveTowards(c.transform.localScale, Vector3.one, Time.deltaTime * 2.5f);
        }

        Vector3 Center()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var s in stones) if (s) { sum += s.transform.position; n++; }
            return n > 0 ? sum / n : transform.position;
        }

        // ------------------------------------------------------------------ fabrication (au lancement)

        void Start() => Build();

        void Build()
        {
            if (built) return;
            built = true;
            for (int i = 0; i < stones.Length; i++)
                if (stones[i])
                {
                    stones[i].SetSign(i % RuneDial.Symbols.Length);
                    stones[i].Pressed += OnPressed;
                }
            var random = seed >= 0 ? new System.Random(seed) : new System.Random(Environment.TickCount);
            var order = new List<int>();
            for (int i = 0; i < stones.Length; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            Sequence = order.ToArray();

            board = new GameObject("Memoire_Du_Gardien").transform;
            board.SetParent(transform, false);
            board.localScale = Vector3.one * BoardScale;
            // au-dessus de la rangée de pierres, un peu vers le géant : au centre de l'image (au-dessus du géant, à droite, les cases
            // sortaient du cadre en 16:9 — vu sur les captures du test) et on lit d'un même regard le signe et sa pierre
            Vector3 toward = giant ? giant.transform.position - Center() : Vector3.zero;
            toward.y = 0f;
            // agrandies, les cases montent d'autant : les gemmes des manches restent à leur hauteur, au-dessus des têtes
            board.position = Center() + Vector3.up * (2.6f + 0.95f * (BoardScale - 1f)) + (toward.sqrMagnitude > 0.01f ? toward.normalized * 0.8f : Vector3.zero);
            var back = Own(new Material(MaterialLibrary.Unlit(new Color(0.08f, 0.07f, 0.1f))));
            MaterialLibrary.MakeTransparent(back, false);
            back.color = new Color(0.08f, 0.07f, 0.1f, 0.84f);
            for (int i = 0; i < RoundLengths[RoundLengths.Length - 1]; i++)
            {
                var card = new GameObject("Case_" + (i + 1)).transform;
                card.SetParent(board, false);
                var disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(disc.GetComponent<Collider>());
                disc.name = "Fond";
                disc.transform.SetParent(card, false);
                disc.transform.localPosition = new Vector3(0f, 0f, 0.02f);
                disc.transform.localScale = Vector3.one * 1.05f;
                var dr = disc.GetComponent<Renderer>();
                dr.sharedMaterial = back;
                dr.shadowCastingMode = ShadowCastingMode.Off;
                var go = new GameObject("Signe", typeof(TextMeshPro));
                go.transform.SetParent(card, false);
                var t = go.GetComponent<TextMeshPro>();
                t.font = UITheme.DisplayFont;
                t.fontSize = 8f;
                t.alignment = TextAlignmentOptions.Center;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.rectTransform.sizeDelta = new Vector2(1.2f, 1.2f);
                t.outlineWidth = 0.22f;
                t.outlineColor = new Color32(20, 18, 26, 255);
                t.text = "?";
                t.color = Waiting;
                t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                cards.Add(t);
                card.gameObject.SetActive(false);
            }
            for (int i = 0; i < RoundLengths.Length; i++)                     // trois gemmes : les manches gagnées
            {
                var gem = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(gem.GetComponent<Collider>());
                gem.name = "Manche_" + (i + 1);
                gem.transform.SetParent(board, false);
                gem.transform.localPosition = new Vector3((i - 1) * 0.55f, -0.95f, 0f);
                gem.transform.localScale = Vector3.one * 0.32f;
                var r = gem.GetComponent<Renderer>();
                r.sharedMaterial = Own(new Material(MaterialLibrary.Unlit(Slate)));
                r.shadowCastingMode = ShadowCastingMode.Off;
                gems.Add(r);
            }

            var flowGo = new GameObject("Coulee_De_Lumiere", typeof(LineRenderer));
            flowGo.transform.SetParent(transform, false);
            flow = flowGo.GetComponent<LineRenderer>();
            flow.positionCount = 16;
            flow.useWorldSpace = true;
            flow.widthMultiplier = 0.24f;
            flow.sharedMaterial = MaterialLibrary.Particle(true);
            flow.shadowCastingMode = ShadowCastingMode.Off;
            flowGo.SetActive(false);
        }

        Material Own(Material m)
        {
            owned.Add(m);
            return m;
        }

        void OnDestroy()
        {
            HudForet.KeepInView.Remove(board);                                // même détruits avec la scène : les références sortent du registre
            HudForet.KeepSpots.Clear();
            foreach (var s in stones) if (s) s.Pressed -= OnPressed;
            foreach (var m in owned) if (m) Destroy(m);
        }
    }
}
