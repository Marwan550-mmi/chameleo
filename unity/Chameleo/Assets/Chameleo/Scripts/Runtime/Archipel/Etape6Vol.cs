using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Canopee;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Étape 6, « Le grand vol ». Quatre cerfs-volants emportent l'équipe dans l'orage. Chacun se dirige et passe dans les anneaux marqués de
    /// son signe ; un mur de nuages barre la route : le dôme de Caléon le perce. Personne ne peut tomber, le vol arrive toujours.
    /// </summary>
    public class Etape6Vol : EtapeCiel
    {
        class Ronde
        {
            public Transform body;
            public Renderer[] glow;
            public MeshRenderer sign;
            public CharacterId id;
            public Vector3 offset;
            public float z;
            public bool live, taken;
            public int wave;
        }

        public Transform[] kites = Array.Empty<Transform>();
        public Transform ringModel, cloudModel, stormModel, birdModel, dock;
        public SpawnGroup landing;
        public Material signMaterial;

        public const int Waves = 7, WallWave = 4;
        const float Ahead = 62f, Speed = 15f, WaveGap = 5.2f, TakeOff = 2.6f, Hang = 1.75f, HalfWide = 7f, Low = -2.8f, High = 2f, Steer = 7.5f, Catch = 2.1f,
                    WallHold = 7f, LandTime = 3.4f, FromZ = 152f, ToZ = 188f, FromY = 15f, ToY = 24f;

        public bool Flying { get; private set; }
        public int Passed { get; private set; }
        /// <summary>Vagues où les quatre ont franchi leur anneau : chacune fait la fête.</summary>
        public int Together { get; private set; }
        readonly Dictionary<int, int> passedIn = new Dictionary<int, int>();
        public int Wave { get; private set; }
        public bool WallUp { get; private set; }
        public override int StepsDone => Passed + Wave;
        public override bool WaitingOnUnsafeGroundExpected => true;

        readonly Dictionary<ChameleonCharacter, Vector3> at = new Dictionary<ChameleonCharacter, Vector3>();
        readonly Dictionary<ChameleonCharacter, Vector3> speed = new Dictionary<ChameleonCharacter, Vector3>();
        readonly List<ChameleonCharacter> crew = new List<ChameleonCharacter>(4);
        readonly List<Ronde> rings = new List<Ronde>();
        readonly List<(Transform t, Vector3 offset, float size, float pace)> clouds = new List<(Transform, Vector3, float, float)>();
        Transform wall;
        Vector3[] kiteRest;
        float flown, wallZ, ready = -1f, shakeUntil;
        bool over, domeUp;

        void Awake()
        {
            kiteRest = Array.ConvertAll(kites, k => k.position);
            ringModel.gameObject.SetActive(false);
            cloudModel.gameObject.SetActive(false);
            stormModel.gameObject.SetActive(false);
            trails = new Trainee[kites.Length * 2];
            for (int i = 0; i < kites.Length; i++)
                for (int s = 0; s < 2; s++) trails[i * 2 + s] = Trainee.Create(kites[i], new Vector3(s == 0 ? -1.1f : 1.1f, 0.15f, 0f), Cue.Of((CharacterId)i), signMaterial, 0.13f);
            for (int i = 0; i < kites.Length; i++) Badge(kites[i], (CharacterId)i, new Vector3(0f, 0.1f, -0.3f), 0.42f);
        }

        Trainee[] trails;
        void Stream(bool on) { foreach (var t in trails) t.Flowing = on; }

        /// <summary>Le signe du caméléon, blanc, sur son cerf-volant.</summary>
        void Badge(Transform on, CharacterId id, Vector3 local, float size)
        {
            var r = FormesCiel.Make("Signe", on, FormesCiel.Sign(id), signMaterial);
            r.transform.localPosition = local;
            r.transform.localScale = Vector3.one * size;
            FormesCiel.Tint(r, new Color(1f, 0.98f, 0.92f, 1f));
        }

        protected override void Update()
        {
            if (!Flying) Sway();
            if (IsStarted && !IsComplete && !Flying && !over) Board();
            if (Flying) Fly();
        }

        /// <summary>À quai, les cerfs-volants tirent sur leur corde.</summary>
        void Sway()
        {
            if (over) return;
            for (int i = 0; i < kites.Length; i++)
                kites[i].SetPositionAndRotation(kiteRest[i] + new Vector3(Mathf.Sin(Time.time * 1.1f + i) * 0.12f, Mathf.Sin(Time.time * 1.7f + i * 2f) * 0.18f, 0f), Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.3f + i) * 5f));
        }

        void Board()
        {
            bool all = Cue.Everyone(c => c.State == CharacterState.Normal && Cue.Flat(c.Feet, dock.position) < 4.6f);
            if (!all) { ready = -1f; return; }
            if (ready < 0f) ready = Time.time;
            if (Time.time - ready > 1f) StartCoroutine(Launch());
        }

        IEnumerator Launch()
        {
            over = true;
            var from = new Dictionary<ChameleonCharacter, Vector3>();
            foreach (var c in ChameleonCharacter.All)
            {
                c.ForceState(CharacterState.Scripted, this);
                from[c] = c.Feet;
                at[c] = new Vector3(Lane(c.Id), 0f, 0f);
                speed[c] = Vector3.zero;
            }
            AudioManager.Play(Sfx.Launch, dock.position);
            AudioManager.Play(Sfx.Zip, dock.position, 0.6f);
            Refine("Passez dans les anneaux qui portent votre signe !");
            yield return Cue.Over(TakeOff, k =>
            {
                foreach (var c in ChameleonCharacter.All)
                {
                    if (!from.TryGetValue(c, out var a)) { from[c] = a = c.Feet; at[c] = new Vector3(Lane(c.Id), 0f, 0f); speed[c] = Vector3.zero; }
                    Vector3 to = Base(0f) + at[c];
                    Place(c, Vector3.Lerp(a, to, Cue.Smooth(k)) + Vector3.up * (Mathf.Sin(Mathf.PI * k) * 1.5f), 0f);
                }
            });
            flown = 0f;
            Flying = true;
            Stream(true);
            for (int i = 0; i < 26; i++) Cloud(i);
            SendWave();
        }

        static float Lane(CharacterId id) => -4.2f + 2.8f * (int)id;
        float Progress => Mathf.Clamp01(flown / (Waves * WaveGap + 2f));
        static Vector3 Base(float k) => new Vector3(0f, Mathf.Lerp(FromY, ToY, k), Mathf.Lerp(FromZ, ToZ, k));

        void Place(ChameleonCharacter c, Vector3 feet, float bank)
        {
            c.MoveExternal(feet, false);
            c.FaceTowards(feet + Vector3.forward * 5f);
            int i = (int)c.Id;
            if (i < kites.Length) kites[i].SetPositionAndRotation(feet + Vector3.up * (Hang + 1f), Quaternion.Euler(-14f, 0f, -bank * 3.2f));
        }

        // ------------------------------------------------------------------ vol

        void Fly()
        {
            float dt = Time.deltaTime;
            if (!WallUp) flown += dt;
            Vector3 home = Base(Progress);
            crew.Clear();
            crew.AddRange(ChameleonCharacter.All);                                            // copie réutilisée : rien de jeté à chaque image
            foreach (var c in crew)
            {
                if (!c) continue;
                if (c.State != CharacterState.Scripted || c.StateOwner != (object)this) c.ForceState(CharacterState.Scripted, this);      // arrivé ou revenu en plein vol
                if (!at.ContainsKey(c)) { at[c] = new Vector3(Lane(c.Id), 0f, 0f); speed[c] = Vector3.zero; }
                Vector3 want = c.IsHuman ? new Vector3(c.CurrentInput.move.x, c.CurrentInput.move.y, 0f) * Steer : BotAim(c);
                speed[c] = Vector3.Lerp(speed[c], want, 1f - Mathf.Exp(-5f * dt));
                Vector3 p = at[c] + speed[c] * dt;
                at[c] = new Vector3(Mathf.Clamp(p.x, -HalfWide, HalfWide), Mathf.Clamp(p.y, Low, High), 0f);
                float shake = Time.time < shakeUntil ? Mathf.Sin(Time.time * 47f + (int)c.Id) * 0.14f : 0f;
                Place(c, home + at[c] + new Vector3(shake, Mathf.Sin(Time.time * 1.9f + (int)c.Id) * 0.16f, 0f), speed[c].x);
                if (c.Id == CharacterId.Caleon && WallUp && !domeUp && c.CurrentInput.powerPressed) Dome(c);
            }
            MoveRings(home, dt);
            MoveClouds(home, dt);
            MoveWall(home, dt);
            if (Wave < Waves && !WallUp && flown > Wave * WaveGap) SendWave();
            if (Wave >= Waves && !WallUp && rings.TrueForAll(r => !r.live)) { Flying = false; StartCoroutine(Land()); }
        }

        Vector3 BotAim(ChameleonCharacter c)
        {
            Ronde next = null;
            foreach (var r in rings) if (r.live && r.id == c.Id && !r.taken && (next == null || r.z < next.z)) next = r;
            Vector3 to = (next != null ? next.offset : new Vector3(Lane(c.Id), 0f, 0f)) - at[c];
            return Vector3.ClampMagnitude(to * 2.2f, Steer * 0.8f);
        }

        void SendWave()
        {
            Wave++;
            if (Wave == WallWave) { RaiseWall(); return; }
            var lanes = new List<float> { -5.4f, -1.8f, 1.8f, 5.4f };
            for (int i = 0; i < 4; i++)
            {
                int pick = UnityEngine.Random.Range(0, lanes.Count);
                float x = lanes[pick];
                lanes.RemoveAt(pick);
                var r = Free((CharacterId)i);
                r.offset = new Vector3(x + UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(Low * 0.6f, High * 0.95f), 0f);
                r.z = Ahead + 2.5f * i;
                r.live = true;
                r.taken = false;
                r.wave = Wave;
                r.body.gameObject.SetActive(true);
            }
        }

        Ronde Free(CharacterId id)
        {
            foreach (var r in rings) if (!r.live && r.id == id) return r;
            var body = Instantiate(ringModel.gameObject, transform).transform;
            body.name = "Anneau_" + id;
            var n = new Ronde { body = body, id = id, glow = body.GetComponentsInChildren<Renderer>(true) };
            n.sign = FormesCiel.Make("Signe", body, FormesCiel.Sign(id), signMaterial);
            n.sign.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            n.sign.transform.localScale = Vector3.one * 0.62f;
            rings.Add(n);
            return n;
        }

        void MoveRings(Vector3 home, float dt)
        {
            foreach (var r in rings)
            {
                if (!r.live) continue;
                float before = r.z;
                r.z -= Speed * dt;
                Color own = Cue.Of(r.id);
                float fade = Mathf.Clamp01((Ahead + 8f - r.z) / 10f);
                r.body.position = home + r.offset + new Vector3(0f, Hang * 0.5f, r.z);
                r.body.localScale = Vector3.one * (r.z <= 0f ? 1.15f * Mathf.Clamp01(1f + r.z / (r.taken ? 2.2f : 4f)) : Mathf.Lerp(0.3f, 1.15f, fade));      // franchi, il se referme
                Cue.Glow(r.glow, own * own * (r.taken ? 1.7f : 0.95f + 0.25f * Cue.Breath(5f)));
                FormesCiel.Tint(r.sign, new Color(own.r, own.g, own.b, fade));
                if (before > 0f && r.z <= 0f) Cross(r);
                if (r.z < -7f) { r.live = false; r.body.gameObject.SetActive(false); }
            }
        }

        void Cross(Ronde r)
        {
            var c = ChameleonCharacter.Find(r.id);
            if (!c || !at.TryGetValue(c, out var p) || ((Vector2)(p - r.offset)).magnitude > Catch) return;
            r.taken = true;
            Passed++;
            AffectionGauge.Add(1f, c);
            AudioManager.Play(Sfx.Ring, c.Center, 0.8f);
            FxFactory.Burst(FxKind.Sparkle, c.Center, c.Definition.color, 2f);
            FxFactory.Burst(FxKind.Confetti, c.Center, c.Definition.color, 0.7f);
            PhoneFeedback.Send(c, PhoneFeedback.Strength.Light, "");
            passedIn.TryGetValue(r.wave, out int n);
            passedIn[r.wave] = ++n;
            if (n < 4) return;
            Together++;                                                                     // tous les quatre : le ciel fait la fête
            AudioManager.Play(Sfx.PalierComplete, c.Center, 0.55f);
            Vector3 mid = Base(Progress) + Vector3.up;
            foreach (var friend in ChameleonCharacter.All)
            {
                FxFactory.Burst(FxKind.Confetti, friend.Center, friend.Definition.color, 1.4f);
                FxFactory.Burst(FxKind.Sparkle, Vector3.Lerp(friend.Center, mid, 0.5f) + Vector3.forward * 3f, new Color(1f, 0.9f, 0.55f), 2.4f);
                AffectionGauge.Add(1f, friend);
            }
        }

        // ------------------------------------------------------------------ nuages qui défilent, mur d'orage

        void Cloud(int i)
        {
            var t = Instantiate((i % 4 == 3 ? stormModel : cloudModel).gameObject, transform).transform;
            t.gameObject.SetActive(true);
            bool left = i % 2 == 0;
            var o = new Vector3((left ? -1f : 1f) * UnityEngine.Random.Range(11f, 30f), UnityEngine.Random.Range(-13f, 7f), UnityEngine.Random.Range(-10f, Ahead + 30f));
            if (i % 5 == 0) o = new Vector3(UnityEngine.Random.Range(-9f, 9f), UnityEngine.Random.Range(-14f, -8f), o.z);
            clouds.Add((t, o, UnityEngine.Random.Range(1.6f, 4.4f), UnityEngine.Random.Range(0.85f, 1.25f)));
        }

        void MoveClouds(Vector3 home, float dt)
        {
            for (int i = 0; i < clouds.Count; i++)
            {
                var (t, o, size, pace) = clouds[i];
                o.z -= Speed * pace * dt;
                if (o.z < -18f) o.z += Ahead + 50f;
                clouds[i] = (t, o, size, pace);
                t.position = home + o;
                t.localScale = Vector3.one * (size * Mathf.Clamp01((Ahead + 32f - o.z) / 14f));
            }
        }

        void RaiseWall()
        {
            WallUp = true;
            domeUp = false;
            wallZ = Ahead;
            wall = new GameObject("Mur_Orage").transform;
            wall.SetParent(transform, false);
            for (int i = 0; i < 9; i++)
            {
                var t = Instantiate(stormModel.gameObject, wall).transform;
                t.gameObject.SetActive(true);
                t.localPosition = new Vector3(-12f + 3f * i, i % 2 == 0 ? -1.5f : 2.5f, (i % 3) * 1.5f);
                t.localScale = Vector3.one * 3.6f;
            }
            AudioManager.Play(Sfx.Rumble, wall.position);
            Refine("Caléon : ton dôme pour percer l'orage !");
        }

        void MoveWall(Vector3 home, float dt)
        {
            if (!WallUp) return;
            var caleon = ChameleonCharacter.Find(CharacterId.Caleon);
            bool near = wallZ < 15f;
            if (near && !domeUp && caleon && !caleon.IsHuman) Dome(caleon);
            wallZ -= dt * (domeUp ? Speed : near ? Mathf.Max(0.6f, wallZ / WallHold) : Speed);          // sans dôme, il ralentit : le temps de trouver
            wall.position = home + Vector3.forward * wallZ;
            if (AmbianceArchipel.Main && near && UnityEngine.Random.value < dt * 2f) AmbianceArchipel.Main.Flash(0.9f);
            if (wallZ > 1.5f) return;
            if (!domeUp) { shakeUntil = Time.time + 1.2f; AudioManager.Play(Sfx.Hurt, home, 0.6f); }      // secoués, mais on passe
            GroupCamera.Shake(domeUp ? 0.1f : 0.25f, 0.5f);
            FxFactory.Burst(FxKind.Mist, home + new Vector3(0f, -2f, 3f), new Color(0.7f, 0.6f, 0.95f), 1.3f);
            FxFactory.Burst(FxKind.ShieldPop, home, Cue.Caleon, domeUp ? 2.4f : 0.6f);
            AudioManager.Play(Sfx.ShieldBlock, home);
            StartCoroutine(Scatter(wall));
            wall = null;
            WallUp = false;
            Refine("Passez dans les anneaux qui portent votre signe !");
        }

        void Dome(ChameleonCharacter caleon)
        {
            domeUp = true;
            AudioManager.Play(Sfx.ShieldUp, caleon.Center);
            AffectionGauge.Add(2f, caleon);
            FxFactory.Pulse(caleon.Center, 9f, Cue.Caleon);
            FxFactory.Burst(FxKind.ShieldPop, caleon.Center + Vector3.forward * 2f, Cue.Caleon, 2f);
        }

        static IEnumerator Scatter(Transform w)
        {
            var parts = new List<Transform>();
            foreach (Transform t in w) parts.Add(t);
            var from = parts.ConvertAll(t => t.localPosition);
            yield return Cue.Over(0.9f, k =>
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    parts[i].localPosition = from[i] + new Vector3(Mathf.Sign(from[i].x + 0.1f) * 16f * k, from[i].y * 2f * k, -12f * k);
                    parts[i].localScale = Vector3.one * (3.6f * (1f - k));
                }
            });
            Destroy(w.gameObject);
        }

        // ------------------------------------------------------------------ arrivée

        IEnumerator Land()
        {
            var from = new Dictionary<ChameleonCharacter, Vector3>();
            foreach (var c in ChameleonCharacter.All) from[c] = c.Feet;
            AudioManager.Play(Sfx.Zip, Base(1f), 0.6f);
            Stream(false);
            yield return Cue.Over(LandTime, k =>
            {
                foreach (var c in ChameleonCharacter.All)
                {
                    if (!from.TryGetValue(c, out var a)) from[c] = a = c.Feet;
                    Place(c, Vector3.Lerp(a, landing.GetPose((int)c.Id).position, Cue.Smooth(k)) + Vector3.up * (Mathf.Sin(Mathf.PI * k) * 2f), 0f);
                }
                foreach (var (t, _, size, _) in clouds) t.localScale = Vector3.one * (size * (1f - k));
            });
            foreach (var (t, _, _, _) in clouds) Destroy(t.gameObject);
            clouds.Clear();
            foreach (var c in new List<ChameleonCharacter>(ChameleonCharacter.All))
            {
                c.ReleaseState(this);
                c.Motor.ResetMotion(c.Feet);
                FxFactory.Burst(FxKind.Dust, c.Feet, Wind, 1f);
            }
            AudioManager.Play(Sfx.Land, landing.transform.position);
            StartCoroutine(Release());
            Complete();
        }

        /// <summary>Les cerfs-volants, libres, montent seuls dans le ciel.</summary>
        IEnumerator Release()
        {
            var from = Array.ConvertAll(kites, k => k.position);
            yield return Cue.Over(4f, k =>
            {
                for (int i = 0; i < kites.Length; i++)
                {
                    kites[i].position = from[i] + new Vector3((i - 1.5f) * 5f * k, 16f * k * k + 2f * k, 9f * k);
                    kites[i].localScale = Vector3.one * (1f - k * k);
                }
            });
            foreach (var k in kites) k.gameObject.SetActive(false);
        }

        public override BotOrder GetOrder(ChameleonCharacter bot) => BotOrder.MoveTo(dock.position + Formation(bot), 0.6f, false, false, "rejoint son cerf-volant");

        public override string HintFor(ChameleonCharacter c)
        {
            if (!Flying) return over ? null : "Retrouvez-vous tous au bout du ponton.";
            return WallUp ? "Caléon : appuie sur ton pouvoir !" : "Dirigez-vous vers l'anneau qui porte votre signe.";
        }
    }
}
