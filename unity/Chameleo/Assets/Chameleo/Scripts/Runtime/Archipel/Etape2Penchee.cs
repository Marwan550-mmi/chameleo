using System;
using Chameleo.Canopee;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Étape 2, « L'île penchée ». Une rafale soulève un bord de l'île : l'équipe doit aller peser dessus. Caléa sent d'où elle vient, bien
    /// avant la girouette. Trois rafales tenues, et le pont de toile se déroule.
    /// </summary>
    public class Etape2Penchee : EtapeCiel
    {
        public enum Temps { Attente, Calme, Annonce, Rafale }

        public Transform disc, vane, waitSpot;
        public Transform[] petals = Array.Empty<Transform>();
        public HiddenDanger gust;
        public Transform[] cloth = Array.Empty<Transform>();
        public Collider bridgeFloor;
        public UnityEngine.AI.NavMeshObstacle gap;
        public ParticleSystem wind;
        public float radius = 6.6f;

        public const int Needed = 3;
        const float CalmTime = 2.6f, WarnTime = 6.5f, LateWarning = 1.3f, GustTime = 3f, HoldTime = 1.5f, WorstTilt = 17f, HeldTilt = 3.5f, SlideFrom = 8f, Side = 1.1f;

        public Temps Phase { get; private set; } = Temps.Attente;
        public int Held { get; private set; }
        public int Missed { get; private set; }
        public int From { get; private set; }
        public float Tilt { get; private set; }
        public override int StepsDone => Held;
        public override bool WaitingOnUnsafeGroundExpected => true;
        /// <summary>L'équipe sait d'où vient la rafale : Caléa l'a dit, ou la girouette s'est enfin arrêtée.</summary>
        public bool Known => Phase == Temps.Rafale || Phase == Temps.Annonce && (gust.IsKnown || phaseEnd - Time.time < LateWarning);

        float phaseEnd, heldFor, unrolled, nextWave;
        Quaternion discRest;
        Vector3 axis;
        Renderer[][] petalGlow;
        Vector3[] clothSize;

        Vector3 Center => disc.position + Vector3.up * 0.6f;
        /// <summary>Sens du souffle, du bord au vent vers l'autre.</summary>
        Vector3 Blow => Vector3.ProjectOnPlane(Center - petals[From].position, Vector3.up).normalized;
        bool Aboard(ChameleonCharacter c) => Cue.Flat(c.Feet, Center) < radius + 0.3f && Mathf.Abs(c.Feet.y - Center.y) < 3f;
        bool Weighs(ChameleonCharacter c) => Aboard(c) && Vector3.Dot(c.Feet - Center, -Blow) > Side;
        public int Weight => Count(Weighs);
        int Wanted => Mathf.Max(1, ChameleonCharacter.All.Count - 1);

        void Awake()
        {
            discRest = disc.rotation;
            petalGlow = Array.ConvertAll(petals, p => p.GetComponentsInChildren<Renderer>(true));
            clothSize = Array.ConvertAll(cloth, c => c.localScale);
            gust.armed = false;
            gust.label = "rafale";
            bridgeFloor.enabled = false;
            Unroll(0f);
        }

        protected override void Update()
        {
            if (IsStarted && !IsComplete && Held < Needed) Weather();
            else Phase = Temps.Attente;
            Lean();
            Show();
            float want = Mathf.Clamp01(Held / (float)Needed);
            if (!Mathf.Approximately(unrolled, want)) Unroll(Mathf.MoveTowards(unrolled, want, Time.deltaTime * 0.45f));
            bool open = unrolled > 0.98f;
            if (bridgeFloor.enabled != open) { bridgeFloor.enabled = open; if (gap) gap.enabled = !open; }
            base.Update();
        }

        void Weather()
        {
            float now = Time.time;
            switch (Phase)
            {
                case Temps.Attente:
                    if (Cue.Everyone(Aboard)) Enter(Temps.Calme, CalmTime);
                    break;
                case Temps.Calme:
                    if (now < phaseEnd) break;
                    if (!Cue.Everyone(Aboard)) { Phase = Temps.Attente; break; }
                    Enter(Temps.Annonce, WarnTime);
                    gust.armed = true;
                    gust.transform.position = Vector3.Lerp(Center, petals[From].position, 0.45f) + Vector3.up * 0.1f;      // à portée de Caléa où qu'elle soit sur l'île
                    AudioManager.Play(Sfx.Rumble, petals[From].position, 0.35f);
                    break;
                case Temps.Annonce:
                    if (now < phaseEnd) break;
                    gust.armed = false;
                    heldFor = 0f;
                    Enter(Temps.Rafale, GustTime);
                    AudioManager.Play(Sfx.Zip, petals[From].position, 0.9f);
                    GroupCamera.Shake(0.07f, 0.5f);
                    break;
                case Temps.Rafale:
                    if (Weight >= Wanted) heldFor += Time.deltaTime;
                    if (now < phaseEnd) break;
                    Settle(heldFor >= HoldTime);
                    break;
            }
        }

        void Enter(Temps phase, float seconds) { Phase = phase; phaseEnd = Time.time + seconds; }

        void Settle(bool held)
        {
            if (held)
            {
                Held++;
                AudioManager.Play(Sfx.Success, Center, 0.8f);
                FxFactory.Pulse(Center + Vector3.up * 0.1f, radius, Wind);
                foreach (var c in ChameleonCharacter.All) if (c) FxFactory.Burst(FxKind.Sparkle, c.Center, c.Definition.color, 1f);
                if (Held == Needed) Refine("Le pont de toile est tendu : traversez !");
                int next = UnityEngine.Random.Range(0, petals.Length - 1);
                From = next >= From ? next + 1 : next;                            // jamais deux fois de suite le même bord
            }
            else
            {
                Missed++;                                                          // même bord au coup suivant : on a le temps de comprendre
                AudioManager.Play(Sfx.Wrong, Center, 0.5f);
            }
            Enter(Temps.Calme, CalmTime);
        }

        /// <summary>L'île suit le vent et le poids ; trop penchée, on glisse vers le bas de la pente.</summary>
        void Lean()
        {
            float want = Phase == Temps.Rafale ? Mathf.Lerp(WorstTilt, HeldTilt, Weight / (float)Wanted) : 0f;
            Tilt = Mathf.MoveTowards(Tilt, want, Time.deltaTime * (want > Tilt ? 20f : 26f));
            if (Phase == Temps.Rafale) axis = Vector3.Cross(Vector3.up, Blow);
            float idle = Mathf.Sin(Time.time * 0.9f) * 0.7f;
            disc.rotation = Quaternion.AngleAxis(Tilt, axis.sqrMagnitude > 0.1f ? axis : Vector3.right) * Quaternion.Euler(idle, 0f, idle * 0.6f) * discRest;
            if (Tilt < SlideFrom) return;
            Vector3 down = Blow * ((Tilt - SlideFrom) * 0.34f * Time.deltaTime);
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsRespawning && c.State == CharacterState.Normal && Aboard(c)) c.Motor.Controller.Move(down);
        }

        void Show()
        {
            bool known = Known;
            Vector3 from = petals[From].position - Center;
            float yaw = known ? Mathf.Atan2(from.z, -from.x) * Mathf.Rad2Deg : vane.eulerAngles.y + (Phase == Temps.Annonce ? 420f : 40f) * Time.deltaTime;   // la flèche pointe vers le vent
            vane.rotation = Quaternion.RotateTowards(vane.rotation, Quaternion.Euler(0f, yaw, 0f), (known ? 540f : 900f) * Time.deltaTime);
            for (int i = 0; i < petals.Length; i++)
            {
                bool call = known && i == From && Held < Needed;
                Cue.Glow(petalGlow[i], call ? Cue.Calea * (0.9f + 0.9f * Cue.Breath(7f)) : Color.black);
            }
            if (known && Held < Needed && Time.time > nextWave)
            {
                nextWave = Time.time + 0.65f;                                        // des ondes bleues appellent tout le monde sur la bonne fleur
                FxFactory.Pulse(petals[From].position + Vector3.up * 0.08f, 2.6f, Cue.Calea);
            }
            if (!wind) return;
            if (wind.isEmitting != (Phase == Temps.Rafale)) { if (Phase == Temps.Rafale) wind.Play(); else wind.Stop(); }
            wind.transform.SetPositionAndRotation(Center - Blow * 9f + Vector3.up * 1.2f, Quaternion.LookRotation(Blow));
        }

        /// <summary>Le pont se déroule lé par lé, trois par rafale tenue.</summary>
        void Unroll(float k)
        {
            unrolled = k;
            for (int i = 0; i < cloth.Length; i++)
            {
                float s = Cue.Pop(Mathf.Clamp01(k * cloth.Length - i));
                bool on = k * cloth.Length > i + 0.01f;
                if (cloth[i].gameObject.activeSelf != on) cloth[i].gameObject.SetActive(on);
                cloth[i].localScale = Vector3.Scale(clothSize[i], new Vector3(1f, 1f, Mathf.Max(0.02f, s)));
            }
        }

        public override bool TryResume(ChameleonCharacter c, out Vector3 spot)
        {
            spot = Center + Formation(c) * 0.8f + Vector3.up * 0.15f;
            return !IsPastExit(c);
        }

        protected override void OnForceComplete()
        {
            Held = Needed;
            Unroll(1f);
            bridgeFloor.enabled = true;
            if (gap) gap.enabled = false;
        }

        // ------------------------------------------------------------------ bots et indices

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (Held >= Needed) return DefaultOrder(bot);
            Vector3 middle = Center + Formation(bot) * 0.9f;
            if (!Aboard(bot)) return BotOrder.MoveTo(middle, 0.6f, false, false, "monte sur l'île penchée");
            if (Known)
            {
                Vector3 to = petals[From].position - Center;
                to.y = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, to.normalized);
                return BotOrder.MoveTo(Center + to * 0.82f + side * (((int)bot.Id - 1.5f) * 0.9f), 0.3f, false, true, "pèse contre le vent");
            }
            if (Phase == Temps.Annonce && bot.Id == CharacterId.Calea) return BotOrder.Power(bot.Feet, petals[From].position, "sent la rafale");
            return BotOrder.Wait(middle, petals[From].position, "attend le vent");
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (Held >= Needed) return null;
            if (Phase == Temps.Attente) return "Montez tous sur l'île penchée.";
            return Known ? "Tous sur la fleur bleue !" : "Caléa : d'où vient le vent ?";
        }
    }
}
