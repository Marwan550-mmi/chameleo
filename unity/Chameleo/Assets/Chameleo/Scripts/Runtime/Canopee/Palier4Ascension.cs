using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>Une branche morte qui se détache : son point de chute est annoncé par la Vigilance de Caléa, bien avant son ombre.</summary>
    [Serializable]
    public class BrancheTombante
    {
        const float ShadowTime = 1.2f;
        public Transform model;
        public Renderer[] renderers;
        public HiddenDanger danger;
        [Tooltip("Axe de la branche au repos (à plat), demi-longueur et demi-largeur (m)")] public Vector3 axis = Vector3.right;
        public float half = 2.6f, width = 0.95f;
        [NonSerialized] public Vector3 offset, dir;
        [NonSerialized] public float lands;
        [NonSerialized] public bool falling;
        [NonSerialized] public MarqueSol sign;

        /// <summary>Ce qu'un joueur voit : la ligne annoncée par Caléa, ou l'ombre de la dernière seconde.</summary>
        public bool Seen => falling && (danger.IsKnown || lands - Time.time < ShadowTime);

        public bool Over(Vector3 lotus, Vector3 p)
        {
            Vector3 d = p - (lotus + offset);
            d.y = 0f;
            float along = Vector3.Dot(d, dir);
            return Mathf.Abs(along) < half + 0.3f && (d - dir * along).magnitude < width;
        }
    }

    /// <summary>
    /// Palier 4, « L'ascension ». Un lotus géant monte dans le tronc creux de l'Arbre-Mère. Quatre étages, un pouvoir chacun : Caléo tranche
    /// le nœud de racines, Caléon couvre l'équipe sous la pluie de sève acide, Caléane révèle les amarres que deux langues arrachent,
    /// Caléa annonce où tomberont les branches. Une erreur fait redescendre le lotus ; personne n'est éliminé.
    /// </summary>
    public class Palier4Ascension : PuzzleZone
    {
        public enum Etage { Embarquement, Noeud, Seve, Amarres, Branches, Arrive }

        public Transform lotus;
        public SpawnGroup riders;
        public float radius = 4.4f, baseY = 14f, topY = 44f;
        public ForcePoint knot;
        public Transform knotHeart;
        public Transform[] knotRoots = Array.Empty<Transform>();
        public ParticleSystem sap;
        public RevealPoint moorVeil;
        public PullBulb[] bulbs = Array.Empty<PullBulb>();
        public Transform[] moors = Array.Empty<Transform>();
        public BrancheTombante[] branches = Array.Empty<BrancheTombante>();

        public const float KnotY = 19.5f, SapLow = 23.5f, SapHigh = 29f, MoorY = 34f;
        const float Speed = 2.1f, SapSpeed = 1.6f, SapFall = 2.4f, LastSpeed = 1.05f, Rim = 0.45f, RevealTime = 12f, BoardTime = 1.2f,
                    KnotGap = 2.35f, KnotHeartGap = 1.25f, KnotClear = 2.05f, WarnTime = 3.6f, FallTime = 0.55f, WaveEvery = 5.2f, Penalty = 1.6f,
                    LostBelow = 3f, DropHeight = 20f;

        public Etage Stage { get; private set; } = Etage.Embarquement;
        public float Height { get; private set; }
        public int KnotHits { get; private set; }
        public int Moored => pulled.Count;
        public int BranchHits { get; private set; }
        public int SapRetreats { get; private set; }
        public bool MoorsShown => Time.time < moorsUntil;
        public override int StepsDone => (int)Stage;
        public override bool WantsReveal => Stage == Etage.Amarres && !MoorsShown && Height > MoorY - 0.1f;

        float boardSince = -1f, moorsUntil = -1f, nextWave, sink;
        int waves;
        bool wasCovered;
        readonly HashSet<PullBulb> pulled = new HashSet<PullBulb>();
        Vector3 lotusRest;
        Vector3[] rootOut;

        /// <summary>
        /// La racine tournée vers la caméra passait devant l'équipe pendant tout le premier étage : elle rejoint l'arrière gauche, et sa
        /// voisine de droite s'écarte. Le nœud garde ses six racines et barre toujours le puits.
        /// </summary>
        void ClearView()
        {
            if (knotRoots.Length < 6) return;
            knotRoots[4].RotateAround(lotus.position, Vector3.up, 90f);
            knotRoots[5].RotateAround(lotus.position, Vector3.up, -30f);
        }
        Renderer[][] moorRenderers;

        bool AllCovered => Cue.Everyone(c => c.IsShielded);
        bool AllAboard => Cue.Everyone(c => Cue.Flat(c.Feet, lotus.position) < radius && Mathf.Abs(c.Feet.y - lotus.position.y) < 1.5f);

        void Awake()
        {
            lotusRest = lotus.position;
            Height = baseY;
            ClearView();
            rootOut = Array.ConvertAll(knotRoots, r => Vector3.ProjectOnPlane(r.position - lotus.position, Vector3.up).normalized);
            moorRenderers = Array.ConvertAll(moors, m => m.GetComponentsInChildren<Renderer>(true));
            foreach (var m in moorRenderers) Cue.Show(m, false);
            foreach (var b in branches) Cue.Show(b.renderers, false);
            Raise(knotHeart, KnotY + KnotHeartGap);
            foreach (var r in knotRoots) Raise(r, KnotY + KnotGap);
            foreach (var m in moors) Raise(m, MoorY);
            Raise(moorVeil.transform, MoorY + 1f);
            knot.available = false;
            knot.Struck += (by, d) => StrikeKnot(by);
            moorVeil.Revealed += (d, by) => { if (Stage == Etage.Amarres) moorsUntil = Time.time + RevealTime; };
            foreach (var b in bulbs) b.Pulled += who => Pull(b, who);
            NervuresLotus.Draw(lotus, radius);
        }

        static void Raise(Transform t, float y) => t.position = new Vector3(t.position.x, y, t.position.z);

        protected override void Update()
        {
            if (IsStarted && !IsComplete) Climb();
            Pose();
            if (Stage != Etage.Embarquement && Stage != Etage.Arrive) KeepAboard();
            if (Stage != Etage.Arrive) return;
            if (IsStarted && !IsComplete) CatchFallen();
            base.Update();
        }

        void Climb()
        {
            switch (Stage)
            {
                case Etage.Embarquement: Boarding(); break;
                case Etage.Noeud: knot.available = RiseTo(KnotY, Speed) && KnotHits < 2; break;
                case Etage.Seve: Sap(); break;
                case Etage.Amarres: Moorings(); break;
                case Etage.Branches: Falling(); break;
            }
        }

        void Pose()
        {
            sink = Mathf.MoveTowards(sink, 0f, Time.deltaTime * 0.9f);
            bool still = Stage == Etage.Embarquement || Stage == Etage.Arrive;
            float sway = still ? 0f : Mathf.Sin(Time.time * 1.3f) * 0.05f;
            lotus.position = new Vector3(lotusRest.x, lotusRest.y + Height - baseY - sink + sway, lotusRest.z);
            bool storm = Stage == Etage.Seve;
            if (sap && sap.isEmitting != storm) { if (storm) sap.Play(); else sap.Stop(); }
            for (int i = 0; i < moors.Length; i++)
            {
                bool shown = Stage == Etage.Amarres && MoorsShown && !pulled.Contains(bulbs[i]);
                Cue.Show(moorRenderers[i], shown);
                bulbs[i].available = shown;
            }
        }

        bool RiseTo(float y, float speed)
        {
            Height = Mathf.MoveTowards(Height, y, speed * Time.deltaTime);
            return Mathf.Approximately(Height, y);
        }

        /// <summary>En débarquant aussi, une chute dans le tronc ramène sur le lotus, pas 30 m plus bas.</summary>
        void CatchFallen()
        {
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsRespawning && c.State == CharacterState.Normal && c.Feet.y < lotus.position.y - LostBelow)
                    c.Teleport(riders.GetPose((int)c.Id).position, c.transform.rotation);
        }

        /// <summary>Le bord des pétales retient : on ne tombe pas du lotus en marche. Sous le nœud, on s'écarte du centre.</summary>
        void KeepAboard()
        {
            float inner = Stage == Etage.Noeud && KnotHits < 2 ? KnotClear * Mathf.InverseLerp(KnotY - 1.6f, KnotY - 0.4f, Height) : 0f;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || c.State != CharacterState.Normal) continue;
                Vector3 d = c.Feet - lotus.position;
                if (d.y < -LostBelow) { c.Teleport(riders.GetPose((int)c.Id).position, c.transform.rotation); continue; }
                d.y = 0f;
                float r = d.magnitude, wanted = Mathf.Clamp(r, inner, radius - Rim);
                if (Mathf.Abs(wanted - r) < 0.01f) continue;
                Vector3 dir = r > 0.05f ? d / r : Quaternion.Euler(0f, 90f * (int)c.Id, 0f) * Vector3.back;
                c.Motor.Controller.Move(dir * Mathf.Clamp(wanted - r, -0.2f, 4f * Time.deltaTime));
            }
        }

        // ------------------------------------------------------------------ étages

        void Boarding()
        {
            if (!AllAboard) { boardSince = -1f; return; }
            if (boardSince < 0f) boardSince = Time.time;
            if (Time.time - boardSince < BoardTime) return;
            Stage = Etage.Noeud;
            checkpoint = riders;                                    // une chute ramène désormais sur le lotus
            AudioManager.Play(Sfx.Rumble, lotus.position, 0.7f);
            FxFactory.Burst(FxKind.Leaves, lotus.position + Vector3.up, new Color(1f, 0.7f, 0.85f), 2f);
        }

        void StrikeKnot(ChameleonCharacter by)
        {
            KnotHits++;
            AudioManager.Play(Sfx.Crack, knotHeart.position);
            GroupCamera.Shake(0.14f, 0.3f);
            FxFactory.Burst(FxKind.Dust, knotHeart.position, new Color(0.7f, 0.5f, 0.3f), 1.6f);
            knotHeart.localScale = Vector3.one * 0.86f;
            if (KnotHits < 2) return;
            knot.available = false;
            AffectionGauge.Add(3f, by);
            StartCoroutine(OpenKnot());
        }

        IEnumerator OpenKnot()
        {
            AudioManager.Play(Sfx.Crumble, knotHeart.position);
            var from = Array.ConvertAll(knotRoots, r => r.position);
            var rot = Array.ConvertAll(knotRoots, r => r.rotation);
            yield return Cue.Over(1.2f, k =>
            {
                float s = Cue.Smooth(k);
                knotHeart.localScale = Vector3.one * Mathf.Max(0.001f, 0.86f * (1f - k * 1.6f));
                for (int i = 0; i < knotRoots.Length; i++)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, rootOut[i]);
                    knotRoots[i].SetPositionAndRotation(from[i] + rootOut[i] * (5.5f * s), Quaternion.AngleAxis(-55f * s, side) * rot[i]);
                }
            });
            knotHeart.gameObject.SetActive(false);
            Stage = Etage.Seve;
        }

        /// <summary>Le rideau de sève ne se traverse que si chacun est sous le dôme ; sinon le lotus flétrit et redescend au bord.</summary>
        void Sap()
        {
            if (Height < SapLow - 0.01f) { RiseTo(SapLow, Speed); return; }
            bool covered = AllCovered;
            if (covered) RiseTo(SapHigh, SapSpeed);
            else
            {
                if (wasCovered && Height > SapLow + 0.5f) SapRetreats++;
                RiseTo(SapLow, SapFall);
                if (Height > SapLow + 0.2f && Time.time > nextWave) Burn();
            }
            wasCovered = covered;
            if (Height < SapHigh - 0.01f) return;
            Stage = Etage.Amarres;
            AudioManager.Play(Sfx.Success, lotus.position, 0.6f);
        }

        void Burn()
        {
            nextWave = Time.time + 0.8f;
            AudioManager.Play(Sfx.Wrong, lotus.position, 0.35f);
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsShielded) FxFactory.Burst(FxKind.Splash, c.Center + Vector3.up * 0.4f, Cue.Venom, 0.6f);
        }

        void Moorings()
        {
            if (!RiseTo(MoorY, Speed) || pulled.Count < bulbs.Length) return;
            Stage = Etage.Branches;
            nextWave = Time.time + 0.8f;
            AudioManager.Play(Sfx.Launch, lotus.position);
            GroupCamera.Shake(0.1f, 0.25f);
        }

        void Pull(PullBulb bulb, ChameleonCharacter who)
        {
            if (Stage != Etage.Amarres || !pulled.Add(bulb)) return;
            bulb.available = false;
            FxFactory.Burst(FxKind.Leaves, bulb.transform.position, Cue.Caleane, 1.6f);
            AudioManager.Play(Sfx.Crack, bulb.transform.position);
            AffectionGauge.Add(2f, who);
        }

        void Falling()
        {
            bool there = RiseTo(topY, LastSpeed);
            if (!there && Time.time > nextWave && topY - Height > 2.5f) Wave();
            // enfoncé par une dernière branche, le lotus se redresse d'abord : sinon on débarque sous le rebord et on tombe au fond de l'arbre
            if (!there || sink > 0.02f || Array.Exists(branches, b => b.falling)) return;
            Stage = Etage.Arrive;
            AudioManager.Play(Sfx.Success, lotus.position);
            FxFactory.Burst(FxKind.Leaves, lotus.position + Vector3.up * 2f, new Color(1f, 0.85f, 0.4f), 2.4f);
        }

        /// <summary>Deux branches par vague, en croix : il reste toujours une bonne part de lotus sûre.</summary>
        void Wave()
        {
            nextWave = Time.time + WaveEvery;
            float turn = UnityEngine.Random.Range(0f, 360f);
            for (int i = 0; i < 2; i++) StartCoroutine(Drop(branches[(waves + i) % branches.Length], Quaternion.Euler(0f, turn + 90f * i, 0f)));
            waves++;
            AudioManager.Play(Sfx.Crumble, lotus.position + Vector3.up * 12f, 0.5f);
        }

        IEnumerator Drop(BrancheTombante b, Quaternion turn)
        {
            if (b.falling) yield break;
            b.falling = true;
            b.dir = turn * Vector3.right;
            b.offset = turn * Vector3.forward * 1.5f;
            b.model.rotation = Quaternion.FromToRotation(b.axis, b.dir);
            b.lands = Time.time + WarnTime;
            b.danger.threatens = (p, h) => b.lands - Time.time < h && b.Over(lotus.position, p);
            b.danger.armed = true;
            float nextSign = 0f;
            while (Time.time < b.lands)
            {
                float left = b.lands - Time.time;
                Vector3 mark = lotus.position + b.offset + Vector3.up * 0.25f;
                b.danger.transform.position = mark;
                Cue.Show(b.renderers, left < FallTime);
                b.model.position = mark + Vector3.up * (0.35f + DropHeight * Mathf.Pow(Mathf.Clamp01(left / FallTime), 1.4f));
                if (Time.time > nextSign) { nextSign = Time.time + 0.35f; Announce(b, mark); }
                Sign(b, 1f - left / WarnTime);
                yield return null;
            }
            b.danger.armed = false;
            b.sign.Hide();
            yield return Smash(b);
            Cue.Show(b.renderers, false);
            b.falling = false;
        }

        /// <summary>Place exacte de la chute, en rouge, qui se remplit jusqu'à l'impact : bien plus tôt avec Caléa, la dernière seconde sans elle.</summary>
        void Sign(BrancheTombante b, float k)
        {
            if (!b.sign) b.sign = MarqueSol.Create(transform, null);
            if (!b.Seen) { b.sign.Hide(); return; }
            b.sign.Lane(lotus.position + b.offset - b.dir * b.half + Vector3.up * 0.06f, b.dir, b.width, 2f * b.half, k);
        }

        /// <summary>Tout le monde voit tomber quelques feuilles sèches.</summary>
        static void Announce(BrancheTombante b, Vector3 mark)
        {
            float along = UnityEngine.Random.Range(-b.half, b.half);
            FxFactory.Burst(FxKind.Leaves, mark + b.dir * along + Vector3.up * 2.5f, new Color(0.7f, 0.55f, 0.35f), 0.5f);
        }

        IEnumerator Smash(BrancheTombante b)
        {
            Vector3 at = lotus.position + b.offset;
            AudioManager.Play(Sfx.Thud, at);
            GroupCamera.Shake(0.12f, 0.2f);
            FxFactory.Burst(FxKind.Dust, at + Vector3.up * 0.4f, new Color(0.75f, 0.68f, 0.55f), 2f);
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || !b.Over(lotus.position, c.Feet)) continue;
                if (!c.ReceiveHit(new HitInfo { origin = at, source = "branche", knockback = 4f })) continue;
                BranchHits++;
                sink = Mathf.Min(sink + Penalty, 3f);                 // le lotus accuse le coup, puis se redresse
                PhoneFeedback.Send(c, PhoneFeedback.Strength.Strong, "", PhoneFeedback.Danger, true);
            }
            Vector3 fling = b.offset.normalized;
            Quaternion rot = b.model.rotation;
            yield return Cue.Over(0.8f, k =>
            {
                b.model.position = lotus.position + b.offset + fling * (8f * k) + Vector3.up * (0.6f + 2.5f * k - 14f * k * k);
                b.model.rotation = Quaternion.AngleAxis(120f * k, b.dir) * rot;
            });
        }

        protected override void OnForceComplete()
        {
            Stage = Etage.Arrive;
            Height = topY;
            KnotHits = 2;
            knot.available = false;
            knotHeart.gameObject.SetActive(false);
            foreach (var r in knotRoots) r.gameObject.SetActive(false);
            Pose();
        }

        // ------------------------------------------------------------------ bots et indices

        const float DomeGather = 2.7f, BotRing = 1.75f, BotDomeRing = 0.9f, BotEdge = 2.9f;

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            Vector3 slot = lotus.position + Formation(bot) * (Stage == Etage.Seve ? BotDomeRing : BotRing), up = lotus.position + Vector3.up * 3f;
            switch (Stage)
            {
                case Etage.Embarquement: return BotOrder.MoveTo(slot, 0.6f, note: "monte sur le lotus");
                case Etage.Noeud when knot.available && bot.Id == CharacterId.Caleo:
                    return BotOrder.Power(lotus.position + Vector3.back * (KnotClear + 0.2f), knotHeart.position, "tranche le nœud");
                case Etage.Seve when bot.Id == CharacterId.Caleon:
                    bool ready = Height > SapLow - 0.1f && !bot.Power.IsActive && Cue.Everyone(c => Cue.Flat(c.Feet, bot.Feet) < DomeGather);
                    return ready ? BotOrder.Power(lotus.position, up, "ouvre le dôme") : Direct(lotus.position, up, "rassemble l'équipe");
                case Etage.Amarres: return MoorOrder(bot, slot, up);
                case Etage.Branches: return DodgeOrder(slot, up);
                case Etage.Arrive:
                    return BotOrder.MoveTo(exitPoint.position + Formation(bot), 0.8f, direct: Cue.Flat(bot.Feet, lotus.position) < radius + 1.5f, note: "débarque");
                default: return Direct(slot, up, "tient bon");
            }
        }

        static BotOrder Direct(Vector3 p, Vector3 look, string note)
        {
            var o = BotOrder.Stay(p, look, note);
            o.direct = true;
            return o;
        }

        static readonly CharacterId[] Pullers = { CharacterId.Calea, CharacterId.Caleon };

        BotOrder MoorOrder(ChameleonCharacter bot, Vector3 slot, Vector3 up)
        {
            if (WantsReveal && bot.Id == CharacterId.Caleane) return BotOrder.Power(lotus.position + Vector3.back, moorVeil.transform.position, "révèle les amarres");
            for (int i = 0; i < bulbs.Length; i++)
            {
                if (!bulbs[i].available) continue;
                var keeper = ChameleonCharacter.Find(Pullers[i]);
                bool mine = keeper == bot || (!keeper || keeper.IsHuman) && bot.Id == CharacterId.Caleo;      // Caléo remplace un joueur occupé ailleurs
                if (!mine) continue;
                Vector3 to = Vector3.ProjectOnPlane(bulbs[i].transform.position - lotus.position, Vector3.up).normalized;
                return BotOrder.Tongue(lotus.position + to * 2.2f, bulbs[i], "arrache l'amarre");
            }
            return Direct(slot, up, "attend les amarres");
        }

        BotOrder DodgeOrder(Vector3 slot, Vector3 up)
        {
            Vector3 out0 = Vector3.ProjectOnPlane(slot - lotus.position, Vector3.up).normalized;
            for (int a = 0; a < 12; a++)
            {
                Vector3 p = a == 0 ? slot : lotus.position + Quaternion.Euler(0f, a * 30f, 0f) * out0 * BotEdge;
                if (!Array.Exists(branches, b => b.Seen && b.Over(lotus.position, p))) return Direct(p, up, "évite les branches");
            }
            return Direct(slot, up, "évite les branches");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            switch (Stage)
            {
                case Etage.Embarquement: return "Montez tous sur le lotus.";
                case Etage.Noeud: return "Caléo : ce nœud nous bloque !";
                case Etage.Seve: return "Serrez-vous sous le dôme de Caléon.";
                case Etage.Amarres: return MoorsShown ? "Deux langues, deux amarres !" : "Caléane : quelque chose retient le lotus.";
                case Etage.Branches: return "Caléa voit où les branches vont tomber.";
                default: return null;
            }
        }
    }
}
