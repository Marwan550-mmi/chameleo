using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Le combat contre Venon, en trois actes et un dernier geste. On ne vide pas une barre de vie : chaque acte demande de comprendre
    /// comment l'atteindre. La morsure : l'esquiver plante ses crocs dans le bois, Caléo frappe. Le venin : sauter sa queue, puis le dôme de
    /// Caléon lui renvoie sa grande boule. La brume : Caléane démasque la vraie tête parmi trois. Enfin, les quatre couleurs ensemble le
    /// libèrent. Chaque coup réussi fait refleurir une des six fleurs de la Couronne : c'est la seule mesure de progression.
    /// </summary>
    public class CombatVenon : MonoBehaviour
    {
        public enum Acte { Attente, Morsure, Venin, Brume, Coeur, Paix }

        const float BiteRadius = 3.1f, BiteRear = 0.75f, BiteTrack = 0.85f, BiteLock = 0.78f, SightBonus = 0.55f, ThrustTime = 0.2f, StuckTime = 3.6f,
                    BallRadius = 2.3f, BallTime = 1.15f, BallGap = 0.62f, PoolTime = 7.5f, PoolTick = 0.35f, BigCharge = 1.7f, BigSpeed = 12f, BigTurn = 1.6f,
                    BigLife = 5f, DomeCatch = 4.6f, BigHit = 2.1f, SweepHalf = 62f, SweepTime = 1.15f, SweepWarn = 1.25f, SweepWidth = 1.5f,
                    GuardReach = 12.5f, GuardHeight = 8.5f, Dive = 14f, ShadowSpread = 44f, AutoCall = 14f, HeroBound = 14.5f;
        const int HitsPerAct = 2, Balls = 3, MissesBeforeHelp = 3, Colours = 4;

        public static CombatVenon Current { get; private set; }
        public Acte Act { get; private set; }
        public int Hits { get; private set; }
        public int Restarts { get; private set; }
        public int Wounds { get; private set; }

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
        bool struck, wounded;
        int actHits, misses;
        float nextPoolTick;

        public void Init(FinaleCouronne owner, FusionCinematic cinematic, Combattant fighter, CameraCombat view, Venon serpent, Venon[] doubles, Material venomMaterial)
        {
            Current = this;
            stage = owner;
            fusion = cinematic;
            hero = fighter;
            cam = view;
            boss = serpent;
            shadows = doubles;
            venom = venomMaterial;
            hero.Punched += () => struck = true;
            hero.Called += id => calls.Add(id);
            hero.Licked += CleanPool;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public IEnumerator Fight()
        {
            hero.Playing = true;
            yield return Play(Acte.Morsure, "Esquivez ses crocs… puis Caléo frappe !", BiteRound);
            yield return Play(Acte.Venin, "Sautez sa queue. Le dôme de Caléon renvoie le venin !", VenomRound);
            AmbianceCanopee.Main.Mist = 1f;
            yield return Play(Acte.Brume, "Trois têtes, une seule vraie : Caléane !", MistRound);
            AmbianceCanopee.Main.Mist = 0f;
            yield return Heart();
        }

        /// <summary>Un acte se rejoue tant que Venon n'a pas été touché deux fois ; équipe éteinte : l'acte reprend, jamais tout le combat.</summary>
        IEnumerator Play(Acte act, string line, Func<IEnumerator> round)
        {
            Act = act;
            actHits = misses = 0;
            Debug.Log($"VENON acte={act} t={Time.time:0.0} coups={Hits}");
            fusion.Overlay.Say(line, 2.8f);
            Guard();
            yield return new WaitForSeconds(1.6f);
            while (actHits < HitsPerAct)
            {
                yield return round();
                if (hero.Down) yield return Recover();
            }
            ClearPools();
        }

        IEnumerator Recover()
        {
            Restarts++;
            Debug.Log($"VENON reprise de l'acte {Act} t={Time.time:0.0}");
            hero.Rest();
            Release();
            ClearPools();
            stage.Wilt(actHits);
            Hits -= actHits;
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
            hero.Want(null);
            hero.Prey = null;
            hero.JumpAt = -1f;
            hero.Threats.RemoveAll(t => !pools.Exists(p => Cue.Flat(p.mark.transform.position, t.at) < 0.05f));
            foreach (var m in marks) m.Hide();
        }

        // ------------------------------------------------------------------ outils

        Vector3 Floor(Vector3 p) => new Vector3(p.x, boss.arena.position.y, p.z);
        Vector3 Inside(Vector3 p) => boss.arena.position + Vector3.ClampMagnitude(Floor(p) - boss.arena.position, HeroBound);
        bool HeroIn(Vector3 at, float radius) => Cue.Flat(hero.Position, at) < radius;

        void Wound(Vector3 from)
        {
            if (!hero.Hurt(from)) return;
            Wounds++;
            cam.Shake(0.3f, 0.3f);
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

        IEnumerator Wounded(Color flash)
        {
            wounded = true;
            Hits++;
            actHits++;
            Release();
            Vector3 outward = Venon.Dir(boss.BaseAngle);
            boss.Flash(flash);
            boss.Calm();
            boss.Jaw = 1f;
            boss.HeadGoal = boss.arena.position + outward * 16f + Vector3.up * 11f;
            boss.LookGoal = Quaternion.LookRotation(Vector3.up * 0.9f - outward, Vector3.up);
            cam.Shake(0.5f, 0.5f);
            AudioManager.Play(Sfx.Crack, boss.Head);
            AudioManager.Play(Sfx.Hiss, boss.Head);
            FxFactory.Burst(FxKind.Confetti, boss.Head, flash, 3f);
            FxFactory.Burst(FxKind.Sparkle, boss.Head, Color.white, 3f);
            Cue.Buzz(PhoneFeedback.Strength.Medium);
            hero.Restore(1);
            Debug.Log($"VENON touché {Hits}/6 t={Time.time:0.0}");
            stage.Bloom(Hits - 1);
            yield return new WaitForSeconds(1.5f);
        }

        // ------------------------------------------------------------------ acte 1 : la morsure

        IEnumerator BiteRound()
        {
            wounded = false;
            yield return Prowl(0.9f, 90f + UnityEngine.Random.Range(-38f, 38f));
            yield return Bite(boss, () => hero.Position);
            yield return Stuck(new List<Venon> { boss });
            if (!wounded) Guard();
        }

        /// <summary>
        /// Une morsure : il se cabre (la cible suit), la cible se fige, il frappe. La Vigilance de Caléa montre la cible dès le début et la
        /// fige plus tôt : on sait où il va tomber avant qu'il ne parte.
        /// </summary>
        IEnumerator Bite(Venon v, Func<Vector3> aim)
        {
            if (v == boss) hero.Want(CharacterId.Calea);
            var mark = Mark();
            float locked = -1f, all = BiteRear + BiteTrack + BiteLock;
            Vector3 at = Inside(aim());
            v.Calm();
            for (float t = 0f; t < all; t += Time.deltaTime)
            {
                float left = all - t;
                if (locked < 0f)
                {
                    at = Vector3.Lerp(at, Inside(aim()), 1f - Mathf.Exp(-12f * Time.deltaTime));
                    if (left < BiteLock + (hero.Vigilant ? SightBonus : 0f))
                    {
                        locked = left;
                        AudioManager.Play(Sfx.Alert, at, 0.5f);
                        hero.Threats.Add(new Combattant.Menace { at = at, radius = BiteRadius });
                        if (v == boss) hero.Want(null);
                    }
                }
                if (locked > 0f || hero.Vigilant) mark.Circle(at, BiteRadius, locked > 0f ? 1f - left / locked : 0f);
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
            if (HeroIn(at, BiteRadius + 0.5f)) Wound(at);
        }

        /// <summary>Crocs plantés : c'est le moment de Caléo. Dans la brume, la tête frappée peut n'être qu'une ombre.</summary>
        IEnumerator Stuck(List<Venon> heads)
        {
            struck = false;
            hero.Want(CharacterId.Caleo);
            hero.Prey = Nearest(heads).Head;
            foreach (var v in heads) v.Jaw = 0.35f;
            for (float t = 0f; t < StuckTime && heads.Count > 0 && !hero.Down; t += Time.deltaTime)
            {
                foreach (var v in heads) v.LookGoal *= Quaternion.Euler(0f, Mathf.Sin(t * 26f) * 0.5f, Mathf.Sin(t * 19f) * 0.6f);
                PoolsBite();
                var near = Nearest(heads);
                if (struck && HeroIn(near.Head, hero.PunchReach))
                {
                    if (near == boss) { yield return Wounded(Cue.Caleo * 2.5f); yield break; }
                    Vanish(near);
                    heads.Remove(near);
                    if (heads.Count > 0) hero.Prey = Nearest(heads).Head;
                }
                struck = false;
                yield return null;
            }
            hero.Want(null);
            hero.Prey = null;
        }

        Venon Nearest(List<Venon> heads)
        {
            var best = heads[0];
            foreach (var v in heads) if (Cue.Flat(v.Head, hero.Position) < Cue.Flat(best.Head, hero.Position)) best = v;
            return best;
        }

        // ------------------------------------------------------------------ acte 2 : le venin

        IEnumerator VenomRound()
        {
            wounded = false;
            yield return Prowl(0.8f, 90f + UnityEngine.Random.Range(-24f, 24f));
            for (int i = 0; i < Balls && !hero.Down; i++)
            {
                StartCoroutine(Spit(Inside(hero.Position + UnityEngine.Random.insideUnitSphere * 1.5f)));
                yield return Watch(BallGap);
            }
            yield return Watch(BallTime);
            if (!hero.Down) yield return Sweep();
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
            boss.Flash(Cue.Venom * 0.5f);
            AudioManager.Play(Sfx.Hiss, boss.Mouth, 0.6f);
            var ball = Ball("Venin", 1.1f);
            var mark = Mark();
            var threat = new Combattant.Menace { at = at, radius = BallRadius };
            hero.Threats.Add(threat);
            Vector3 from = boss.Mouth;
            yield return Cue.Over(BallTime, k =>
            {
                ball.transform.position = Vector3.Lerp(from, at, k) + Vector3.up * (4.5f * 4f * k * (1f - k));
                mark.Circle(at, BallRadius, k);
            });
            Destroy(ball.gameObject);
            mark.Hide();
            hero.Threats.Remove(threat);
            Splash(at, 2f);
            if (HeroIn(at, BallRadius + 0.4f)) Wound(at);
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
                if (HeroIn(p.mark.transform.position, p.mark.Radius * 0.8f)) { Wound(p.mark.transform.position); return; }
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

        /// <summary>La queue passe par-dessus le rebord, se couche, puis balaie : il faut sauter quand elle arrive.</summary>
        IEnumerator Sweep()
        {
            Vector3 root = Floor(boss.TailRoot), inward = boss.arena.position - root;
            float reach = boss.tailLength, dir = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            var mark = Mark();
            mark.Sector(root, inward, SweepHalf, reach);
            AudioManager.Play(Sfx.Rumble, root);
            boss.TailSwing = -SweepHalf * dir;
            yield return Cue.Over(SweepWarn, k => { boss.Tail = Mathf.Clamp01(k * 1.25f); Guard(); PoolsBite(); });
            float share = Mathf.InverseLerp(-SweepHalf * dir, SweepHalf * dir, Vector3.SignedAngle(inward, Floor(hero.Position) - root, Vector3.up));
            if (HeroIn(root, reach + SweepWidth)) hero.JumpAt = Time.time + share * SweepTime;
            AudioManager.Play(Sfx.LogRoll, root);
            yield return Cue.Over(SweepTime, k =>
            {
                boss.TailSwing = Mathf.Lerp(-SweepHalf, SweepHalf, k) * dir;
                Guard();
                PoolsBite();
                Vector3 d = Floor(hero.Position) - root, line = Quaternion.Euler(0f, boss.TailSwing, 0f) * inward.normalized;
                float along = Vector3.Dot(d, line);
                if (!hero.Airborne && along > 0f && along < reach + 0.8f && (d - line * along).magnitude < SweepWidth) Wound(root);
            });
            hero.JumpAt = -1f;
            mark.Hide();
            yield return Cue.Over(0.7f, k => { boss.Tail = 1f - k; Guard(); });
        }

        /// <summary>La grande boule de venin : elle suit le combattant ; seul le dôme la renvoie dans sa gueule.</summary>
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
            Vector3 p = boss.Mouth, v = (hero.Heart - p).normalized * (BigSpeed * 0.55f);
            bool back = false, ended = false;
            for (float t = 0f; t < BigLife && !ended; t += Time.deltaTime)
            {
                float gap = Vector3.Distance(p, hero.Heart);
                if (back)
                {
                    v = (boss.Mouth - p).normalized * (BigSpeed * 2.4f);
                    ended = Vector3.Distance(p, boss.Mouth) < v.magnitude * Time.deltaTime * 1.5f + 0.6f;
                }
                else
                {
                    if (gap > 5f) v = Vector3.RotateTowards(v, hero.Heart - p, BigTurn * Time.deltaTime, BigSpeed * 0.4f * Time.deltaTime);
                    if (gap < v.magnitude) hero.Want(CharacterId.Caleon);                 // une seconde avant l'impact : c'est l'instant du dôme
                    if (misses >= MissesBeforeHelp && gap < 6f && !hero.Domed) hero.HelpDome();
                    if (hero.Domed && gap < DomeCatch) { back = true; Return(p); }
                    else if (gap < BigHit || p.y < boss.arena.position.y + 0.6f) { ended = true; Burst(p, v, gap); }
                }
                p += v * Time.deltaTime;
                ball.transform.position = p;
                Guard();
                if (back) boss.Jaw = 1f;
                PoolsBite();
                yield return null;
            }
            Destroy(ball.gameObject);
            hero.Want(null);
            misses = back ? 0 : misses + 1;
            if (!back) yield break;
            Splash(boss.Mouth, 4f);
            yield return Wounded(Cue.Caleon * 2.2f);
        }

        void Return(Vector3 p)
        {
            AudioManager.Play(Sfx.ShieldBlock, p);
            FxFactory.Burst(FxKind.ShieldPop, p, Cue.Caleon, 2.5f);
            cam.Shake(0.25f, 0.2f);
        }

        void Burst(Vector3 p, Vector3 v, float gap)
        {
            if (gap < BigHit + 1f) Wound(p - v * 0.2f);
            Splash(Floor(p), 3.5f);
            AddPool(Inside(p), BallRadius * 1.25f);
        }

        // ------------------------------------------------------------------ acte 3 : la brume

        /// <summary>Il plonge derrière le rebord ; trois têtes ressortent de la brume, mélangées, et frappent ensemble.</summary>
        IEnumerator MistRound()
        {
            wounded = false;
            yield return Cue.Over(0.8f, k => { Guard(); boss.HeadGoal += Vector3.down * (Dive * Cue.Smooth(k)); });
            var heads = Shuffle();
            AudioManager.Play(Sfx.Hiss, boss.arena.position);
            hero.Want(CharacterId.Caleane);
            yield return Cue.Over(2.1f, k =>
            {
                foreach (var v in heads)
                {
                    v.Guard(hero.Heart, GuardReach, GuardHeight - Dive * (1f - Cue.Smooth(k * 2.4f)));
                    v.Jaw = 0.2f;
                    v.Flare = 1f;
                }
                if (hero.Revealing && k > 0.35f) Unmask(heads);
            });
            hero.Want(null);
            var running = new List<Coroutine>();
            for (int i = 0; i < heads.Count; i++)
            {
                Vector3 shift = heads[i] == boss ? Vector3.zero : Quaternion.Euler(0f, 90f + 180f * i, 0f) * Vector3.forward * (BiteRadius * 2.1f);
                running.Add(StartCoroutine(Bite(heads[i], () => hero.Position + shift)));
            }
            foreach (var c in running) yield return c;
            yield return Stuck(heads);
            foreach (var v in shadows) Vanish(v);
            if (!wounded) Guard();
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

        IEnumerator Heart()
        {
            Act = Acte.Coeur;
            Debug.Log($"VENON à terre t={Time.time:0.0}");
            hero.Playing = false;
            Release();
            yield return Collapse();
            fusion.Overlay.Say("Il souffre… Tous ensemble : vos quatre pouvoirs !", 3f);
            calls.Clear();
            hero.Restore(Colours);
            hero.Playing = true;
            float began = Time.time;
            while (calls.Count < Colours)
            {
                CharacterId? next = null;
                for (int i = 0; i < Colours && next == null; i++) if (!calls.Contains((CharacterId)i)) next = (CharacterId)i;
                hero.Want(next);
                if (Time.time - began > AutoCall && next.HasValue) calls.Add(next.Value);        // jamais bloqué au dernier instant
                stage.Unite(calls, boss.Brow);
                yield return null;
            }
            hero.Rest();
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { stage.Unite(calls, boss.Brow); yield return null; }
            Act = Acte.Paix;
        }

        IEnumerator Collapse()
        {
            boss.Jaw = 0.3f;
            boss.Flare = 0f;
            Vector3 high = boss.HeadGoal, lie = boss.arena.position + new Vector3(0f, 1.3f * boss.Size, 4.5f);
            float from = boss.BaseAngle;
            yield return Cue.Over(1.6f, k =>
            {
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
