using System.Collections;
using System.Collections.Generic;
using Chameleo.Level02;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Cinématique de victoire : les quatre caméléons se rassemblent, fusionnent et donnent naissance au caméléon arc-en-ciel.
    /// Réutilisable : il suffit de l'assigner au champ « fusion » d'une <see cref="RainbowFinale"/> (celle de la dernière map ;
    /// sans elle, finale classique). Séquence déterministe à durées fixes, en six phases :
    /// 1. réussite : le jeu s'arrête en douceur, bandes de cinéma, la jauge ATTACHEMENT allume ses quatre couleurs une à une
    ///    et atteint 100 % (le seul endroit du jeu où elle le peut) ;
    /// 2. appel : l'énergie de la jauge part vers chacun, les quatre marchent ensemble (traînées de lumière) jusqu'au pied du cristal ;
    /// 3. fusion : ils deviennent lumière et s'élèvent le long du cristal central avec quatre rubans qui l'enlacent, puis
    ///    s'unissent au-dessus de lui ; le cristal s'illumine de toutes les couleurs, la caméra resserre le cadre, impulsion ;
    /// 4. naissance : un éclat descend du point de fusion, la silhouette du caméléon arc-en-ciel se dessine devant lui, puis la peau se révèle ;
    /// 5. récompense : animation de victoire, onde de couleurs, l'énergie remplit la jauge, l'arc-en-ciel se lève.
    /// 6. Venon : le ciel s'éteint, une ombre immense couvre la clairière, deux yeux s'ouvrent ; le nouveau-né lui fait face.
    /// Seule la jauge est modifiée (complétée) ; tout état statique touché est rétabli à la destruction.
    /// </summary>
    public class FusionCinematic : MonoBehaviour
    {
        public enum Step { None, Success, Call, Fusion, Birth, Reward, Boss, Done }

        [Header("Caméléon né de la fusion")] public RainbowChameleon creature;
        [Header("Matériaux (leurs shaders sont inclus dans la build par la scène)")] public Material glowMaterial, haloMaterial;
        [Header("Mise en scène")]
        [Tooltip("Naissance : devant la source (le cristal), du côté de la caméra de jeu (m)")] public float meetForward = 3f;
        [Tooltip("Rayon du cercle où les quatre se retrouvent, au pied du cristal (m)")] public float meetRadius = 2.05f;
        public float successTime = 2.2f, callTime = 3.4f, fusionTime = 4f, birthTime = 3.4f, rewardTime = 4.2f;
        [Tooltip("Colonnes de lumière du décor, éteintes au début : elles passaient devant le caméléon et délavaient ses couleurs")] public Renderer[] veils = new Renderer[0];
        [Tooltip("Annonce du boss final, après la récompense (0 : pas d'annonce)")] public float bossTime = 6.5f;

        static readonly Color[] DefaultFamily = { new Color(1f, 0.55f, 0.15f), new Color(0.25f, 0.55f, 1f), new Color(0.3f, 0.85f, 0.35f), new Color(0.7f, 0.42f, 1f) };
        const float CoreHeight = 1.35f, PedestalClearance = 1.85f;

        public static Step Current { get; private set; }
        /// <summary>Instant (Time.time) où la phase en cours a commencé.</summary>
        public static float StepStart { get; private set; }
        public static FusionCinematic Playing { get; private set; }
        /// <summary>Point de naissance du caméléon arc-en-ciel (au sol, devant le cristal).</summary>
        public Vector3 MeetPoint { get; private set; }
        /// <summary>Pied du cristal central, où les quatre se retrouvent.</summary>
        public Vector3 FusionPoint { get; private set; }
        public Vector3 CrystalCenter { get; private set; }
        /// <summary>Point de fusion, au-dessus du cristal : les quatre s'y élèvent et s'y unissent.</summary>
        public Vector3 FusionCore { get; private set; }
        public float Duration => successTime + callTime + fusionTime + birthTime + rewardTime + bossTime;
        public FusionGauge Gauge => gauge;
        public FusionOverlay Overlay => overlay;
        public FusionFx Fx => fx;
        /// <summary>Présence de chaque frère autour du caméléon arc-en-ciel (0 : éteint, 1 : normal, plus : il appelle).</summary>
        public readonly float[] SpiritGlow = { 1f, 1f, 1f, 1f };

        /// <summary>Rend la caméra à la suite de la finale (combat de la map 4).</summary>
        public void ReleaseCamera()
        {
            if (rig) rig.enabled = false;
        }

        RainbowFinale finale;
        readonly List<ChameleonCharacter> walkers = new List<ChameleonCharacter>();
        readonly List<float> slotAngle = new List<float>();          // angle de la place de chacun autour du point de rencontre (radians)
        readonly Color[] family = new Color[4];
        FusionFx fx;
        FusionGauge gauge;
        FusionOverlay overlay;
        FusionCamera rig;
        AudioSource callVoice, birthVoice;
        Light glowLight;
        Camera cam;
        Vector3 heart, forward, right;
        bool guideTouched, guideWas, celebrated;

        const float ReadyTimeout = 10f;                                // sécurité : la fusion part quoi qu'il arrive après 10 s

        /// <summary>Sons de la fusion calculés et shaders préchauffés : la cinématique peut commencer sans calcul en cours.</summary>
        public bool Ready => warmed && FusionAudio.Ready || Time.timeSinceLevelLoad > ReadyTimeout;

        bool warmed;

        void Start()
        {
            if (creature) creature.Prepare();
            StartCoroutine(FusionAudio.Prepare());     // après la musique de victoire, par petites tranches
            StartCoroutine(WarmShaders());
        }

        /// <summary>
        /// Le navigateur compile un shader à son premier affichage : la lueur, le halo et la peau du caméléon arc-en-ciel figeaient
        /// l'image (80 ms à l'appel, 175 ms à la naissance, Chrome). On les affiche une fois au chargement, devant la caméra mais
        /// invisibles (lumière nulle, caméléon entièrement découpé), puis on les retire.
        /// </summary>
        IEnumerator WarmShaders()
        {
            yield return null;
            var view = Camera.main;
            if (!view) { warmed = true; yield break; }
            Vector3 at = view.transform.position + view.transform.forward * 3f;
            var temp = new List<GameObject>();
            foreach (var source in new[] { glowMaterial, haloMaterial })
            {
                if (!source) continue;
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(go.GetComponent<Collider>());
                go.name = "Prechauffage_" + source.name;
                go.transform.SetPositionAndRotation(at, view.transform.rotation);
                go.transform.localScale = Vector3.one * 0.05f;
                var m = new Material(source);
                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.black);       // lumière ajoutée nulle
                if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", 0f);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                temp.Add(go);
            }
            if (creature) creature.Warm(at);
            // lumière ponctuelle quasi nulle : la lumière de la fusion est la seule lumière additionnelle de la finale ; sans elle,
            // le navigateur compilait les variantes « lumière additionnelle » des shaders à l'écran au début de la fusion
            var warmLight = new GameObject("Prechauffage_Lumiere").AddComponent<Light>();
            warmLight.type = LightType.Point;
            warmLight.shadows = LightShadows.None;
            warmLight.range = 30f;
            warmLight.intensity = 0.001f;
            warmLight.transform.position = at;
            yield return null;
            yield return null;
            Destroy(warmLight.gameObject);
            foreach (var go in temp)
            {
                if (!go) continue;
                Destroy(go.GetComponent<Renderer>().sharedMaterial);
                Destroy(go);
            }
            if (creature) creature.EndWarm();
            warmed = true;
        }

        void OnDestroy()
        {
            RestoreLight();
            if (guideTouched) CaleaGuide.Enabled = guideWas;
            if (Playing == this) { Playing = null; Current = Step.None; }
        }

        void Enter(Step step)
        {
            Current = step;
            StepStart = Time.time;
            Debug.Log($"FUSION phase={step} t={Time.time:0.00} jauge={AffectionGauge.Value:0.#}");
        }

        // ------------------------------------------------------------------ séquence

        public IEnumerator Play(RainbowFinale owner, List<ChameleonCharacter> party)
        {
            finale = owner;
            Playing = this;
            Setup(party);
            yield return Success();
            yield return Call();
            yield return Fuse();
            StartCoroutine(CelebrateThen());
            yield return Birth();
            yield return Reward();
            while (!celebrated) yield return null;
            if (bossTime > 0f) yield return Boss();
            Enter(Step.Done);
        }

        IEnumerator CelebrateThen()
        {
            yield return finale.Celebrate(birthTime + rewardTime, false);   // la source se colore, l'arc-en-ciel se lève, les éclats tournoient
            celebrated = true;
        }

        void Setup(List<ChameleonCharacter> party)
        {
            heart = finale.source ? finale.source.position : transform.position;
            var group = GroupCamera.Main;
            cam = group ? group.View : Camera.main;
            forward = group ? Flat(group.offset) : (cam ? Flat(cam.transform.position - heart) : Vector3.zero);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.back;
            right = Vector3.Cross(Vector3.up, -forward);
            MeetPoint = Ground(heart + forward * meetForward);
            FusionPoint = heart;
            CrystalCenter = heart + Vector3.up * CoreHeight;
            float top = heart.y + CoreHeight * 2f;
            if (finale.sourceRenderers != null && finale.sourceRenderers.Length > 0)
            {
                var b = new Bounds();
                bool any = false;
                foreach (var r in finale.sourceRenderers)
                {
                    if (!r) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                if (any) { CrystalCenter = new Vector3(heart.x, b.center.y, heart.z); top = b.max.y; }
            }
            FusionCore = new Vector3(heart.x, top + AboveCrystal, heart.z);
            coreLift = FusionCore.y - FusionPoint.y;

            var hud = HUD.Current;
            if (hud) hud.EnterCinematic();
            WorldBubble.HideAll(true);
            guideWas = CaleaGuide.Enabled;
            guideTouched = true;
            CaleaGuide.Enabled = false;

            for (int i = 0; i < 4; i++) family[i] = DefaultFamily[i];
            foreach (var c in party)
            {
                if (!c) continue;
                if ((int)c.Id < 4) family[(int)c.Id] = c.Definition.color;
                if (c.IsRespawning) c.Visual.SetCinematic(0f, false, false);   // retombé à l'instant : il rejoint la lumière sans être vu
                else walkers.Add(c);
                c.Motor.Velocity = Vector3.zero;
            }
            walkers.Sort((a, b) => a.Id.CompareTo(b.Id));
            AssignPlaces();

            var fxGo = new GameObject("Fusion_Effets");
            fxGo.transform.SetParent(transform, false);
            fx = fxGo.AddComponent<FusionFx>();
            fx.Init(glowMaterial, haloMaterial);
            glowLight = fx.PointLight("Lumiere_Fusion", new Color(1f, 0.85f, 0.6f), 9f);
            glowLight.transform.position = FusionCore + forward * 1.2f;
            overlay = FusionOverlay.Create(transform);
            gauge = overlay.gameObject.AddComponent<FusionGauge>();
            gauge.Init(hud, overlay.SparkLayer, family);
            callVoice = gameObject.AddComponent<AudioSource>();
            birthVoice = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { callVoice, birthVoice }) { s.playOnAwake = false; s.spatialBlend = 0f; s.loop = false; }

            if (cam)
            {
                rig = cam.GetComponent<FusionCamera>();
                if (!rig) rig = cam.gameObject.AddComponent<FusionCamera>();
                cameraPath = CameraPath(group);
                rig.Play(cam, cameraPath, forward);
            }
            Debug.Log($"FUSION debut cristal={CrystalCenter} naissance={MeetPoint} caméléons={walkers.Count} jauge={AffectionGauge.Value:0.#}");
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero;
        }

        Vector3 Ground(Vector3 p)
        {
            var mask = Layers.SolidMask;
            if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out var hit, 12f, mask, QueryTriggerInteraction.Ignore)) return hit.point;
            p.y = heart.y;
            return p;
        }

        Vector3 Dir(float angle) => right * Mathf.Cos(angle) + forward * Mathf.Sin(angle);

        Vector3 Place(int i) => Ground(FusionPoint + Dir(slotAngle[i]) * meetRadius);

        /// <summary>Places autour du point de rencontre, attribuées dans l'ordre où chacun se trouve autour de la source (chemins sans croisement).</summary>
        void AssignPlaces()
        {
            int n = walkers.Count;
            slotAngle.Clear();
            if (n == 0) return;
            var slots = new List<float>();
            for (int k = 0; k < n; k++) slots.Add(Mathf.PI * 0.5f + Mathf.PI * 2f * (k + 0.5f) / n);     // en losange face à la caméra (4)
            float AroundHeart(Vector3 p) { Vector3 d = p - heart; return Mathf.Atan2(Vector3.Dot(d, forward), Vector3.Dot(d, right)); }
            var order = new List<int>();
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => AroundHeart(walkers[a].Feet).CompareTo(AroundHeart(walkers[b].Feet)));
            var slotOrder = new List<int>();
            for (int k = 0; k < n; k++) slotOrder.Add(k);
            slotOrder.Sort((a, b) => AroundHeart(FusionPoint + Dir(slots[a]) * meetRadius).CompareTo(AroundHeart(FusionPoint + Dir(slots[b]) * meetRadius)));
            int best = 0;
            float bestCost = float.MaxValue;
            for (int shift = 0; shift < n; shift++)
            {
                float cost = 0f;
                for (int j = 0; j < n; j++)
                    cost += Vector3.Distance(walkers[order[j]].Feet, FusionPoint + Dir(slots[slotOrder[(j + shift) % n]]) * meetRadius);
                if (cost < bestCost) { bestCost = cost; best = shift; }
            }
            for (int i = 0; i < n; i++) slotAngle.Add(0f);
            for (int j = 0; j < n; j++) slotAngle[order[j]] = slots[slotOrder[(j + best) % n]];
        }

        static float SS(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        void Face(ChameleonCharacter c, Vector3 dir, float rate)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-5f) return;
            c.transform.rotation = Quaternion.Slerp(c.transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-Time.deltaTime * rate));
        }

        // ------------------------------------------------------------------ 1. réussite

        IEnumerator Success()
        {
            Enter(Step.Success);
            overlay.ShowBars(true);
            StartCoroutine(Sound(callVoice, false));
            overlay.Say("Toute la famille est réunie…", 1.5f);
            var called = new bool[4];
            float nextLeaf = 0f;
            bool full = false;
            var veil = new MaterialPropertyBlock();
            for (float t = 0f; t < successTime; t += Time.deltaTime)
            {
                for (int id = 0; id < 4; id++)
                {
                    if (called[id] || t < 0.4f + id * 0.4f) continue;
                    called[id] = true;
                    gauge.Call(id);                                     // la jauge allume la couleur de chacun, qui répond
                    var c = walkers.Find(w => (int)w.Id == id);
                    if (c) { c.Visual.PlayOneShot("Happy", 1.3f); FxFactory.Burst(FxKind.Sparkle, c.Center, family[id], 0.7f); }
                }
                foreach (var c in walkers) { c.Motor.Velocity = Vector3.zero; Face(c, FusionPoint - c.Feet, 3f); }
                if (!full && t >= FullAt) { full = true; AffectionGauge.CompleteByReunion(); gauge.Complete(); Debug.Log("FUSION jauge 100 %"); }
                FadeVeils(veil, 1f - SS(0.2f, 1.8f, t));
                glowLight.intensity = Mathf.Lerp(0f, 0.8f, SS(0f, successTime, t));
                if (t >= nextLeaf)
                {
                    nextLeaf = t + 0.35f;                               // la forêt réagit doucement : quelques feuilles dorées
                    Vector3 p = MeetPoint + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(2f, 7f) + Vector3.up * Random.Range(3f, 5f);
                    FxFactory.Burst(FxKind.Leaves, p, Color.Lerp(new Color(0.6f, 0.9f, 0.35f), new Color(1f, 0.82f, 0.35f), Random.value), 0.9f);
                }
                yield return null;
            }
            AffectionGauge.CompleteByReunion();
            foreach (var v in veils) if (v) v.enabled = false;
        }

        void FadeVeils(MaterialPropertyBlock block, float k)
        {
            foreach (var v in veils)
            {
                if (!v || !v.sharedMaterial) continue;
                foreach (var id in new[] { "_BaseColor", "_EmissionColor" })
                {
                    if (!v.sharedMaterial.HasProperty(id)) continue;
                    Color c = v.sharedMaterial.GetColor(id);
                    block.SetColor(id, id == "_BaseColor" ? new Color(c.r, c.g, c.b, c.a * k) : c * k);
                }
                v.SetPropertyBlock(block);
            }
        }

        const float FullAt = 1.7f;                                   // les quatre couleurs sont allumées : la jauge se remplit

        // ------------------------------------------------------------------ 2. appel

        IEnumerator Call()
        {
            Enter(Step.Call);
            int n = walkers.Count;
            var trails = new List<TrailRenderer>();
            var startPolar = new Vector2[n];
            var endPolar = new Vector2[n];
            var y = new float[n];
            var prev = new Vector3[n];
            var delay = new float[n];
            var arrived = new bool[n];
            var plan = new WalkPlan[n];
            float walk = callTime - 0.45f;
            for (int i = 0; i < n; i++)
            {
                var c = walkers[i];
                trails.Add(fx.Trail(c.transform, Vector3.up * 0.5f, family[(int)c.Id % 4], 0.3f, 1.3f));
                gauge.SendTo(c.transform, family[(int)c.Id % 4], 0.1f + 0.14f * i);
                startPolar[i] = Polar(c.Feet);
                endPolar[i] = Polar(Place(i));
                endPolar[i].x = startPolar[i].x + Mathf.DeltaAngle(startPolar[i].x * Mathf.Rad2Deg, endPolar[i].x * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                plan[i] = PlanWalk(c, startPolar[i], endPolar[i]);
                y[i] = c.Feet.y;
                prev[i] = c.Feet;
                delay[i] = 0.12f * i;
            }
            var ring = fx.Halo("Cercle_Rencontre", 1f, 0f, 0f);
            ring.transform.SetPositionAndRotation(FusionPoint + Vector3.up * 0.05f, Quaternion.Euler(90f, 0f, 0f));
            ring.transform.localScale = Vector3.one * (meetRadius / 0.32f);
            for (float t = 0f; t < callTime; t += Time.deltaTime)
            {
                float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                for (int i = 0; i < n; i++)
                {
                    var c = walkers[i];
                    float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - delay[i]) / (walk - delay[i])));
                    float a = Mathf.Lerp(startPolar[i].x, endPolar[i].x, e);
                    float r = WalkRadius(startPolar[i], endPolar[i], e) + Sample(plan[i].detour, e);
                    Vector3 p = heart + (right * Mathf.Cos(a) + forward * Mathf.Sin(a)) * r;
                    float ground = Ground(p).y;
                    if (ground > y[i] + ClimbLimit) ground = y[i];                   // haut d'un menhir ou d'un rocher : on ne grimpe pas dessus
                    float target = Mathf.Max(ground, Sample(plan[i].rise, e));       // marche du socle : petit bond avant le rebord, pas dedans
                    y[i] = Mathf.Lerp(y[i], target, 1f - Mathf.Exp(-dt * (target > y[i] ? RiseRate : FallRate)));
                    p.y = y[i];
                    c.MoveExternal(p, false);
                    Vector3 v = (p - prev[i]) / dt;
                    prev[i] = p;
                    c.Motor.Velocity = new Vector3(v.x, 0f, v.z);                  // choix du clip (marche, course) calé sur la vitesse réelle
                    Face(c, e < 0.92f && v.sqrMagnitude > 0.04f ? v : FusionPoint - p, e < 0.92f ? 10f : 5f);
                    if (!arrived[i] && e >= 1f)
                    {
                        arrived[i] = true;
                        FxFactory.Burst(FxKind.Sparkle, c.Feet + Vector3.up * 0.2f, family[(int)c.Id % 4], 0.6f);
                    }
                }
                FusionFx.SetHalo(ring, 0.9f * SS(1.4f, callTime, t), 0.32f, 0.03f);
                glowLight.intensity = Mathf.Lerp(0.8f, 1.4f, SS(0f, callTime, t));
                yield return null;
            }
            foreach (var c in walkers) c.Motor.Velocity = Vector3.zero;
            foreach (var tr in trails) if (tr) tr.emitting = false;
            ringRenderer = ring;
        }

        Renderer ringRenderer;
        List<Renderer> crystalShells = new List<Renderer>();
        float coreLift = CoreHeight;
        // rubans autour du cristal ; lueur multicolore gardée par le cristal après la fusion
        const float CrystalCover = 0.75f;
        const float CrystalWrap = 1.0f, CrystalGlowFill = 0.4f, CrystalGlowRim = 1.4f, AboveCrystal = 0.8f;

        // Trajet de l'appel, préparé au départ. Détour autour d'un menhir ou d'un rocher : écart vers l'extérieur (ou l'intérieur) du
        // cercle, le plus court qui libère le corps, étalé un peu avant et après l'obstacle ; rien à l'arrivée (la place au pied du
        // cristal est libre). Hauteur : la marche du socle (0,5 m, plus haute qu'un pas) se franchit d'un petit bond qui commence
        // avant le rebord ; sans cela le corps, qui suit le sol avec retard, entrait dans le rebord.
        const int DetourSamples = 40, DetourSpread = 4, RiseLookAhead = 2;
        const float DetourStep = 0.3f, DetourMax = 2.4f, ClimbLimit = 0.6f, HopMax = 0.4f, HopStep = 0.05f;
        const float RiseRate = 25f, FallRate = 10f;

        struct WalkPlan { public float[] detour, rise; }

        float WalkRadius(Vector2 from, Vector2 to, float e) => Mathf.Max(Mathf.Lerp(from.y, to.y, e), Mathf.Min(PedestalClearance, from.y));

        WalkPlan PlanWalk(ChameleonCharacter c, Vector2 from, Vector2 to)
        {
            var cc = c.Motor.Controller;
            var need = new float[DetourSamples + 1];
            for (int k = 0; k <= DetourSamples; k++)
            {
                float e = k / (float)DetourSamples;
                need[k] = FreeOffset(cc, Mathf.Lerp(from.x, to.x, e), WalkRadius(from, to, e), c.Feet.y);
            }
            var spread = new float[need.Length];
            for (int k = 0; k < need.Length; k++)
                for (int j = Mathf.Max(0, k - DetourSpread); j <= Mathf.Min(need.Length - 1, k + DetourSpread); j++)
                {
                    float v = need[j] * (1f - Mathf.Abs(j - k) / (DetourSpread + 1f));
                    if (Mathf.Abs(v) > Mathf.Abs(spread[k])) spread[k] = v;
                }
            for (int k = 0; k < spread.Length; k++) spread[k] *= 1f - SS(0.85f, 1f, k / (float)DetourSamples);
            return new WalkPlan { detour = spread, rise = PlanRise(cc, from, to, spread, c.Feet.y) };
        }

        /// <summary>Hauteur des pieds à chaque pas du trajet : le sol, plus le petit bond qui libère le corps, pris un peu en avance.</summary>
        float[] PlanRise(CharacterController cc, Vector2 from, Vector2 to, float[] detour, float feetY)
        {
            var rise = new float[DetourSamples + 1];
            float y = feetY;
            for (int k = 0; k <= DetourSamples; k++)
            {
                float e = k / (float)DetourSamples;
                Vector3 g = Ground(heart + Dir(Mathf.Lerp(from.x, to.x, e)) * (WalkRadius(from, to, e) + detour[k]));
                if (g.y > y + ClimbLimit) g.y = y;
                rise[k] = g.y + Mathf.Max(0f, Hop(cc, g));
                y = g.y;
            }
            var ahead = new float[rise.Length];
            for (int k = 0; k < rise.Length; k++)
            {
                ahead[k] = rise[k];
                for (int j = k + 1; j <= Mathf.Min(rise.Length - 1, k + RiseLookAhead); j++) ahead[k] = Mathf.Max(ahead[k], rise[j]);
            }
            return ahead;
        }

        /// <summary>De combien soulever le corps pour qu'il soit libre (petit bond par-dessus une marche) ; -1 si un bond ne suffit pas.</summary>
        static float Hop(CharacterController cc, Vector3 feet)
        {
            for (float h = 0f; h <= HopMax + 0.001f; h += HopStep)
                if (BodyPath.Free(cc, feet + Vector3.up * h)) return h;
            return -1f;
        }

        float FreeOffset(CharacterController cc, float angle, float radius, float feetY)
        {
            if (Walkable(cc, angle, radius, feetY)) return 0f;
            for (float o = DetourStep; o <= DetourMax + 0.001f; o += DetourStep)
            {
                if (Walkable(cc, angle, radius + o, feetY)) return o;
                if (radius - o > PedestalClearance && Walkable(cc, angle, radius - o, feetY)) return -o;
            }
            return 0f;
        }

        /// <summary>
        /// Le haut d'un menhir ou d'un rocher n'est pas un sol pour la marche (on ne grimpe pas dessus) : c'est un obstacle. Une marche
        /// qu'un petit bond franchit n'en est pas un.
        /// </summary>
        bool Walkable(CharacterController cc, float angle, float radius, float feetY)
        {
            Vector3 g = Ground(heart + Dir(angle) * radius);
            return g.y <= feetY + ClimbLimit && (BodyPath.Free(cc, g) || BodyPath.Free(cc, g + Vector3.up * HopMax));
        }

        static float Sample(float[] plan, float e)
        {
            float x = Mathf.Clamp01(e) * DetourSamples;
            int k = Mathf.Min((int)x, DetourSamples - 1);
            return Mathf.Lerp(plan[k], plan[k + 1], x - k);
        }

        Vector2 Polar(Vector3 p)
        {
            Vector3 d = p - heart;
            return new Vector2(Mathf.Atan2(Vector3.Dot(d, forward), Vector3.Dot(d, right)), new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, forward)).magnitude);
        }

        // ------------------------------------------------------------------ 3. fusion

        IEnumerator Fuse()
        {
            Enter(Step.Fusion);
            int n = walkers.Count;
            var overlays = new Material[n];
            var baseY = new float[n];
            for (int i = 0; i < n; i++)
            {
                var c = walkers[i];
                overlays[i] = fx.Overlay(family[(int)c.Id % 4]);
                c.Visual.SetCinematicOverlay(overlays[i]);
                c.Visual.SetCinematic(1f, true, false);
                c.Visual.PlayOneShot("Magic", 1.6f);
                baseY[i] = c.Feet.y;
            }
            // quatre rubans, un par couleur de la famille : ils partent de chacun (ou du centre pour un absent) et s'entrelacent
            var ribbons = new Transform[4];
            var ribbonStart = new Vector3[4];
            var ribbonAngle = new float[4];
            for (int id = 0; id < 4; id++)
            {
                int w = walkers.FindIndex(c => (int)c.Id == id);
                ribbonStart[id] = w >= 0 ? walkers[w].Center : FusionCore;
                ribbonAngle[id] = w >= 0 ? slotAngle[w] : Mathf.PI * 0.5f * id;
                var head = fx.Glow("Ruban_" + id, PrimitiveType.Sphere, family[id], 0.8f, 1.2f, 2.5f);
                head.transform.localScale = Vector3.one * 0.16f;
                head.transform.position = ribbonStart[id];
                fx.Trail(head.transform, Vector3.zero, family[id], 0.24f, 0.85f);
                ribbons[id] = head.transform;
            }
            // le cristal central s'illumine de toutes les couleurs ; l'énergie se concentre au-dessus de lui
            crystalShells = fx.Shells(finale.sourceRenderers);
            var core = fx.Glow("Coeur_Energie", PrimitiveType.Sphere, Color.white, 0.5f, 1.5f, 3f);
            FusionFx.SetSpectrum(core, 1f);
            core.transform.position = FusionCore;
            core.transform.localScale = Vector3.zero;
            var halo = fx.Halo("Halo_Energie", 1f, 0.6f, 0f);
            halo.transform.position = core.transform.position;
            halo.transform.localScale = Vector3.one * 3.4f;
            var sparks = fx.Sparks("Etincelles_Fusion", family);
            sparks.transform.position = core.transform.position;
            var emission = sparks.emission;
            float T = fusionTime;
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float spin = 0.8f * t + 9.2f * t * t * t / (3f * T * T);          // vitesse angulaire de 0,8 à 10 rad/s
                for (int id = 0; id < 4; id++)
                {
                    float a = ribbonAngle[id] + spin;
                    // les rubans s'enroulent autour du cristal en montant, puis se rejoignent au-dessus de lui
                    float rr = Mathf.Lerp(Mathf.Lerp(meetRadius, CrystalWrap, SS(0.3f, 2.2f, t)), 0.05f, SS(2.6f, 3.6f, t));
                    float hh = Mathf.Lerp(0.55f, coreLift, SS(0.2f, 3f, t)) + 0.35f * Mathf.Sin(2f * a + id * Mathf.PI * 0.5f) * (rr / meetRadius);
                    Vector3 path = FusionPoint + Dir(a) * rr + Vector3.up * hh;
                    ribbons[id].position = Vector3.Lerp(ribbonStart[id], path, SS(0f, 0.6f, t));
                }
                for (int i = 0; i < n; i++)
                {
                    var c = walkers[i];
                    float ca = slotAngle[i] + spin * 0.8f * SS(0.4f, 3.2f, t);
                    // ils s'élèvent le long du cristal, puis se rapprochent au-dessus de lui (jamais à travers)
                    float lift = SS(0.4f, 2.4f, t) * (coreLift - 0.5f);
                    float cr = Mathf.Lerp(meetRadius, 0.15f, SS(1.9f, 3.2f, t));
                    Vector3 p = FusionPoint + Dir(ca) * cr;
                    p.y = Mathf.Lerp(baseY[i], FusionPoint.y, SS(0.2f, 1.2f, t)) + lift;
                    c.MoveExternal(p, false);
                    c.Motor.Velocity = Vector3.zero;
                    if (t > 0.4f) Face(c, Dir(ca + Mathf.PI * 0.5f), 6f);                // ils tournent ensemble, dans le sens des rubans
                    float scale = 1f - SS(1.7f, 3.2f, t);                                  // tous ensemble : fusion simultanée
                    c.Visual.SetCinematic(scale, scale > 0.01f, false);
                    // couleur saturée (canaux au carré) : en s'ajoutant au corps, la lueur garde la teinte du caméléon au lieu de
                    // blanchir vers le jaune (Caléo) ou le cyan (Caléa)
                    Color glow = family[(int)c.Id % 4];
                    glow = new Color(glow.r * glow.r, glow.g * glow.g, glow.b * glow.b);
                    FusionFx.SetGlow(overlays[i], glow, SS(0f, 0.8f, t) * 0.45f + SS(1.2f, 2.8f, t) * 1.6f, SS(0f, 0.8f, t) * 2.4f, 0f);
                }
                float grow = SS(0.6f, 2.6f, t) * 0.6f;
                float squeeze = SS(3f, 3.7f, t);
                core.transform.localScale = Vector3.one * Mathf.Lerp(grow, 0.36f, squeeze);
                FusionFx.SetGlow(core, Color.white, 0.6f, 1.5f, Mathf.Lerp(3f, 6f, squeeze));
                FusionFx.Billboard(halo.transform, cam);
                FusionFx.SetHaloShape(halo, 1f, 0.6f + squeeze * 1.4f, SS(2.6f, 3.6f, t) * 1.3f, 0.15f + t * 0.25f);
                FusionFx.SetHalo(halo, SS(0.8f, 2.6f, t) * (1.2f + squeeze * 0.8f), Mathf.Lerp(0.3f, 0.12f, squeeze), Mathf.Lerp(0.05f, 0.03f, squeeze));
                FusionFx.SetHalo(ringRenderer, 0.9f + SS(0f, 2f, t) * 0.6f, 0.32f, 0.03f);
                emission.rateOverTime = 140f * SS(0.6f, 1.6f, t) * (1f - SS(3f, 3.4f, t));
                glowLight.color = FusionFx.Spectrum(t * 0.3f);
                glowLight.intensity = Mathf.Lerp(1.4f, 3.2f, SS(0f, T, t));
                glowLight.transform.position = core.transform.position + Vector3.up * 0.4f;
                gauge.SetBlend(SS(0.6f, 3.4f, t));
                foreach (var sh in crystalShells)
                {
                    FusionFx.SetGlow(sh, Color.white, SS(0.4f, 3.6f, t) * 0.8f, SS(0f, 2f, t) * 1.8f, 0f);
                    FusionFx.SetCover(sh, SS(0.4f, 3f, t) * CrystalCover);
                }
                yield return null;
            }
            // impulsion : l'instant de la fusion
            foreach (var c in walkers)
            {
                c.MoveExternal(FusionPoint, false);
                c.Visual.SetCinematic(0f, false, false);
                c.Visual.SetCinematicOverlay(null);
            }
            foreach (var r in ribbons) if (r) Destroy(r.gameObject, 0.05f);
            Destroy(core.gameObject);
            emission.rateOverTime = 0f;
            sparks.Emit(160);
            StartCoroutine(Shockwaves(halo));
            overlay.Flash(0.45f, 0.7f);                                         // éclair bref : le cristal reste lisible
            if (rig) rig.Shake(0.12f, 0.6f);
            gauge.Pulse();
            StartCoroutine(Sound(birthVoice, true));
            Debug.Log($"FUSION impulsion t={Time.time:0.00}");
        }

        IEnumerator Shockwaves(Renderer halo)
        {
            var sphere = fx.Glow("Onde_Lumiere", PrimitiveType.Sphere, Color.white, 0.15f, 2f, 0f);
            FusionFx.SetSpectrum(sphere, 1f);
            sphere.transform.position = FusionCore;
            var ground = fx.Halo("Onde_Sol", 1f, 0f, 0f);
            ground.transform.SetPositionAndRotation(FusionPoint + Vector3.up * 0.06f, Quaternion.Euler(90f, 0f, 0f));
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                float k = t / 1.5f;
                float s = Mathf.Clamp01(t / 0.9f);
                sphere.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 9f, 1f - (1f - s) * (1f - s));
                FusionFx.SetGlow(sphere, Color.white, 0.15f * (1f - s), 2f * (1f - s), 0f);
                ground.transform.localScale = Vector3.one * Mathf.Lerp(2f, 26f, 1f - (1f - k) * (1f - k));
                FusionFx.SetHalo(ground, 1.8f * (1f - k), 0.42f, 0.035f);
                FusionFx.Billboard(halo.transform, cam);
                FusionFx.SetHalo(halo, 2.2f * (1f - k), Mathf.Lerp(0.12f, 0.45f, k), 0.05f);
                FusionFx.SetHalo(ringRenderer, 1.5f * (1f - k), 0.32f, 0.03f);
                glowLight.intensity = Mathf.Lerp(6f, 1.6f, Mathf.Sqrt(k));
                foreach (var sh in crystalShells) FusionFx.SetGlow(sh, Color.white, Mathf.Lerp(1.8f, CrystalGlowFill, Mathf.Sqrt(k)), Mathf.Lerp(3f, CrystalGlowRim, k), 0f);
                yield return null;
            }
            Destroy(sphere.gameObject);
            Destroy(ground.gameObject);
            Destroy(halo.gameObject);
            if (ringRenderer) Destroy(ringRenderer.gameObject);
        }

        // ------------------------------------------------------------------ 4. naissance

        IEnumerator Birth()
        {
            Enter(Step.Birth);
            // trois-quarts face : à mi-chemin entre l'avant de la clairière et la caméra du plan de récompense
            float turn = cameraPath != null && rewardKey < cameraPath.Length ? cameraPath[rewardKey].azimuth * 0.6f : 0f;
            Quaternion facing = Quaternion.LookRotation(Quaternion.AngleAxis(turn, Vector3.up) * forward);
            front = facing * Vector3.forward;
            if (creature)
            {
                creature.Appear(MeetPoint, facing);
                creature.Play("magic_nova", 0f, "idle");
                Debug.Log($"FUSION naissance {creature.Describe()}");
            }
            var column = fx.Glow("Colonne_Lumiere", PrimitiveType.Cylinder, Color.white, 0.35f, 0f, 2.5f);
            FusionFx.SetSpectrum(column, 0.6f, 1f);
            FusionFx.SetCull(column, UnityEngine.Rendering.CullMode.Front);      // seulement derrière lui : sa silhouette reste à ses couleurs
            // l'éclat né du cristal descend jusqu'au point de naissance
            var spark = fx.Glow("Eclat_Naissance", PrimitiveType.Sphere, Color.white, 0.9f, 1.5f, 3f);
            FusionFx.SetSpectrum(spark, 1f);
            Vector3 sparkFrom = FusionCore, sparkTo = MeetPoint + Vector3.up * 1f;
            column.transform.position = MeetPoint + Vector3.up * 3.5f;
            var halo = fx.Halo("Halo_Naissance", 1f, 0.4f, 0.8f);
            halo.transform.position = MeetPoint + Vector3.up * 0.9f - forward * 0.3f;
            halo.transform.localScale = Vector3.one * 4.2f;
            float nextSparkle = 0f;
            bool said = false;
            for (float t = 0f; t < birthTime; t += Time.deltaTime)
            {
                float reveal = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 1.5f), 3f);
                if (creature)
                {
                    creature.SetReveal(reveal, 1f - SS(0.6f, 2.6f, t));
                    if (!birthLogged && t >= 0.7f) { birthLogged = true; Debug.Log($"FUSION naissance t=0.7 {creature.Describe()}"); }
                    creature.Look(SS(1.6f, 2.4f, t));
                }
                if (spark)
                {
                    float k = SS(0f, BirthSparkTime, t);
                    spark.transform.position = Vector3.Lerp(sparkFrom, sparkTo, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.3f;
                    spark.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, 0.9f, k) * (1f - SS(BirthSparkTime, BirthSparkTime + 0.5f, t));
                    if (t > BirthSparkTime + 0.5f) { Destroy(spark.gameObject); spark = null; }
                }
                foreach (var sh in crystalShells) FusionFx.SetGlow(sh, Color.white, CrystalGlowFill, CrystalGlowRim, 0f);
                float w = Mathf.Lerp(1.1f, 0.15f, SS(0f, 1.6f, t));
                column.transform.localScale = new Vector3(w, 3.5f, w);
                FusionFx.SetGlow(column, new Color(1f, 1f, 1f, 1f - SS(0.4f, 2f, t)), 0.35f, 0f, 2.5f);
                FusionFx.Billboard(halo.transform, cam);
                FusionFx.SetHalo(halo, 1.4f * (1f - SS(0.2f, 2.6f, t)), Mathf.Lerp(0.3f, 0.45f, SS(0f, 2.6f, t)), 0.04f);
                if (t >= nextSparkle && t < 2.6f)
                {
                    nextSparkle = t + 0.12f;
                    Vector3 p = MeetPoint + Vector3.up * Random.Range(0.2f, 1.5f) + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.3f, 0.9f);
                    FxFactory.Burst(FxKind.Sparkle, p, FusionFx.Spectrum(Random.value), 0.55f);
                }
                if (!said && t >= 1.2f)
                {
                    said = true;
                    overlay.Say(RainbowText("Le caméléon arc-en-ciel est né !"), 2.4f);
                }
                glowLight.color = FusionFx.Spectrum(0.05f + t * 0.08f);
                yield return null;
            }
            Destroy(column.gameObject);
            Destroy(halo.gameObject);
            if (spark) Destroy(spark.gameObject);
        }

        const float BirthSparkTime = 0.35f;
        Vector3 front;

        /// <summary>
        /// Les quatre frères sont en lui : quatre lueurs à leurs couleurs tournent autour du caméléon arc-en-ciel, avec leur traînée,
        /// de la récompense à l'écran de victoire. Elles se resserrent autour de lui quand Venon paraît.
        /// </summary>
        IEnumerator Spirits()
        {
            float h = creature ? creature.Height : 2f;
            var orbs = new Transform[4];
            var trails = new TrailRenderer[4];
            for (int i = 0; i < 4; i++)
            {
                var o = fx.Glow("Esprit_" + i, PrimitiveType.Sphere, family[i], 1.5f, 1.2f, 0f);
                orbs[i] = o.transform;
                orbs[i].position = MeetPoint + Vector3.up * h * 0.5f;
                orbs[i].localScale = Vector3.zero;
                trails[i] = fx.Trail(orbs[i], Vector3.zero, family[i], 0.14f, 0.7f);
            }
            float radius = 0.3f, start = Time.time;
            while (this)
            {
                float t = Time.time - start;
                radius = Mathf.Lerp(radius, h * (Current == Step.Boss ? 0.52f : 0.68f), 1f - Mathf.Exp(-2f * Time.deltaTime));
                Vector3 body = creature ? creature.transform.position : MeetPoint;       // elles suivent le caméléon s'il se déplace
                for (int i = 0; i < 4; i++)
                {
                    float a = t * 1.5f + i * Mathf.PI * 0.5f;
                    orbs[i].position = body + new Vector3(Mathf.Cos(a) * radius, h * (0.45f + 0.22f * Mathf.Sin(t * 1.1f + i * 1.7f)), Mathf.Sin(a) * radius);
                    orbs[i].localScale = Vector3.Lerp(orbs[i].localScale, Vector3.one * (0.15f * Mathf.Max(1f, h * 0.45f) * SpiritGlow[i] * SS(0f, 0.6f, t)), 1f - Mathf.Exp(-10f * Time.deltaTime));
                    trails[i].emitting = SpiritGlow[i] > 0.05f;
                }
                yield return null;
            }
        }

        static string RainbowText(string text)
        {
            var sb = new System.Text.StringBuilder();
            int letters = 0;
            foreach (char ch in text) if (!char.IsWhiteSpace(ch)) letters++;
            int k = 0;
            foreach (char ch in text)
            {
                if (char.IsWhiteSpace(ch)) { sb.Append(ch); continue; }
                Color c = Color.Lerp(FusionFx.Spectrum(k * (5f / 7f) / Mathf.Max(1, letters - 1)), Color.white, 0.25f);
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(c)).Append('>').Append(ch).Append("</color>");
                k++;
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ 5. récompense

        IEnumerator Reward()
        {
            Enter(Step.Reward);
            if (!AudioManager.Muted) AudioManager.PlayMusic(ProceduralAudio.VictoryMusic(), false);   // la musique de victoire conclut
            StartCoroutine(Spirits());
            string victory = creature && creature.Has("magic_spin") ? "magic_spin" : "jump";
            float spinLength = creature ? Mathf.Min(creature.Length(victory), 2.6f) : 0f;
            if (creature) { creature.Play(victory, 0.25f, "idle"); creature.Look(0f); }
            var wave = fx.Halo("Onde_Couleurs", 1f, 0f, 0f);
            wave.transform.SetPositionAndRotation(MeetPoint + Vector3.up * 0.05f, Quaternion.Euler(90f, 0f, 0f));
            FusionFx.SetHaloShape(wave, 1f, 0f, 0f, 0.3f);
            wave.sharedMaterial.SetFloat("_Bands", 2f);
            for (int id = 0; id < 4; id++) FxFactory.Burst(FxKind.Confetti, MeetPoint + Vector3.up * 1.6f, family[id], 1.1f);
            Vector3 headPoint = MeetPoint + Vector3.up * (creature ? creature.Height * 0.8f : 1.2f);
            for (int k = 0; k < 6; k++) gauge.ReceiveFrom(headPoint, 0.15f + k * 0.09f, k / 6f);
            bool rewarded = false, barsOff = false;
            for (float t = 0f; t < rewardTime; t += Time.deltaTime)
            {
                if (creature && t > spinLength) creature.Look(SS(spinLength, spinLength + 0.6f, t));
                float k = Mathf.Clamp01(t / 1.8f);
                wave.transform.localScale = Vector3.one * Mathf.Lerp(2f, 18f, 1f - (1f - k) * (1f - k));
                FusionFx.SetHalo(wave, 1.4f * (1f - k), 0.42f, 0.05f);
                if (!rewarded && t >= 1.7f) { rewarded = true; gauge.Reward(); }
                if (!barsOff && bossTime <= 0f && t >= rewardTime - 0.9f) { barsOff = true; overlay.ShowBars(false); }
                glowLight.intensity = Mathf.Lerp(1.6f, 0.9f, SS(0f, rewardTime, t));
                glowLight.color = FusionFx.Spectrum(0.1f + t * 0.08f);
                yield return null;
            }
            Destroy(wave.gameObject);
        }

        // ------------------------------------------------------------------ 6. Venon

        readonly Dictionary<Light, float> dimmed = new Dictionary<Light, float>();
        Color ambientWas;
        bool ambientTouched;

        /// <summary>
        /// Annonce du boss final. Ni modèle ni combat ici : une ombre, deux yeux et un grondement, derrière la clairière, face au
        /// caméléon arc-en-ciel. La lumière revient à la fin (écran de victoire lisible).
        /// </summary>
        IEnumerator Boss()
        {
            Enter(Step.Boss);
            Vector3 lair = MeetPoint - forward * LairBack + Vector3.up * 4.6f;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l != glowLight) dimmed[l] = l.intensity;
            ambientWas = RenderSettings.ambientLight;
            ambientTouched = true;
            var shade = fx.Shadow("Ombre_Venon");
            shade.transform.position = MeetPoint + Vector3.up * 0.07f;
            // sa masse : une nuée d'ombre qui se dresse derrière la source et mange le ciel ; les yeux s'y ouvrent
            var mass = fx.Shadow("Masse_Venon");
            mass.transform.rotation = Quaternion.LookRotation(-forward);
            var eyes = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                eyes[i] = fx.Glow("Oeil_Venon_" + i, PrimitiveType.Sphere, VenonEye, 1.6f, 2.5f, 3f);
                eyes[i].transform.position = lair + forward * 0.6f + right * (i == 0 ? -1.5f : 1.5f);
                eyes[i].transform.rotation = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, i == 0 ? -18f : 18f);
                eyes[i].transform.localScale = Vector3.zero;
            }
            AudioManager.Play(Sfx.Rumble, lair);
            bool opened = false, roared = false, barsOff = false;
            float calm = bossTime - 1f;
            for (float t = 0f; t < bossTime; t += Time.deltaTime)
            {
                float dark = SS(0f, 1.6f, t) * (1f - SS(calm, bossTime, t));
                foreach (var kv in dimmed) if (kv.Key) kv.Key.intensity = kv.Value * Mathf.Lerp(1f, 0.22f, dark);
                RenderSettings.ambientLight = Color.Lerp(ambientWas, VenonNight, dark * 0.8f);
                shade.transform.localScale = Vector3.one * Mathf.Lerp(1f, 16f, SS(0.2f, 2.6f, t));
                shade.sharedMaterial.color = new Color(0.02f, 0.03f, 0.02f, 0.6f * dark);
                float rise = SS(0.3f, 2.4f, t);
                mass.transform.position = lair + Vector3.up * Mathf.Lerp(-9f, 0.5f, rise) + right * Mathf.Sin(t * 0.9f) * 0.4f;
                mass.transform.localScale = new Vector3(72f, Mathf.Lerp(16f, 38f, rise), 1f) * (1f + 0.02f * Mathf.Sin(t * 2.3f));
                mass.sharedMaterial.color = new Color(0.015f, 0.03f, 0.025f, 0.97f * Mathf.Clamp01(dark * 1.4f));
                if (!opened && t >= 1.7f)
                {
                    opened = true;
                    AudioManager.Play(Sfx.Alert, lair, 0.8f);
                    if (rig) rig.Shake(0.07f, 0.5f);
                    if (creature) { creature.Play("crouch", 0.3f); creature.Look(0f); creature.Face(lair); }
                }
                float open = SS(1.7f, 2.1f, t) * (1f - SS(calm - 0.15f, calm + 0.1f, t));
                float blink = t > 2.9f && t < 3.08f ? 0.1f : 1f;                    // un seul battement de paupières : il nous a vus
                foreach (var e in eyes) e.transform.localScale = new Vector3(1.7f, 0.6f * open * blink, 0.2f) * Mathf.Clamp01(open * 4f);
                if (!roared && t >= 3.2f)
                {
                    roared = true;
                    AudioManager.Play(Sfx.Hiss, lair);
                    AudioManager.Play(Sfx.Rumble, MeetPoint);
                    if (rig) rig.Shake(0.16f, 0.9f);
                    overlay.Say("<color=#A6FF5C>Venon</color> s'est réveillé…", 1.6f);
                    FxFactory.Burst(FxKind.Leaves, MeetPoint + Vector3.up * 2f, new Color(0.35f, 0.45f, 0.2f), 2f);
                    if (creature) creature.Play("magic_nova", 0.2f, "idle");
                }
                glowLight.color = Color.Lerp(FusionFx.Spectrum(0.1f + t * 0.08f), Color.white, 0.3f);
                glowLight.intensity = Mathf.Lerp(0.9f, 2.4f, dark);                  // lui seul éclaire encore la clairière
                if (!barsOff && t >= calm) { barsOff = true; overlay.ShowBars(false); if (creature) creature.Face(MeetPoint + front); }   // il revient vers nous
                yield return null;
            }
            RestoreLight();
            if (creature) creature.Look(1f);
            foreach (var e in eyes) Destroy(e.gameObject);
            Destroy(shade.gameObject);
            Destroy(mass.gameObject);
        }

        const float LairBack = 7.5f;

        static readonly Color VenonEye = new Color(0.62f, 1f, 0.3f), VenonNight = new Color(0.03f, 0.05f, 0.06f);

        void RestoreLight()
        {
            foreach (var kv in dimmed) if (kv.Key) kv.Key.intensity = kv.Value;
            dimmed.Clear();
            if (ambientTouched) RenderSettings.ambientLight = ambientWas;
            ambientTouched = false;
        }

        // ------------------------------------------------------------------ son

        /// <summary>Joue un son de la cinématique ; s'il n'est pas encore calculé, termine le calcul puis le joue au bon endroit.</summary>
        IEnumerator Sound(AudioSource source, bool birthClip)
        {
            float intended = Time.time;
            while (!(birthClip ? FusionAudio.Birth : FusionAudio.Call))
            {
                FusionAudio.Step();
                yield return null;
            }
            var clip = birthClip ? FusionAudio.Birth : FusionAudio.Call;
            float late = Time.time - intended;
            if (AudioManager.Muted || late >= clip.length - 0.1f) yield break;
            source.clip = clip;
            source.volume = AudioManager.MusicVolume;
            source.Play();
            if (late > 0.02f) source.time = late;
        }

        // ------------------------------------------------------------------ caméra

        FusionCamera.Key[] cameraPath;
        bool birthLogged;
        int rewardKey = 6;                                          // plan de la récompense (la créature se tourne à moitié vers lui)
        const float BirthPullBack = 1.3f;
        const float VictoryDistance = 9f, VictoryLookHeight = 0.5f, CrystalZoomDistance = 8f, CrystalZoomFov = 32f;

        FusionCamera.Key[] CameraPath(GroupCamera group)
        {
            Vector3 look0 = group ? group.ShownFocus : cam.transform.position + cam.transform.forward * 20f;
            var k0 = FusionCamera.FromView(0f, cam.transform.position, look0, cam.fieldOfView, forward);
            Vector3 center = FusionPoint;
            foreach (var c in walkers) center += c.Feet;
            center /= walkers.Count + 1;
            float spread = Vector3.Distance(Flat2(heart), Flat2(center)) + 1.5f;
            foreach (var c in walkers) spread = Mathf.Max(spread, Vector3.Distance(Flat2(c.Feet), Flat2(center)) + 1.2f);
            float t1 = successTime, t2 = t1 + callTime, t3 = t2 + fusionTime, t4 = t3 + birthTime, t5 = t4 + rewardTime;
            float h = creature ? creature.height / 2f : 1f;                    // plans réglés pour 2 m : ils reculent avec sa taille
            FusionCamera.Key[] Path(float s) => new[]
            {
                k0,
                new FusionCamera.Key(t1, 16f * s, 28f, Fit(spread, 40f), center + Vector3.up * 0.6f, 40f),
                new FusionCamera.Key(t2, -8f * s, 18f, Mathf.Max(7f, Fit(meetRadius + 1.2f, 38f)), FusionPoint + Vector3.up * 1.1f, 38f),
                // zoom sur le cristal et la fusion au-dessus de lui (champ resserré), puis orbite lente jusqu'à la récompense
                new FusionCamera.Key(t3, -14f * s, 6f, CrystalZoomDistance, Vector3.Lerp(CrystalCenter, FusionCore, 0.6f), CrystalZoomFov),
                // naissance : la caméra recule et cadre le caméléon devant le cristal illuminé
                new FusionCamera.Key(t3 + BirthPullBack, -18f * s, 10f, 7f * h, Vector3.Lerp(MeetPoint, FusionPoint, 0.3f) + Vector3.up * 1.2f * h, 40f),
                new FusionCamera.Key(t4, -26f * s, 8f, 5.2f * h, MeetPoint + Vector3.up * 0.95f * h, 38f),
                new FusionCamera.Key(t5, -34f * s, 6f, 4.5f * h, MeetPoint + Vector3.up * 1.05f * h, 44f),
                // Venon : recul jusqu'à voir le nouveau-né face à l'ombre, les yeux au-dessus de lui
                new FusionCamera.Key(t5 + Mathf.Min(1.8f, bossTime * 0.4f), -20f * s, 6f, 9f, MeetPoint + Vector3.up * 2.4f, 46f),
                new FusionCamera.Key(t5 + Mathf.Max(2f, bossTime - 1f), -12f * s, 5f, 9.5f, MeetPoint + Vector3.up * 2.7f, 46f),
                // écran de victoire : plus loin, caméléon dans la bande libre entre le titre (en haut) et le bilan (en bas)
                new FusionCamera.Key(t5 + bossTime + 2.5f, -44f * s, 9f, VictoryDistance * h, MeetPoint + Vector3.up * VictoryLookHeight * h * 1.15f, 44f),
                new FusionCamera.Key(t5 + bossTime + 20f, -62f * s, 11f, VictoryDistance * h, MeetPoint + Vector3.up * VictoryLookHeight * h * 1.15f, 44f),
            };
            // côté de l'orbite : celui où le décor cache le moins la scène ; caméra jamais sous le sol
            var plus = Path(1f);
            var minus = Path(-1f);
            var keys = Blocked(plus) <= Blocked(minus) ? plus : minus;
            for (int i = 1; i < keys.Length; i++) keys[i] = AboveGround(keys[i]);
            // plans serrés sur le point de rencontre : la caméra tourne autour jusqu'à voir les pattes, le corps et la tête sans
            // obstacle (socle, rocher), du même côté que le plan précédent pour que l'orbite ne fasse pas d'aller-retour
            float side = keys == plus ? -1f : 1f;                      // sens de l'orbite : les angles décroissent (côté plus) ou croissent
            for (int i = 4; i < keys.Length; i++)
            {
                keys[i] = Clear(keys[i], side);
                if (Mathf.Abs(keys[i].azimuth) > 4f) side = Mathf.Sign(keys[i].azimuth);
            }
            var line = new System.Text.StringBuilder("FUSION camera");
            for (int i = 1; i < keys.Length; i++)
                line.Append($" | t={keys[i].time:0.0} az={keys[i].azimuth:0} el={keys[i].elevation:0} d={keys[i].distance:0.0}{(i >= 4 && Hides(keys[i]) ? " MASQUÉ " + HiddenBy(keys[i]) : "")}");
            Debug.Log(line.ToString());
            return keys;
        }

        const float ClearStep = 6f;
        const int ClearSteps = 12;

        /// <summary>
        /// Plan dégagé le plus proche de celui voulu : d'abord tourner autour (pas de 6°, du côté de l'orbite de préférence), puis
        /// monter un peu la caméra, puis la reculer. Si rien n'est dégagé, le plan voulu est gardé.
        /// </summary>
        FusionCamera.Key Clear(FusionCamera.Key k, float side)
        {
            if (!Hides(k)) return k;
            var best = k;
            float bestCost = float.MaxValue;
            for (int step = 0; step <= ClearSteps; step++)
                foreach (float dir in step == 0 ? new[] { 0f } : new[] { side, -side })
                    for (int rise = 0; rise <= 2; rise++)
                        for (int back = 0; back <= 1; back++)
                        {
                            float cost = step * (dir == side ? 1f : 1.3f) + rise * 1.6f + back * 1.8f;
                            if (cost >= bestCost) continue;
                            var c = k;
                            c.azimuth = k.azimuth + dir * step * ClearStep;
                            c.elevation = k.elevation + rise * 6f;
                            c.distance = k.distance * (back == 0 ? 1f : 1.25f);
                            c = AboveGround(c);
                            if (Hides(c)) continue;
                            best = c;
                            bestCost = cost;
                        }
            return best;
        }

        string HiddenBy(FusionCamera.Key k)
        {
            int mask = Layers.SolidMask | (Layers.Occluder >= 0 ? 1 << Layers.Occluder : 0);
            Vector3 p = FusionCamera.Position(k, forward);
            foreach (var r in Screens())
                if (r.bounds.SqrDistance(p) < CameraClearance * CameraClearance) return "proche " + r.name;   // un menhir collé à l'objectif
            Vector3 across = Vector3.Cross(Vector3.up, Flat2(MeetPoint - p)).normalized * 0.6f;    // largeur du caméléon
            foreach (float h in new[] { 0.3f, 1f, 1.8f })
            foreach (float side in new[] { 0f, -1f, 1f })
            {
                Vector3 target = MeetPoint + Vector3.up * h + across * side, d = target - p;
                if (Physics.Linecast(p, target, out var hit, mask, QueryTriggerInteraction.Ignore)) return hit.collider.name;
                var ray = new Ray(p, d.normalized);
                foreach (var r in Screens())
                    if (r.bounds.IntersectRay(ray, out float at) && at < d.magnitude - 0.4f && !r.bounds.Contains(target)) return r.name;
            }
            return "";
        }

        /// <summary>
        /// Le décor cache-t-il les pattes, le corps ou la tête de ce qui se trouve au point de rencontre ? Collisions, et formes
        /// visibles des décors proches (une collision est souvent plus petite que ce qu'on voit, comme le socle du cœur).
        /// </summary>
        bool Hides(FusionCamera.Key k) => HiddenBy(k).Length > 0;

        List<Renderer> screens;

        /// <summary>Décors proches assez hauts pour masquer un caméléon (socles, rochers, menhirs ; pas l'herbe ni les fleurs).</summary>
        List<Renderer> Screens()
        {
            if (screens != null) return screens;
            screens = new List<Renderer>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.gameObject.layer == Layers.Character || r.transform.IsChildOf(transform)) continue;
                var b = r.bounds;
                if (b.size.y < MinScreenHeight || b.size.magnitude > MaxScreenSize || b.max.y < MeetPoint.y + 0.25f) continue;
                if (Flat2(b.center - MeetPoint).magnitude > ScreenRange) continue;
                screens.Add(r);
            }
            return screens;
        }

        const float MinScreenHeight = 0.75f, MaxScreenSize = 9f, ScreenRange = 10f, CameraClearance = 1f;

        static Vector3 Flat2(Vector3 v) => new Vector3(v.x, 0f, v.z);

        float Fit(float radius, float fov)
        {
            float aspect = cam ? cam.aspect : 16f / 9f;
            float half = fov * 0.5f * Mathf.Deg2Rad;
            float hHalf = Mathf.Atan(Mathf.Tan(half) * aspect);
            return radius / Mathf.Sin(Mathf.Min(half, hHalf)) * 1.05f;
        }

        int Blocked(FusionCamera.Key[] keys)
        {
            int n = 0;
            int mask = Layers.SolidMask | (Layers.Occluder >= 0 ? 1 << Layers.Occluder : 0);
            for (int i = 1; i < keys.Length; i++)
            {
                Vector3 p = FusionCamera.Position(keys[i], forward);
                if (Physics.Linecast(keys[i].look, p, mask, QueryTriggerInteraction.Ignore)) n++;
            }
            return n;
        }

        FusionCamera.Key AboveGround(FusionCamera.Key k)
        {
            Vector3 p = FusionCamera.Position(k, forward);
            if (!Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var hit, 10f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return k;
            float minY = hit.point.y + 0.7f;
            if (p.y >= minY) return k;
            k.elevation = Mathf.Asin(Mathf.Clamp((minY - k.look.y) / k.distance, -1f, 1f)) * Mathf.Rad2Deg;
            return k;
        }
    }
}
