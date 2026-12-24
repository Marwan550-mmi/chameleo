using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Le combat contre Venon, en trois actes et un dernier geste. On ne vide pas une barre de vie : chaque acte est une attaque à lire,
    /// puis une ouverture que les quatre pouvoirs saisissent ensemble, jamais un seul joueur pendant que les autres regardent.
    /// La morsure : Caléa voit où il va tomber, tous esquivent ; crocs plantés, Caléon bloque la gueule et Caléane montre le nœud de
    /// venin pendant que Caléo prend son élan. Le venin : la grande boule est une passe à quatre (dôme, visée, prisme, frappe).
    /// La brume : Caléa sent le vrai, Caléane dissipe les ombres, Caléon l'arrête de face, Caléo l'envoie au sol. Enfin, les quatre
    /// pouvoirs dans le même souffle le libèrent. Chaque coup réussi fait refleurir la Couronne et rend une part de ses écailles à Venon.
    /// </summary>
    public class CombatVenon : MonoBehaviour
    {
        public enum Acte { Attente, Morsure, Venin, Brume, Coeur, Paix }

        const float BiteRadius = 3.1f, BiteRear = 0.75f, BiteTrack = 0.85f, BiteLock = 0.78f, SightBonus = 0.55f, ThrustTime = 0.2f, StuckTime = 7f,
                    BallRadius = 2.3f, BallTime = 1.15f, BallGap = 0.62f, PoolTime = 7.5f, PoolTick = 0.35f, BallWarn = 0.55f, SmashReach = 7.5f, SmashTime = 0.9f, BigCharge = 1.1f, BigSpeed = 10.5f, BigTurn = 1.6f, BigCall = 2.6f,
                    BigLife = 5f, DomeCatch = 4.6f, BigHit = 2.1f, SweepHalf = 62f, SweepTime = 1.15f, SweepWarn = 1.25f, SweepWidth = 1.5f,
                    GuardReach = 12.5f, GuardHeight = 8.5f, Dive = 14f, ShadowSpread = 44f, HeroBound = 14.5f,
                    PassTime = 6.5f, SenseTime = 6f, UpperTime = 4.5f, SelfHelp = 2.6f, FarReach = 60f, Reach = 5.2f,
                    LaneHalf = 2.7f, LaneShift = 7.4f, LaneWarn = 2f, LaneLock = 0.75f, LaneTime = 0.85f, LaneLength = 25f, DomeCall = 1.75f,
                    BreathTime = 3f, BreathGrow = 0.4f, BreathRest = 0.9f, AutoCall = 32f,
                    LeadTime = 0.75f, BackWarn = 0.55f, AmbushHaste = 0.88f, SnapHaste = 0.95f, RushHaste = 0.9f, AmbushGap = 0.35f, TailReach = 22f;
        const int HitsPerAct = 2, Balls = 4, MissesBeforeHelp = 3, Colours = 4, AllHits = 6, StrictBreaths = 4;
        const float FloodOut = 15.2f, FloodIn = 10.4f;

        public static CombatVenon Current { get; private set; }
        public Acte Act { get; private set; }
        public int Hits { get; private set; }
        public int Restarts { get; private set; }
        public int Wounds { get; private set; }
        /// <summary>Pouvoirs donnés pendant chaque acte (contrôle : personne n'est spectateur).</summary>
        public readonly Dictionary<Acte, HashSet<CharacterId>> Roles = new Dictionary<Acte, HashSet<CharacterId>>();

        Venon boss;
        Venon[] shadows;
        Combattant hero;
        CameraCombat cam;
        FusionCinematic fusion;
        FinaleCouronne stage;
        Material venom;
        readonly List<MarqueSol> marks = new List<MarqueSol>();
        readonly List<(MarqueSol mark, float until)> pools = new List<(MarqueSol, float)>();
        readonly HashSet<CharacterId> calls = new HashSet<CharacterId>();
        SceauxCombat seals;
        Renderer knot;
        MarqueSol flood;
        bool struck, wounded, chained;
        int actHits, misses, retries;
        /// <summary>Groupe en difficulté dans cet acte (ouvertures manquées, reprises) : Venon retient ses attaques en plus.</summary>
        int Mercy => misses + 2 * retries;
        float nextPoolTick, frozen = -1f, resume = 1f, thaw;

        public void Init(FinaleCouronne owner, FusionCinematic cinematic, Combattant fighter, CameraCombat view, Venon serpent, Venon[] doubles, Material venomMaterial)
        {
            Current = this;
            stage = owner;
            fusion = cinematic;
            hero = fighter;
            cam = view;
            boss = serpent;
            boss.tailLength = TailReach;                                         // à 15 m, elle n'atteignait que la moitié de l'arène : il suffisait de rester en face
            shadows = doubles;
            venom = Swamp(venomMaterial);
            hero.Punched += () => struck = true;
            hero.Called += OnCalled;
            seals = SceauxCombat.Create(transform);
            hero.Foe = () => boss.Head;
            knot = fusion.Fx.Glow("Noeud_Venin", PrimitiveType.Sphere, Cue.Caleane, 1.2f, 1.6f, 1.2f);
            knot.transform.localScale = Vector3.zero;
            hero.Licked += CleanPool;
        }

        /// <summary>
        /// Venin du combat : eau noire à liseré acide. Le vert vif d'origine se confondait avec l'herbe de la Couronne : on ne voyait pas
        /// un danger. Copie en mémoire, la matière du projet ne change pas.
        /// </summary>
        static Material Swamp(Material source)
        {
            var m = new Material(source) { name = "M_Venin_Combat" };
            m.SetColor("_Deep", new Color(0.02f, 0.05f, 0.07f));
            m.SetColor("_Shallow", new Color(0.05f, 0.17f, 0.15f));
            m.SetColor("_FoamColor", new Color(0.72f, 1f, 0.12f));
            m.SetFloat("_Venom", 0.12f);
            m.SetFloat("_Alpha", 0.96f);
            return m;
        }

        void OnDestroy()
        {
            if (venom) Destroy(venom);
            if (Current == this) Current = null;
            if (frozen > 0f && Mathf.Approximately(Time.timeScale, frozen)) Time.timeScale = resume;
        }

        void OnCalled(CharacterId id)
        {
            calls.Add(id);
            if (!Roles.TryGetValue(Act, out var who)) Roles[Act] = who = new HashSet<CharacterId>();
            who.Add(id);
            if (id == CharacterId.Caleane) Purify();
        }

        public IEnumerator Fight()
        {
            hero.Playing = true;
            yield return Play(Acte.Morsure, "Esquivez, puis brisez le nœud de venin ensemble !", BiteRound);
            yield return Play(Acte.Venin, "Arrêtez la grande boule, puis renvoyez-la à quatre !", VenomRound);
            AmbianceCanopee.Main.Mist = 1f;
            yield return Play(Acte.Brume, "Trouvez le vrai Venon, puis arrêtez-le de face !", MistRound);
            AmbianceCanopee.Main.Mist = 0f;
            yield return Heart();
        }

        /// <summary>
        /// Un acte se rejoue tant que Venon n'a pas été touché deux fois ; équipe éteinte : l'acte reprend, jamais tout le combat.
        /// Aucune consigne d'avance : la phrase ne vient qu'après deux ouvertures manquées.
        /// </summary>
        IEnumerator Play(Acte act, string hint, Func<IEnumerator> round)
        {
            Act = act;
            actHits = misses = retries = 0;
            Debug.Log($"VENON acte={act} t={Time.time:0.0} coups={Hits}");
            yield return Tighten((int)act - 1);
            while (actHits < HitsPerAct)
            {
                int before = misses;
                yield return round();
                if (hero.Down) yield return Recover();
                else if (misses > before && misses == 2) fusion.Overlay.Say(hint, 3f);
            }
            ClearPools();
        }

        /// <summary>Entrée d'acte : l'image recule pour montrer tout son corps, qui se resserre d'un cran et monte ; la musique presse.</summary>
        IEnumerator Tighten(int level)
        {
            Vector3 c = boss.arena.position;
            AudioManager.MusicTension(1f + 0.055f * level, 0.85f + 0.12f * level);
            float r0 = boss.ringRadius, h0 = boss.ringHeight, r1 = 19.5f - 0.7f * level, h1 = 0.9f + 0.85f * level;
            if (level == 0) { Guard(); yield return new WaitForSeconds(0.8f); yield break; }
            cam.Plan(c + new Vector3(level == 1 ? 9f : -9f, 17f, -27f), c + new Vector3(0f, 3f, 2f), 50f, 3.6f);
            AudioManager.Play(Sfx.Rumble, c);
            cam.Shake(0.2f, 1.6f);
            if (!flood) flood = MarqueSol.Create(transform, venom);
            yield return Cue.Over(level == 1 ? 1.5f : 0.8f, k =>
            {
                float s = Cue.Smooth(k);
                Flood(level == 1 ? s : 1f - s);
                boss.ringRadius = Mathf.Lerp(r0, r1, s);
                boss.ringHeight = Mathf.Lerp(h0, h1, s);
                Guard();
                boss.Jaw = k > 0.55f ? 1f : 0.12f;
            });
            AudioManager.Play(Sfx.Hiss, boss.Head);
            Cue.Buzz(PhoneFeedback.Strength.Medium);
            cam.Shake(0.35f, 0.6f);
            yield return new WaitForSeconds(level == 1 ? 0.3f : 0.1f);
            cam.Follow();
        }

        /// <summary>Acte du venin : il déborde du ruisseau et noie le bord du terrain (0 → 1) ; à la brume, il se retire.</summary>
        void Flood(float k)
        {
            float shore = Mathf.Lerp(FloodOut, FloodIn, k);
            hero.Bound = Mathf.Min(Combattant.WideBound, shore - 0.4f);
            if (k > 0.01f) flood.Flood(boss.arena.position, shore, FloodOut + 0.6f);
            else flood.Vanish();
        }

        IEnumerator Recover()
        {
            Restarts++;
            retries++;
            Debug.Log($"VENON reprise de l'acte {Act} t={Time.time:0.0}");
            hero.Rest();
            Release();
            ClearPools();
            stage.Wilt(actHits);
            Hits -= actHits;
            stage.Progress(Hits / (float)AllHits);
            actHits = 0;
            fusion.Overlay.Say("Restez unis… on recommence !", 1.6f);
            Guard();
            for (int i = 0; i < Colours; i++)
            {
                yield return new WaitForSeconds(0.4f);
                hero.Restore(1);
                AudioManager.Play(Sfx.Ring, hero.Position, 0.5f);
            }
            hero.Playing = true;
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>Plus rien en cours : ni cible au sol, ni pouvoir attendu (les flaques restent).</summary>
        void Release()
        {
            EndChain();
            hero.Prey = null;
            hero.JumpAt = -1f;
            hero.Threats.RemoveAll(t => !pools.Exists(p => Cue.Flat(p.mark.transform.position, t.at) < 0.05f));
            foreach (var m in marks) m.Hide();
        }

        // ------------------------------------------------------------------ outils

        Vector3 Floor(Vector3 p) => new Vector3(p.x, boss.arena.position.y, p.z);
        Vector3 Inside(Vector3 p) => boss.arena.position + Vector3.ClampMagnitude(Floor(p) - boss.arena.position, Mathf.Min(HeroBound, hero.Bound));
        bool HeroIn(Vector3 at, float radius) => Cue.Flat(hero.Position, at) < radius;

        void Wound(Vector3 from, string by)
        {
            if (!hero.Hurt(from)) return;
            Wounds++;
            Debug.Log($"VENON blessure {Wounds} ({by}, {Act}) t={Time.time:0.0}");
            cam.Shake(0.3f, 0.3f);
        }

        // ------------------------------------------------------------------ l'enchaînement à quatre

        /// <summary>Les ouvertures durent plus longtemps après chaque échec.</summary>
        float Slack => 1f + 0.25f * Mathf.Min(misses, MissesBeforeHelp);

        /// <summary>
        /// Une ouverture : chaque étape attend un ou plusieurs pouvoirs, dans n'importe quel ordre au sein de l'étape. Un sceau se pose là
        /// où chacun agit. Résultat dans <see cref="chained"/>. Après trois échecs, un pouvoir qui tarde se donne seul : jamais bloqué.
        /// </summary>
        IEnumerator Chain(float time, Func<CharacterId, Vector3> at, Action<float> tick, Action<CharacterId> given, params CharacterId[][] steps)
        {
            chained = false;
            int notes = 0;
            float t = 0f;
            foreach (var step in steps)
            {
                var left = new List<CharacterId>(step);
                calls.Clear();
                struck = false;
                foreach (var id in step)
                {
                    var who = id;
                    hero.Ask(id);
                    seals.Show(id, () => at(who));
                }
                for (float began = t; left.Count > 0; t += Time.deltaTime)
                {
                    if (hero.Down || t >= time) { EndChain(); yield break; }
                    bool help = misses >= MissesBeforeHelp && t - began > SelfHelp;
                    for (int i = left.Count - 1; i >= 0; i--)
                    {
                        var id = left[i];
                        if (!help && !Answered(id)) continue;
                        left.RemoveAt(i);
                        hero.Unask(id);
                        seals.Done(id);
                        Answer(id, at(id), notes++);
                        given?.Invoke(id);
                    }
                    calls.Clear();
                    struck = false;
                    seals.Left = 1f - t / time;
                    tick(t);
                    yield return null;
                }
            }
            EndChain();
            chained = true;
        }

        /// <summary>
        /// Une occasion à saisir pendant l'attaque (éclater les boules, purifier les flaques, parer la queue) : son sceau apparaît, sans
        /// punition si personne ne répond. Personne n'attend plus la grande boule les bras croisés.
        /// </summary>
        IEnumerator Invite(CharacterId id, Func<Vector3> at, Func<bool> open)
        {
            bool heard = false;
            void Hear(CharacterId who) => heard |= who == id;
            hero.Called += Hear;
            hero.Ask(id);
            seals.Left = 1f;
            seals.Show(id, at);
            while (open() && !heard && !hero.Down) yield return null;
            hero.Called -= Hear;
            hero.Unask(id);
            if (heard) seals.Done(id); else seals.Withdraw(id);
        }

        bool Answered(CharacterId id) => id == CharacterId.Caleo
            ? struck && (!hero.Prey.HasValue || HeroIn(hero.Prey.Value, hero.PunchReach))
            : calls.Contains(id);

        /// <summary>Chaque réponse s'entend un ton plus haut que la précédente : l'accord se construit à quatre.</summary>
        void Answer(CharacterId id, Vector3 at, int note)
        {
            AudioManager.PlayNote(Sfx.Ring, 0.84f + 0.17f * note, 0.8f);
            FxFactory.Burst(FxKind.Sparkle, at, Cue.Of(id), 2.6f);
            cam.Punch(1.2f);
            StartCoroutine(Freeze(0.035f));
        }

        void EndChain()
        {
            hero.UnaskAll();
            hero.PunchReach = Reach;
            seals.Hide();
            seals.Left = 1f;
            knot.transform.localScale = Vector3.zero;
        }

        /// <summary>Arrêt bref de l'image sur un coup porté. S'efface devant la pause, qui règle elle-même le temps.</summary>
        IEnumerator Freeze(float seconds)
        {
            if (Time.timeScale <= 0f || UISettings.ReducedMotion) yield break;
            thaw = Mathf.Max(thaw, Time.unscaledTime + seconds);
            if (frozen > 0f)                                                     // déjà figée : on prolonge seulement
            {
                while (frozen > 0f) yield return null;
                yield break;
            }
            resume = Time.timeScale;
            Time.timeScale = frozen = resume * 0.04f;
            while (Time.unscaledTime < thaw && Mathf.Approximately(Time.timeScale, frozen)) yield return null;
            if (Mathf.Approximately(Time.timeScale, frozen)) Time.timeScale = resume;
            frozen = -1f;
        }

        /// <summary>Le nœud de venin sur son front : violet tant qu'il est caché au cœur des écailles, orange quand il est à briser.</summary>
        void Knot(bool open)
        {
            knot.transform.position = boss.Brow;
            knot.transform.localScale = Vector3.one * ((open ? 1.7f : 0.8f) + 0.18f * Mathf.Sin(Time.time * (open ? 15f : 7f)));
            FusionFx.SetGlow(knot, open ? Cue.Caleo : Cue.Caleane, open ? 1.6f : 0.7f, 1.6f, 1.2f);
        }

        MarqueSol Mark()
        {
            foreach (var m in marks) if (m.Free) return m;
            var made = MarqueSol.Create(transform, null);
            marks.Add(made);
            return made;
        }

        void Guard()
        {
            boss.Calm();
            boss.Jaw = 0.12f;
            boss.Flare = 1f;
            boss.Guard(hero.Heart, GuardReach, GuardHeight);
        }

        /// <summary>Patiente en gardant l'œil sur le combattant ; Venon glisse le long du rebord.</summary>
        IEnumerator Prowl(float seconds, float toAngle)
        {
            float from = boss.BaseAngle;
            yield return Cue.Over(seconds, k =>
            {
                boss.BaseAngle = Mathf.Lerp(from, toAngle, Cue.Smooth(k));
                Guard();
                PoolsBite();
            });
        }

        IEnumerator Watch(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { Guard(); PoolsBite(); yield return null; }
        }

        /// <summary>Coup porté : arrêt bref, puis une réaction propre à l'acte, plus forte à chaque fois.</summary>
        IEnumerator Wounded(Color flash)
        {
            wounded = true;
            misses = 0;
            Hits++;
            actHits++;
            Release();
            float force = Hits / (float)AllHits;
            Vector3 outward = Venon.Dir(boss.BaseAngle), side = Venon.Dir(boss.BaseAngle + 90f), c = boss.arena.position;
            boss.Flash(flash * (1f + force));
            boss.Calm();
            boss.Jaw = 1f;
            cam.Punch(4f + 5f * force);
            cam.Shake(0.4f + 0.35f * force, 0.45f + 0.3f * force);
            AudioManager.Play(Sfx.Crack, boss.Head);
            AudioManager.Play(Sfx.Thud, boss.Head);
            AudioManager.PlayNote(Sfx.Drum, 1.1f - 0.35f * force, 1f);
            FxFactory.Burst(FxKind.Confetti, boss.Head, flash, 3f + 2f * force);
            FxFactory.Burst(FxKind.Sparkle, boss.Head, Color.white, 3f + 2f * force);
            FxFactory.Pulse(Floor(boss.Head) + Vector3.up * 0.2f, 9f + 7f * force, flash);
            Cue.Buzz(force > 0.6f ? PhoneFeedback.Strength.Strong : PhoneFeedback.Strength.Medium);
            hero.Restore(1);
            Debug.Log($"VENON touché {Hits}/6 t={Time.time:0.0}");
            yield return Freeze(0.08f + 0.09f * force);
            AudioManager.Play(Sfx.Hiss, boss.Head);
            stage.Bloom(Hits - 1);
            stage.Progress(force);
            switch (Act)
            {
                case Acte.Morsure:                                               // il se rejette en arrière
                    boss.HeadGoal = c + outward * 16f + Vector3.up * 11f;
                    boss.LookGoal = Quaternion.LookRotation(Vector3.up * 0.9f - outward, Vector3.up);
                    yield return new WaitForSeconds(1.4f);
                    break;
                case Acte.Venin:                                                 // il s'étrangle avec son propre venin
                    yield return Cue.Over(1.5f, k =>
                    {
                        float a = k * 15f, fade = 1f - k;
                        boss.HeadGoal = c + outward * 14f + side * (5f * Mathf.Sin(a) * fade) + Vector3.up * (8.5f + 2.5f * Mathf.Cos(a) * fade);
                        boss.LookGoal = Quaternion.LookRotation(Vector3.up * (0.7f * Mathf.Cos(a)) - outward + side * (0.6f * Mathf.Sin(a)));
                        boss.Jaw = 0.55f + 0.45f * Mathf.Sin(a * 2f);
                    });
                    break;
                default:                                                         // il est jeté au sol, puis se traîne vers le rebord
                    Vector3 up = boss.Head + Vector3.up * 5f + outward * 3f, down = Floor(boss.Head) + outward * 4f + Vector3.up * (1.2f * boss.Size);
                    boss.Stiffness = 26f;
                    yield return Cue.Over(0.28f, k => { boss.HeadGoal = Vector3.Lerp(boss.Head, up, k); boss.LookGoal = Quaternion.LookRotation(Vector3.up - outward * 0.5f); });
                    yield return Cue.Over(0.3f, k => { boss.HeadGoal = Vector3.Lerp(up, down, k * k); boss.LookGoal = Quaternion.LookRotation(Vector3.down * 0.15f - outward); });
                    AudioManager.Play(Sfx.Thud, down);
                    FxFactory.Burst(FxKind.Dust, down, new Color(0.85f, 0.72f, 0.5f), 5f);
                    cam.Shake(0.6f, 0.5f);
                    yield return new WaitForSeconds(0.7f);
                    boss.Calm();
                    break;
            }
        }

        // ------------------------------------------------------------------ acte 1 : la morsure

        IEnumerator BiteRound()
        {
            wounded = false;
            yield return Prowl(0.9f, 90f + UnityEngine.Random.Range(-38f, 38f));
            if (actHits > 0)                                                     // la deuxième fois, il feinte : une morsure de plus, qui ne plante pas
            {
                yield return Bite(boss, () => hero.Position);
                yield return Prowl(0.45f, boss.BaseAngle > 90f ? 62f : 118f);
            }
            if (hero.Down) yield break;
            yield return Bite(boss, () => hero.Position);
            if (!hero.Down) yield return Stuck();
            if (!wounded) Guard();
        }

        /// <summary>
        /// Une morsure : il se cabre (la cible suit), la cible se fige, il frappe. La Vigilance de Caléa montre la cible dès le début et la
        /// fige plus tôt : on sait où il va tomber avant qu'il ne parte.
        /// </summary>
        IEnumerator Bite(Venon v, Func<Vector3> aim, float haste = 1f)
        {
            float lockTime = BiteLock * haste;
            hero.Ask(CharacterId.Calea);
            seals.Show(CharacterId.Calea, () => hero.Position + Vector3.up * 6.2f);
            var mark = Mark();
            float locked = -1f, all = (BiteRear + BiteTrack) * haste + lockTime;
            Vector3 at = Inside(aim());
            v.Calm();
            for (float t = 0f; t < all; t += Time.deltaTime)
            {
                float left = all - t;
                if (hero.Vigilant && hero.IsAsked(CharacterId.Calea)) { hero.Unask(CharacterId.Calea); seals.Done(CharacterId.Calea); }
                seals.Left = Mathf.Clamp01((left - lockTime) / (all - lockTime));
                if (locked < 0f)
                {
                    at = Vector3.Lerp(at, Inside(aim()), 1f - Mathf.Exp(-12f * Time.deltaTime));
                    if (left < lockTime + (hero.Vigilant ? SightBonus : 0f))
                    {
                        locked = left;
                        AudioManager.Play(Sfx.Alert, at, 0.5f);
                        hero.Threats.Add(new Combattant.Menace { at = at, radius = BiteRadius });
                        hero.Unask(CharacterId.Calea);
                        seals.Hide();
                    }
                }
                mark.Circle(at, BiteRadius, locked > 0f ? 1f - left / locked : 0f);     // la cible suit, puis se fige et se remplit
                Rear(v, at, Cue.Smooth(t / all));
                PoolsBite();
                yield return null;
            }
            yield return Slam(v, at, mark);
        }

        static void Rear(Venon v, Vector3 at, float k)
        {
            v.HeadGoal = v.arena.position + Venon.Dir(v.BaseAngle) * Mathf.Lerp(GuardReach, 16.5f, k) + Vector3.up * Mathf.Lerp(GuardHeight, 11.5f, k);
            v.Aim(at);
            v.Jaw = Mathf.Lerp(0.1f, 1f, k);
        }

        IEnumerator Slam(Venon v, Vector3 at, MarqueSol mark)
        {
            AudioManager.Play(Sfx.Launch, v.Head);
            Vector3 from = v.HeadGoal, dir = (at - v.arena.position - Venon.Dir(v.BaseAngle) * 18f).normalized;
            Vector3 end = at - dir * (1.9f * v.Size) + Vector3.up * (1.15f * v.Size);
            v.Stiffness = 60f;
            yield return Cue.Over(ThrustTime, k =>
            {
                v.HeadGoal = Vector3.Lerp(from, end, k * k);
                v.LookGoal = Quaternion.LookRotation(dir + Vector3.down * 0.45f);
            });
            mark.Hide();
            hero.Threats.RemoveAll(t => (t.at - at).sqrMagnitude < 0.01f);
            AudioManager.Play(Sfx.Thud, at);
            cam.Shake(0.45f, 0.35f);
            FxFactory.Burst(FxKind.Dust, at + Vector3.up * 0.4f, new Color(0.85f, 0.68f, 0.42f), 3.4f);
            FxFactory.Pulse(at + Vector3.up * 0.2f, BiteRadius * 1.8f, new Color(1f, 0.75f, 0.45f));
            if (HeroIn(at, BiteRadius + 0.5f)) Wound(at, "morsure");
        }

        /// <summary>
        /// Crocs plantés dans le bois. Caléon cale la gueule (il ne peut plus s'arracher), Caléane montre le nœud de venin ; pendant ce
        /// temps toute l'équipe court jusqu'à lui, et Caléo brise le nœud.
        /// </summary>
        IEnumerator Stuck()
        {
            bool held = false, open = false;
            Vector3 still = boss.HeadGoal;
            hero.Prey = boss.Head;
            boss.Jaw = 0.35f;
            yield return Chain(StuckTime * Slack, id => id == CharacterId.Caleon ? boss.Mouth : id == CharacterId.Caleane ? boss.Brow : boss.Brow + Vector3.up * 1.6f, t =>
            {
                float pull = held ? 0.25f : 1f;
                boss.LookGoal *= Quaternion.Euler(0f, Mathf.Sin(t * 26f) * 0.5f * pull, Mathf.Sin(t * 19f) * 0.6f * pull);
                boss.HeadGoal = still + Vector3.up * (0.45f * pull * Mathf.Abs(Mathf.Sin(t * 7f)));
                boss.Jaw = held ? 0.8f : 0.3f + 0.25f * Mathf.Abs(Mathf.Sin(t * 7f));
                hero.Prey = boss.Head;
                Knot(open);
                PoolsBite();
            }, id =>
            {
                held |= id == CharacterId.Caleon;
                open |= id == CharacterId.Caleane;
                boss.Flash(Cue.Of(id) * 0.8f);
            }, new[] { CharacterId.Caleon, CharacterId.Caleane }, new[] { CharacterId.Caleo });
            if (chained) yield return Wounded(Cue.Caleo * 2.5f);
            else Missed();
        }

        void Missed()
        {
            misses++;
            hero.Prey = null;
            boss.Calm();
            AudioManager.Play(Sfx.Hiss, boss.Head, 0.7f);
        }

        // ------------------------------------------------------------------ acte 2 : le venin

        IEnumerator VenomRound()
        {
            wounded = false;
            yield return Prowl(0.8f, 90f + UnityEngine.Random.Range(-24f, 24f));
            bool spitting = true, open = true;
            Vector3 target = hero.Position;
            StartCoroutine(Invite(CharacterId.Caleo, () => target + Vector3.up * 2.5f, () => spitting));
            for (int i = 0; i < Mathf.Max(3, Balls + actHits - Mercy) && !hero.Down; i++)      // après un premier coup, une boule de plus
            {
                target = Inside(hero.Position + hero.Drift * LeadTime + UnityEngine.Random.insideUnitSphere * 1.5f);   // là où l'équipe court
                StartCoroutine(Spit(target));
                yield return Watch(BallGap);
            }
            yield return Watch(BallTime);                                       // la dernière boule touche le sol pendant que la queue se lève
            if (!hero.Down)
            {
                StartCoroutine(Invite(CharacterId.Caleane, () => pools.Count > 0 ? pools[0].mark.transform.position + Vector3.up * 1.5f : hero.Heart, () => open && pools.Count > 0));
                StartCoroutine(Invite(CharacterId.Caleon, () => hero.Position + Vector3.up * 6.2f, () => open));
            }
            spitting = false;
            if (!hero.Down) yield return Sweep(actHits > 0 && Mercy == 0);
            open = false;
            if (actHits > 0 && Mercy == 0 && !hero.Down) yield return Bite(boss, () => hero.Position, SnapHaste);        // la surprise : il mord avant de cracher
            if (!hero.Down) yield return BigBall();
        }

        Renderer Ball(string name, float size)
        {
            var r = fusion.Fx.Glow(name, PrimitiveType.Sphere, Cue.Venom, 1.1f, 1.8f, 1.5f);
            r.transform.position = boss.Mouth;
            r.transform.localScale = Vector3.one * size;
            fusion.Fx.Trail(r.transform, Vector3.zero, Cue.Venom, 0.9f, 0.45f);
            return r;
        }

        IEnumerator Spit(Vector3 at)
        {
            var mark = Mark();
            yield return Cue.Over(BallWarn, k => { mark.Circle(at, BallRadius, 0f); boss.Jaw = k; });       // la cible d'abord, le crachat ensuite
            boss.Flash(Cue.Venom * 0.5f);
            AudioManager.Play(Sfx.Hiss, boss.Mouth, 0.6f);
            var ball = Ball("Venin", 1.1f);
            var threat = new Combattant.Menace { at = at, radius = BallRadius };
            hero.Threats.Add(threat);
            Vector3 from = boss.Mouth;
            bool smashed = false;
            for (float t = 0f; t < BallTime && !smashed; t += Time.deltaTime)
            {
                float k = t / BallTime;
                ball.transform.position = Vector3.Lerp(from, at, k) + Vector3.up * (4.5f * 4f * k * (1f - k));
                mark.Circle(at, BallRadius, k);
                smashed = Time.time - hero.LastPunch < SmashTime && Vector3.Distance(ball.transform.position, hero.Heart) < SmashReach;
                yield return null;
            }
            Vector3 burst = ball.transform.position;
            Destroy(ball.gameObject);
            mark.Hide();
            hero.Threats.Remove(threat);
            if (smashed)                                                         // Caléo l'a fait éclater en l'air : pas de flaque
            {
                Splash(burst, 2.4f);
                FxFactory.Burst(FxKind.Sparkle, burst, Cue.Caleo, 2.4f);
                yield break;
            }
            Splash(at, 2f);
            if (HeroIn(at, BallRadius + 0.4f)) Wound(at, "crachat");
            AddPool(at, BallRadius);
        }

        static void Splash(Vector3 at, float scale)
        {
            AudioManager.Play(Sfx.Splash, at, 0.7f);
            FxFactory.Burst(FxKind.Splash, at + Vector3.up * 0.3f, Cue.Venom, scale);
        }

        void AddPool(Vector3 at, float radius)
        {
            MarqueSol free = null;
            foreach (var m in GetComponentsInChildren<MarqueSol>()) if (m.IsPool && m.Free) { free = m; break; }
            if (!free) free = MarqueSol.Create(transform, venom);
            free.Pool(at, radius);
            pools.Add((free, Time.time + PoolTime));
            hero.Threats.Add(new Combattant.Menace { at = at, radius = radius });
        }

        /// <summary>Flaques : on ne s'y arrête pas (on peut les franchir d'un bond, ou les laper).</summary>
        void PoolsBite()
        {
            for (int i = pools.Count - 1; i >= 0; i--) if (Time.time > pools[i].until) Drain(i);
            if (Time.time < nextPoolTick || hero.Airborne) return;
            nextPoolTick = Time.time + PoolTick;
            foreach (var p in pools)
                if (HeroIn(p.mark.transform.position, p.mark.Radius * 0.8f)) { Wound(p.mark.transform.position, "flaque"); return; }
        }

        void Drain(int i)
        {
            Vector3 at = pools[i].mark.transform.position;
            pools[i].mark.Hide();
            pools.RemoveAt(i);
            hero.Threats.RemoveAll(t => Cue.Flat(t.at, at) < 0.05f);
        }

        void ClearPools()
        {
            for (int i = pools.Count - 1; i >= 0; i--) Drain(i);
        }

        /// <summary>Le prisme de Caléane purifie les flaques autour de l'équipe.</summary>
        void Purify()
        {
            for (int i = pools.Count - 1; i >= 0; i--)
            {
                Vector3 at = pools[i].mark.transform.position;
                if (Cue.Flat(at, hero.Position) > Combattant.LickReach + pools[i].mark.Radius) continue;
                FxFactory.Burst(FxKind.Sparkle, at + Vector3.up * 0.4f, Cue.Caleane, 2.2f);
                Drain(i);
            }
        }

        void CleanPool(Vector3 from)
        {
            int best = -1;
            float near = Combattant.LickReach;
            for (int i = 0; i < pools.Count; i++)
            {
                float d = Cue.Flat(pools[i].mark.transform.position, from) - pools[i].mark.Radius;
                if (d < near) { near = d; best = i; }
            }
            if (best < 0) return;
            FxFactory.Burst(FxKind.Bubbles, pools[best].mark.transform.position + Vector3.up * 0.3f, Cue.Venom, 1.8f);
            Drain(best);
        }

        /// <summary>
        /// La queue passe par-dessus le rebord, se couche, puis balaie : il faut sauter quand elle arrive. Au deuxième coup de l'acte, elle
        /// s'arrête, claque et revient : un deuxième saut.
        /// </summary>
        IEnumerator Sweep(bool back)
        {
            Vector3 root = Floor(boss.TailRoot), inward = boss.arena.position - root;
            float reach = boss.tailLength, dir = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            var mark = Mark();
            mark.Sector(root, inward, SweepHalf, reach);
            AudioManager.Play(Sfx.Rumble, root);
            boss.TailSwing = -SweepHalf * dir;
            yield return Cue.Over(SweepWarn, k => { boss.Tail = Mathf.Clamp01(k * 1.25f); Guard(); PoolsBite(); });
            yield return Swing(root, inward, reach, dir);
            if (back && !hero.Down)
            {
                AudioManager.Play(Sfx.Alert, root, 0.8f);                          // elle claque au sol : elle va revenir
                AudioManager.Play(Sfx.Thud, root);
                FxFactory.Burst(FxKind.Dust, root + Quaternion.Euler(0f, SweepHalf * dir, 0f) * inward.normalized * reach * 0.6f, new Color(0.85f, 0.68f, 0.42f), 3f);
                cam.Shake(0.2f, 0.25f);
                yield return Cue.Over(BackWarn, k => { boss.TailSwing = (SweepHalf + 6f * Mathf.Sin(k * Mathf.PI)) * dir; Guard(); PoolsBite(); });
                if (!hero.Down) yield return Swing(root, inward, reach, -dir);
            }
            hero.JumpAt = -1f;
            mark.Hide();
            StartCoroutine(Cue.Over(0.7f, k => boss.Tail = 1f - k));               // elle se retire pendant qu'il gonfle déjà la grande boule
        }

        /// <summary>Un passage de la queue, d'un bord à l'autre.</summary>
        IEnumerator Swing(Vector3 root, Vector3 inward, float reach, float dir)
        {
            float share = Mathf.InverseLerp(-SweepHalf * dir, SweepHalf * dir, Vector3.SignedAngle(inward, Floor(hero.Position) - root, Vector3.up));
            hero.JumpAt = HeroIn(root, reach + SweepWidth) ? Time.time + share * SweepTime : -1f;
            Debug.Log($"VENON queue : équipe à {Cue.Flat(hero.Position, root):0.0} m de l'attache, portée {reach:0.0}, saut {(hero.JumpAt > 0f ? "attendu" : "inutile")}");
            AudioManager.Play(Sfx.LogRoll, root);
            yield return Cue.Over(SweepTime, k =>
            {
                boss.TailSwing = Mathf.Lerp(-SweepHalf, SweepHalf, k) * dir;
                Guard();
                PoolsBite();
                Vector3 d = Floor(hero.Position) - root, line = Quaternion.Euler(0f, boss.TailSwing, 0f) * inward.normalized;
                float along = Vector3.Dot(d, line);
                if (!hero.Airborne && along > 0f && along < reach + 0.8f && (d - line * along).magnitude < SweepWidth) Wound(root, "queue");
            });
        }

        /// <summary>
        /// La grande boule de venin, une passe à quatre. Le dôme de Caléon l'arrête net et la retient ; Caléa vise la gueule, Caléane change
        /// le venin en lumière, Caléo la renvoie. Trop tard : elle éclate.
        /// </summary>
        IEnumerator BigBall()
        {
            var ball = Ball("Grand_Venin", 0.1f);
            AudioManager.Play(Sfx.Charge, boss.Mouth);
            yield return Cue.Over(BigCharge, k =>
            {
                Guard();
                boss.Jaw = 1f;
                boss.Flash(Cue.Venom * (0.25f * k));
                ball.transform.position = boss.Mouth;
                ball.transform.localScale = Vector3.one * (3f * k + 0.12f * Mathf.Sin(Time.time * 30f) * k);
                PoolsBite();
            });
            AudioManager.Play(Sfx.Launch, boss.Mouth);
            hero.DropDome();                                                     // celui qui a paré la queue ne doit pas retarder l'appel de la grande boule
            float speed = BigSpeed * (Mercy > 0 ? 0.75f : 1f);                    // déjà manquée : elle arrive plus lentement
            Vector3 p = boss.Mouth, v = (hero.Heart - p).normalized * (speed * 0.55f);
            bool caught = false, ended = false;
            for (float t = 0f; t < BigLife && !ended && !caught; t += Time.deltaTime)
            {
                float gap = Vector3.Distance(p, hero.Heart);
                if (gap > 5f) v = Vector3.RotateTowards(v, hero.Heart - p, BigTurn * Time.deltaTime, speed * 0.4f * Time.deltaTime);
                if (gap < v.magnitude * BigCall && !hero.Domed && !hero.IsAsked(CharacterId.Caleon))              // c'est l'instant du dôme
                {
                    hero.Ask(CharacterId.Caleon);
                    seals.Show(CharacterId.Caleon, () => hero.Position + Vector3.up * 6.2f);
                }
                seals.Left = Mathf.Clamp01((gap - BigHit) / Mathf.Max(0.1f, v.magnitude * BigCall - BigHit));
                if (misses >= MissesBeforeHelp && gap < 6f && !hero.Domed) hero.HelpDome();
                if (hero.Domed && gap < DomeCatch + 0.6f) caught = true;
                else if (gap < BigHit || p.y < boss.arena.position.y + 0.6f) { ended = true; Burst(p, v, gap); }
                p += v * Time.deltaTime;
                ball.transform.position = p;
                Guard();
                PoolsBite();
                yield return null;
            }
            hero.Unask(CharacterId.Caleon);
            if (caught) seals.Done(CharacterId.Caleon); else seals.Hide();
            if (caught)
            {
                Return(p);
                yield return Freeze(0.06f);
                yield return PassBack(ball);
            }
            else Missed();
            if (ball) Destroy(ball.gameObject);
        }

        Vector3 Held => hero.Heart + (Floor(boss.Head) - Floor(hero.Position)).normalized * 4.9f + Vector3.up * 0.8f;

        IEnumerator PassBack(Renderer ball)
        {
            Renderer aim = null;
            bool pure = false;
            Vector3 p = ball.transform.position;
            hero.PunchReach = FarReach;                                          // la boule est juste devant : Caléo la touche d'où qu'il soit
            yield return Chain(PassTime * Slack, id => id == CharacterId.Calea ? Vector3.Lerp(p, boss.Mouth, 0.75f) : p, t =>
            {
                hero.HoldDome();
                p = Vector3.Lerp(p, Held, 1f - Mathf.Exp(-9f * Time.deltaTime));
                ball.transform.position = p + UnityEngine.Random.insideUnitSphere * (pure ? 0.03f : 0.1f);
                ball.transform.localScale = Vector3.one * (3f + 0.22f * Mathf.Sin(t * 9f) + (pure ? 0f : 0.1f * t));
                Guard();
                boss.Jaw = 0.9f;
                if (aim) Beam(aim, p, boss.Mouth, 0.22f + 0.06f * Mathf.Sin(t * 12f));
                PoolsBite();
            }, id =>
            {
                if (id == CharacterId.Calea) aim = fusion.Fx.Glow("Visee_Calea", PrimitiveType.Cylinder, Cue.Calea, 0.9f, 1.4f, 0.8f);
                if (id != CharacterId.Caleane) return;
                pure = true;
                FusionFx.SetGlow(ball, new Color(1f, 0.93f, 0.75f), 1.5f, 1.8f, 1.6f);
                AudioManager.Play(Sfx.Reveal, p, 0.6f);
            }, new[] { CharacterId.Calea, CharacterId.Caleane }, new[] { CharacterId.Caleo });
            if (aim) Destroy(aim.gameObject);
            if (!chained)
            {
                if (hero.Down) yield break;
                hero.DropDome();
                Burst(p, Vector3.zero, 0f);
                Missed();
                yield break;
            }
            AudioManager.Play(Sfx.Launch, p);
            cam.Punch(4f);
            Vector3 from = p;
            yield return Cue.Over(0.34f, k => { ball.transform.position = Vector3.Lerp(from, boss.Mouth, k); Guard(); boss.Jaw = 1f; });
            Destroy(ball.gameObject);
            Splash(boss.Mouth, 4f);
            yield return Wounded(Cue.Caleon * 2.2f);
        }

        static void Beam(Renderer r, Vector3 a, Vector3 b, float width)
        {
            r.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, b - a));
            r.transform.localScale = new Vector3(width, Vector3.Distance(a, b) * 0.5f, width);
        }

        void Return(Vector3 p)
        {
            AudioManager.Play(Sfx.ShieldBlock, p);
            FxFactory.Burst(FxKind.ShieldPop, p, Cue.Caleon, 2.5f);
            cam.Shake(0.25f, 0.2f);
        }

        void Burst(Vector3 p, Vector3 v, float gap)
        {
            if (gap < BigHit + 1f) Wound(p - v * 0.2f, "grande boule");
            Splash(Floor(p), 3.5f);
            AddPool(Inside(p), BallRadius * 1.25f);
        }

        // ------------------------------------------------------------------ acte 3 : la brume

        /// <summary>
        /// Il plonge derrière le rebord ; trois têtes ressortent de la brume, mélangées. Caléa sent la vraie, Caléane dissipe les ombres.
        /// Puis il charge tout droit, au ras du sol : Caléon l'arrête de face, Caléo l'envoie au tapis. Ombres restées : elles chargent aussi.
        /// </summary>
        IEnumerator MistRound()
        {
            wounded = false;
            float flank = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            for (int i = 0; i <= actHits - Mercy && !hero.Down; i++) yield return Ambush(i % 2 == 0 ? flank : -flank);
            if (hero.Down) yield break;
            yield return Cue.Over(0.5f, k => { Guard(); boss.HeadGoal += Vector3.down * (Dive * Cue.Smooth(k)); });
            var heads = Shuffle();
            AudioManager.Play(Sfx.Hiss, boss.arena.position);
            yield return Cue.Over(0.65f, k => Loom(heads, Cue.Smooth(k)));
            bool sensed = false;
            yield return Chain(SenseTime * Slack, id => id == CharacterId.Calea ? hero.Position + Vector3.up * 6.2f : shadows[0].Shown ? shadows[0].Brow : boss.Brow, t =>
            {
                Loom(heads, 1f);
                if (sensed) boss.Flash(Cue.Calea * (0.5f + 0.4f * Cue.Breath(8f)));
                PoolsBite();
            }, id =>
            {
                sensed |= id == CharacterId.Calea;
                if (id == CharacterId.Caleane) Unmask(heads);
            }, new[] { CharacterId.Calea }, new[] { CharacterId.Caleane });
            if (hero.Down) { foreach (var v in shadows) Vanish(v); yield break; }
            if (actHits > 0 && Mercy == 0)                                       // le dernier coup se mérite : une charge pour rien, puis la vraie
            {
                yield return Charge(heads, true);
                if (hero.Down) { foreach (var v in shadows) Vanish(v); yield break; }
            }
            yield return Charge(heads, false);
            foreach (var v in shadows) Vanish(v);
            if (!wounded) Guard();
        }

        /// <summary>
        /// Embuscade : il disparaît dans la brume, ressort sur un côté et mord aussitôt, plus vite qu'au premier acte. La cible au sol et la
        /// Vigilance de Caléa préviennent toujours. Une fois d'abord, puis deux de suite, de deux côtés opposés.
        /// </summary>
        IEnumerator Ambush(float side)
        {
            float next = 90f + side * UnityEngine.Random.Range(48f, 66f);
            yield return Cue.Over(0.4f, k => { Guard(); boss.HeadGoal += Vector3.down * (Dive * Cue.Smooth(k)); PoolsBite(); });
            boss.BaseAngle = next;
            FxFactory.Burst(FxKind.Mist, boss.arena.position + Venon.Dir(next) * 15f + Vector3.up * 2f, new Color(0.6f, 0.75f, 0.55f), 5f);
            AudioManager.Play(Sfx.Hiss, boss.arena.position + Venon.Dir(next) * 15f);
            yield return Bite(boss, () => hero.Position, AmbushHaste);
            boss.Calm();
            if (!hero.Down) yield return Watch(AmbushGap);
        }

        void Loom(List<Venon> heads, float up)
        {
            foreach (var v in heads)
            {
                v.Guard(hero.Heart, GuardReach, GuardHeight - Dive * (1f - up));
                v.Jaw = 0.2f;
                v.Flare = 1f;
            }
        }

        /// <summary>Couloirs rouges, puis tous foncent. De face contre le dôme, une ombre se dissipe et le vrai Venon reste sonné
        /// (ou rebondit et repart aussitôt, si c'est une première charge).</summary>
        IEnumerator Charge(List<Venon> heads, bool feint)
        {
            int n = heads.Count;
            var lanes = new MarqueSol[n];
            var from = new Vector3[n];
            var dir = new Vector3[n];
            float low = 1.7f * boss.Size;
            bool called = false;
            // la charge qui suit la première part plus vite ; manquée une fois, elle reprend son temps normal
            float rush = !feint && actHits > 0 && misses == 0 ? RushHaste : 1f, warn = LaneWarn * rush, call = DomeCall * rush;
            for (int i = 0; i < n; i++) { lanes[i] = Mark(); heads[i].Calm(); }
            AudioManager.Play(Sfx.Rumble, boss.Head);
            for (float t = 0f; t < warn; t += Time.deltaTime)
            {
                float left = warn - t;
                for (int i = 0; i < n; i++)
                {
                    var v = heads[i];
                    if (left > LaneLock)
                    {
                        from[i] = v.arena.position + Venon.Dir(v.BaseAngle) * 15.5f;
                        dir[i] = Floor(hero.Position) - from[i];
                        dir[i].y = 0f;
                        dir[i].Normalize();
                        if (v != boss) from[i] += Quaternion.Euler(0f, 90f, 0f) * dir[i] * (LaneShift * v.side);
                    }
                    lanes[i].Lane(from[i], dir[i], LaneHalf, LaneLength, Mathf.Clamp01(1f - left / LaneLock));
                    v.HeadGoal = from[i] - dir[i] * 2.5f + Vector3.up * Mathf.Lerp(GuardHeight, low, Cue.Smooth(t / warn * 1.3f));
                    v.LookGoal = Quaternion.LookRotation(dir[i]);
                    v.Jaw = Mathf.Lerp(0.1f, 1f, t / warn);
                }
                if (!called && left < call)
                {
                    called = true;
                    hero.Ask(CharacterId.Caleon);
                    seals.Show(CharacterId.Caleon, () => hero.Position + Vector3.up * 6.2f);
                }
                if (hero.Domed) { hero.Unask(CharacterId.Caleon); seals.Done(CharacterId.Caleon); }
                if (called) seals.Left = Mathf.Clamp01(left / call);
                if (misses >= MissesBeforeHelp && left < 0.3f && !hero.Domed) hero.HelpDome();
                PoolsBite();
                yield return null;
            }
            foreach (var v in heads) { v.Stiffness = 60f; AudioManager.Play(Sfx.Launch, v.Head, 0.7f); }
            cam.Shake(0.25f, LaneTime);
            bool stopped = false, hurt = false;
            for (float t = 0f; t < LaneTime && !stopped; t += Time.deltaTime)
            {
                for (int i = 0; i < n; i++)
                {
                    var v = heads[i];
                    if (!v.Shown) continue;
                    v.HeadGoal = from[i] + dir[i] * Mathf.Lerp(-2.5f, LaneLength - 5f, t / LaneTime) + Vector3.up * low;
                    float ahead = Vector3.Dot(Floor(hero.Position) - Floor(v.HeadGoal), dir[i]);
                    float across = Vector3.Cross(dir[i], Floor(hero.Position) - Floor(from[i])).magnitude;
                    if (across > LaneHalf + 0.9f || ahead < -2f || ahead > (hero.Domed ? 8.4f : 5f)) continue;
                    if (hero.Domed && v != boss) { Vanish(v); Return(v.Mouth); }
                    else if (hero.Domed) { stopped = true; break; }
                    else if (!hurt) { hurt = true; Wound(v.Head, "charge"); }
                }
                yield return null;
            }
            foreach (var l in lanes) l.Hide();
            hero.Unask(CharacterId.Caleon);
            seals.Hide();
            if (feint)
            {
                if (stopped) { Return(boss.Mouth); cam.Shake(0.4f, 0.3f); hero.DropDome(); }
                boss.Calm();
                yield break;
            }
            if (!stopped) { Missed(); yield return Watch(0.5f); yield break; }
            yield return Uppercut();
        }

        /// <summary>Arrêté net, gueule contre le dôme : la frappe de Caléo le soulève.</summary>
        IEnumerator Uppercut()
        {
            Return(boss.Mouth);
            cam.Shake(0.55f, 0.45f);
            cam.Punch(5f);
            FxFactory.Burst(FxKind.Dust, Floor(boss.Mouth), new Color(0.85f, 0.72f, 0.5f), 4.5f);
            Vector3 still = boss.HeadGoal;
            yield return Freeze(0.1f);
            hero.PunchReach = 12f;
            hero.Prey = boss.Head;
            yield return Chain(UpperTime * Slack, id => boss.Brow, t =>
            {
                hero.HoldDome();
                hero.Prey = boss.Head;
                boss.HeadGoal = still + Vector3.up * (0.3f * Mathf.Sin(t * 5f));
                boss.LookGoal *= Quaternion.Euler(0f, 0f, Mathf.Sin(t * 8f) * 0.8f);
                boss.Jaw = 0.5f;
                Knot(true);
                PoolsBite();
            }, null, new[] { CharacterId.Caleo });
            if (chained) yield return Wounded(Cue.Caleo * 2.5f);
            else Missed();
        }

        List<Venon> Shuffle()
        {
            int own = UnityEngine.Random.Range(0, 3), next = 0;
            var heads = new List<Venon> { boss };
            for (int i = 0; i < 3; i++)
            {
                float angle = 90f + (i - 1) * ShadowSpread;
                var v = i == own ? boss : shadows[next++];
                v.BaseAngle = angle;
                FxFactory.Burst(FxKind.Mist, v.arena.position + Venon.Dir(angle) * 15f + Vector3.up * 2f, new Color(0.6f, 0.75f, 0.55f), 4f);
                if (v == boss) continue;
                v.side = i == 0 ? -1f : 1f;
                v.Rise = 1f;
                v.Guard(hero.Heart, GuardReach, GuardHeight - Dive);
                v.Snap();
                v.Show(true);
                heads.Add(v);
            }
            return heads;
        }

        void Unmask(List<Venon> heads)
        {
            if (heads.Count == 1) return;
            foreach (var v in shadows) if (heads.Remove(v)) Vanish(v);
            boss.Flash(Cue.Caleane * 1.6f);
        }

        void Vanish(Venon v)
        {
            if (v == boss || !v.Shown) return;
            v.Show(false);
            FxFactory.Burst(FxKind.Mist, v.Head, Cue.Caleane, 3f);
            FxFactory.Burst(FxKind.Sparkle, v.Head, Cue.Caleane, 2f);
            AudioManager.Play(Sfx.Wrong, v.Head, 0.5f);
        }

        // ------------------------------------------------------------------ le dernier geste : les quatre couleurs ensemble

        /// <summary>
        /// Un vrai geste commun : à chaque souffle de Venon, les quatre pouvoirs doivent être donnés avant qu'il ne se referme. Sinon les
        /// rubans retombent et l'on recommence, un peu moins vite. Après quelques essais ils restent : personne n'est bloqué au dernier instant.
        /// </summary>
        IEnumerator Heart()
        {
            Act = Acte.Coeur;
            Debug.Log($"VENON à terre t={Time.time:0.0}");
            hero.Playing = false;
            Release();
            AudioManager.MusicTension(0.8f, 0.4f);
            yield return Collapse();
            Vector3 c = boss.arena.position;
            cam.Plan(c + new Vector3(10f, 6.5f, -13f), c + new Vector3(-0.6f, 2.8f, 0.6f), 44f, 1.8f);       // de trois quarts : le héros ne cache pas Venon
            hero.Restore(Colours);
            hero.Playing = true;
            float began = Time.time;
            for (int breath = 0; ; breath++)
            {
                bool strict = breath < StrictBreaths;
                if (strict) { calls.Clear(); stage.Untie(); }
                if (breath == 1) fusion.Overlay.Say("Tous les quatre, dans le même souffle !", 3f);
                AudioManager.PlayNote(Sfx.Drum, 0.8f, 1f);
                Cue.Buzz(PhoneFeedback.Strength.Light);
                var seen = new HashSet<CharacterId>(calls);
                for (int i = 0; i < Colours; i++)
                {
                    var id = (CharacterId)i;
                    if (calls.Contains(id)) continue;
                    float spread = (i - 1.5f) * 2.6f;
                    hero.Ask(id);
                    seals.Show(id, () => boss.Brow + new Vector3(spread, 2.4f - 0.35f * Mathf.Abs(spread) * 0.5f, 0f));
                }
                float time = BreathTime + BreathGrow * breath;
                for (float t = 0f; t < time && calls.Count < Colours; t += Time.deltaTime)
                {
                    foreach (var id in calls)
                    {
                        if (!seen.Add(id)) continue;
                        hero.Unask(id);
                        seals.Done(id);
                        Answer(id, boss.Brow, seen.Count - 1);
                    }
                    if (Time.time - began > AutoCall) for (int i = 0; i < Colours; i++) if (!calls.Contains((CharacterId)i)) { calls.Add((CharacterId)i); break; }
                    seals.Left = 1f - t / time;
                    boss.Jaw = 0.12f + 0.3f * Mathf.Sin(Mathf.PI * t / time);
                    stage.Unite(calls, boss.Brow);
                    yield return null;
                }
                hero.UnaskAll();
                foreach (var id in calls) seals.Done(id);
                if (calls.Count >= Colours) break;
                seals.Hide();
                if (strict) { stage.Untie(); AudioManager.Play(Sfx.Wrong, boss.Brow, 0.35f); }
                yield return new WaitForSeconds(BreathRest);
            }
            Debug.Log($"VENON libéré en {Time.time - began:0.0} s");
            hero.Rest();
            AudioManager.MusicTension(1f, 0.15f);
            float swell = 0f;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                stage.Unite(calls, boss.Brow);
                boss.Flash(FusionFx.Spectrum(t * 1.4f) * (0.5f + t));
                if (t > swell) { swell = t + 0.3f; AudioManager.PlayNote(Sfx.Ring, 1f + t * 0.6f, 0.7f); cam.Shake(0.1f + 0.15f * t, 0.3f); }
                yield return null;
            }
            cam.Punch(9f);
            yield return Freeze(0.16f);
            Act = Acte.Paix;
        }

        IEnumerator Collapse()
        {
            boss.Jaw = 0.3f;
            boss.Flare = 0f;
            Vector3 high = boss.HeadGoal, lie = boss.arena.position + new Vector3(0f, 1.3f * boss.Size, 4.5f);
            float from = boss.BaseAngle, ring = boss.ringHeight;
            boss.Calm();
            yield return Cue.Over(1.6f, k =>
            {
                boss.ringHeight = Mathf.Lerp(ring, 0.9f, k);                    // l'étreinte se relâche
                boss.BaseAngle = Mathf.Lerp(from, 90f, k);
                boss.HeadGoal = Vector3.Lerp(high, lie, k * k);
                boss.LookGoal = Quaternion.LookRotation(new Vector3(0f, -0.12f, -1f));
            });
            AudioManager.Play(Sfx.Thud, lie);
            cam.Shake(0.5f, 0.5f);
            FxFactory.Burst(FxKind.Dust, lie, new Color(0.8f, 0.7f, 0.5f), 4f);
        }
    }
}
