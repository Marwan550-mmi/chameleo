using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Prédateur plongeant (rapace de la map 4, « chose qui vit dans le noir » de la map 3) : il tourne au-dessus de la zone puis
    /// plonge sur un caméléon à découvert. Son ombre
    /// marque la cible juste avant le piqué (dès l'alerte si Caléa a utilisé sa Vigilance). Sont épargnés : les caméléons camouflés sous un abri, ceux qui s'écartent de l'ombre
    /// et ceux protégés par le bouclier de Caléon.
    /// Menace lisible (map 1, retour de la professeure, décembre 2026 : « très peu visible, très facile à éviter ») : il tourne bas
    /// au-dessus de l'équipe, dans le cadre ; pendant l'alerte il se place au-dessus de sa proie et la suit, prend la couleur de
    /// Caléon (c'est son dôme qui protège) et marque au sol le cercle d'impact ; la cible n'est verrouillée qu'au dernier moment.
    /// </summary>
    public class DivingPredator : MonoBehaviour, IDanger
    {
        public Transform body;
        public Transform defaultImpact;
        public Vector3 areaCenter;
        public float areaRadius = 15f, impactRadius = 2.3f, shelterRadius = 2.6f;
        public Transform[] shelters = new Transform[0];
        public float period = 8f, warning = 1.8f, diveTime = 0.7f, phase = 3f, orbitRadius = 7f;
        public string dangerName = "Rapace", warningText = "Le rapace plonge !";
        [Tooltip("Facultatif : il ne chasse que jusqu'à la fin de ce palier, puis tourne au-dessus de son perchoir sans plonger " +
                 "(l'équipe qui attend au palier suivant n'est plus visée). Vide : il chasse toujours.")]
        public PuzzleZone activeDuring;

        [Header("Menace lisible (désactivée par défaut)")]
        [Tooltip("Pendant l'alerte, la cible suit la proie ; verrouillée lockBefore s avant le piqué : s'écarter tôt ne suffit plus")]
        public bool homing;
        public float lockBefore = 0.45f, homingSpeed = 4.6f;
        [Tooltip("Hors piqué, il tourne bas au-dessus de l'équipe (toujours dans le cadre) plutôt qu'autour de son perchoir")]
        public bool followTeam;
        public float hoverHeight = 4.2f;
        [Tooltip("Couleur de la menace (alpha 0 : aucune) : corps, lueur, traînée et cercle d'impact pendant l'alerte et le piqué")]
        public Color threatColor = Color.clear;
        [Tooltip("Le corps garde ses couleurs pendant l'alerte (larve blanche de la map 1) : seuls la lueur, la traînée et le cercle prennent la couleur de la menace")]
        public bool keepBodyColors;

        /// <summary>Il chasse encore (pas de palier associé, ou palier pas encore réussi).</summary>
        public bool Hunting => !activeDuring || !activeDuring.IsComplete;

        /// <summary>Hors de son territoire : au-delà de la sortie de son palier (ceux qui l'ont franchie sont à l'abri).</summary>
        bool OutOfReach(ChameleonCharacter c) => activeDuring && activeDuring.IsPastExit(c);
        const float LateShadow = 0.9f;
        float revealedUntil;
        Vector3 target, perch;
        int chosenCycle = -1, struckCycle = -1;
        Transform shadow, ring;
        Material ringMaterial;
        Renderer[] bodyRenderers = new Renderer[0];
        Color[] bodyColors = new Color[0];                                  // couleur d'origine du corps (repos)
        Light glowLight;
        Color lightRest;
        float lightIntensityRest, threat;
        Vector3 hoverCenter, diveFrom;
        ChameleonCharacter prey;
        bool Readable => threatColor.a > 0f;
        public int Dives { get; private set; }
        public int Hits { get; private set; }

        float Cycle => Mathf.Repeat(Time.time + phase, period);
        int CycleIndex => Mathf.FloorToInt((Time.time + phase) / period);
        public bool IsDiving => Cycle >= period - diveTime;
        public bool IsWarning => !IsDiving && Cycle >= period - diveTime - warning;
        public float TimeToDive => IsDiving ? 0f : period - diveTime - Cycle;
        public Vector3 Target => target;

        public Vector3 DangerPosition => IsWarning || IsDiving ? target : areaCenter;
        public bool IsDangerActive => isActiveAndEnabled && Hunting;
        public string DangerLabel => dangerName;

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        void Start()
        {
            perch = body ? body.position : transform.position;
            target = defaultImpact ? defaultImpact.position : areaCenter;
            var s = new GameObject("Ombre_Rapace", typeof(MeshFilter), typeof(MeshRenderer));
            s.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Disc(1f, 32);
            s.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Unlit(new Color(0.05f, 0.02f, 0.08f, 0.55f));
            shadow = s.transform;
            shadow.gameObject.SetActive(false);
            hoverCenter = perch;
            if (!Readable) return;
            var r = new GameObject("Cercle_Impact", typeof(MeshFilter), typeof(MeshRenderer));
            r.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.86f, 1f, 48);
            ringMaterial = new Material(MaterialLibrary.Unlit(threatColor));
            MaterialLibrary.MakeTransparent(ringMaterial, true);
            r.GetComponent<MeshRenderer>().sharedMaterial = ringMaterial;
            ring = r.transform;
            ring.gameObject.SetActive(false);
            if (!body) return;
            bodyRenderers = body.GetComponentsInChildren<Renderer>();
            bodyColors = new Color[bodyRenderers.Length];
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                var m = bodyRenderers[i].sharedMaterial;
                bodyColors[i] = m && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            }
            glowLight = body.GetComponentInChildren<Light>();
            if (glowLight) { lightRest = glowLight.color; lightIntensityRest = glowLight.intensity; }
            var trail = body.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.45f;
            trail.widthMultiplier = 0.55f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.material = MaterialLibrary.VertexColor(false);           // l'Unlit d'URP ignore les couleurs des sommets : la traînée restait blanche (Chrome, 17/12)
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(threatColor, 0f), new GradientColorKey(threatColor, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (ring) Destroy(ring.gameObject);
            if (ringMaterial) Destroy(ringMaterial);
            if (shadow) Destroy(shadow.gameObject);
        }

        /// <summary>Centre de l'équipe encore visée (au sol, dans son territoire), ou faux si personne.</summary>
        bool TeamCenter(out Vector3 center)
        {
            center = Vector3.zero;
            int n = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || OutOfReach(c) || Flat(c.Feet - areaCenter) > areaRadius + 4f) continue;
                center += c.Feet;
                n++;
            }
            if (n == 0) return false;
            center /= n;
            return true;
        }

        /// <summary>Lueur de menace : corps, lumière et traînée à sa couleur ; 0 au repos, 1 au piqué.</summary>
        void Paint(float k)
        {
            threat = Mathf.MoveTowards(threat, k, Time.deltaTime * 4f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 12f);
            // corps blanc + lueur verte = blanc dans Chrome (17/12) : le corps lui-même vire au vert foncé, la lueur l'éclaire en vert
            for (int i = 0; !keepBodyColors && i < bodyRenderers.Length; i++)
            {
                var r = bodyRenderers[i];
                if (!r) continue;
                var tint = Color.Lerp(bodyColors[i], threatColor * 0.55f, threat);
                tint.a = bodyColors[i].a;                                       // seule la teinte change, jamais la transparence
                MaterialLibrary.SetColor(r, tint);
                MaterialLibrary.SetEmission(r, threatColor * (threat * 1.6f * pulse));
            }
            if (glowLight)
            {
                glowLight.color = Color.Lerp(lightRest, threatColor, threat);
                glowLight.intensity = Mathf.Lerp(lightIntensityRest, lightIntensityRest * 3f, threat);
            }
        }

        /// <summary>
        /// Caché : camouflé sous un abri. Map 1 (décembre 2026) : un abri peut être un buisson de camouflage — le buisson de sa couleur
        /// cache son caméléon sans rien faire, un buisson vert cache qui s'y camoufle (<see cref="Level01.CamouflageBush"/>).
        /// </summary>
        public bool IsHidden(ChameleonCharacter c)
        {
            foreach (var s in shelters)
            {
                if (!s) continue;
                var bush = s.GetComponent<Level01.CamouflageBush>();
                if (bush ? bush.Hides(c) : c.IsCamouflaged && Flat(c.Feet - s.position) <= shelterRadius) return true;
            }
            return false;
        }

        /// <summary>Cet abri peut cacher ce caméléon (un buisson de couleur ne cache que le sien).</summary>
        public bool CanShelter(ChameleonCharacter c, Transform shelter)
        {
            var bush = shelter ? shelter.GetComponent<Level01.CamouflageBush>() : null;
            return shelter && (!bush || bush.Accepts(c));
        }

        /// <summary>Il faut se camoufler pour être caché sous cet abri (tous, sauf dans le buisson de sa couleur).</summary>
        public bool NeedsCamouflage(Transform shelter)
        {
            var bush = shelter ? shelter.GetComponent<Level01.CamouflageBush>() : null;
            return !bush || bush.NeedsCamouflage;
        }

        /// <summary>Caméléon que l'esprit suit pendant l'alerte (tests).</summary>
        public ChameleonCharacter Prey => prey;

        void Update()
        {
            int cycle = CycleIndex;
            if (!Hunting || (!IsWarning && !IsDiving))
            {
                Vector3 wanted = perch;
                if (followTeam && Hunting && TeamCenter(out var team)) wanted = team + Vector3.up * hoverHeight;
                hoverCenter = Vector3.Lerp(hoverCenter, wanted, Time.deltaTime * 1.5f);
                float a = Time.time * 0.6f;
                if (body) body.position = hoverCenter + new Vector3(Mathf.Cos(a), 0.15f * Mathf.Sin(a * 2f), Mathf.Sin(a)) * orbitRadius;
                if (body) body.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                shadow.gameObject.SetActive(false);
                if (ring) ring.gameObject.SetActive(false);
                if (Readable) Paint(0f);
                return;
            }
            if (chosenCycle != cycle) { chosenCycle = cycle; ChooseTarget(); }
            if (homing && !IsDiving && TimeToDive > lockBefore && prey && !prey.IsRespawning && !IsHidden(prey) && !OutOfReach(prey))
                target = Vector3.MoveTowards(target, prey.Feet, homingSpeed * Time.deltaTime);   // il suit sa proie jusqu'au verrouillage
            if (Readable && !IsDiving && body)                                                  // il se place au-dessus d'elle : on voit qui il vise
            {
                body.position = Vector3.Lerp(body.position, target + Vector3.up * hoverHeight, Time.deltaTime * 3f);
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(target - body.position), Time.deltaTime * 6f);
                diveFrom = body.position;
            }
            // son ombre ne trahit la cible qu'au dernier moment ; la Vigilance de Caléa la montre dès le début de l'alerte
            // (menace lisible : l'ombre et le cercle d'impact sont là pendant toute l'alerte)
            shadow.gameObject.SetActive(Readable || IsDiving || TimeToDive < LateShadow || Time.time < revealedUntil);
            shadow.position = target + Vector3.up * 0.08f;
            float urgency = IsDiving ? 1f : 1f - TimeToDive / warning;
            shadow.localScale = Vector3.one * Mathf.Lerp(impactRadius * 0.4f, impactRadius, urgency);
            if (ring)
            {
                bool locked = IsDiving || TimeToDive <= lockBefore;
                ring.gameObject.SetActive(true);
                ring.position = target + Vector3.up * 0.1f;
                ring.localScale = Vector3.one * impactRadius;
                float blink = locked ? 1f : 0.55f + 0.45f * Mathf.Sin(Time.time * Mathf.Lerp(6f, 16f, urgency));
                ringMaterial.color = new Color(threatColor.r, threatColor.g, threatColor.b, Mathf.Lerp(0.35f, 0.9f, urgency) * blink);
                Paint(IsDiving ? 1f : 0.45f + 0.45f * urgency);
            }
            if (!IsDiving) return;
            float k = (Cycle - (period - diveTime)) / diveTime;
            Vector3 from = Readable ? diveFrom : perch;
            if (body)
            {
                body.position = Vector3.Lerp(from, target + Vector3.up * 0.6f, Mathf.Sin(k * Mathf.PI * 0.5f));
                body.rotation = Quaternion.LookRotation(target - from);
            }
            if (k > 0.85f && struckCycle != cycle) { struckCycle = cycle; Strike(); }
        }

        void ChooseTarget()
        {
            ChameleonCharacter best = null;
            float bestD = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsRespawning || IsHidden(c) || OutOfReach(c) || Mathf.Abs(c.Feet.y - areaCenter.y) > 4f) continue;
                float d = Flat(c.Feet - areaCenter);
                if (d > areaRadius) continue;
                if (d < bestD) { bestD = d; best = c; }
            }
            prey = best;
            target = best ? best.Feet : (defaultImpact ? defaultImpact.position : areaCenter);
            AudioManager.Play(Sfx.Alert, target, 0.7f);
        }

        void Strike()
        {
            Dives++;
            FxFactory.Burst(FxKind.Dust, target, new Color(0.9f, 0.85f, 0.7f), 1.6f);
            AudioManager.Play(Sfx.Hiss, target);
            foreach (var c in ChameleonCharacter.All.ToArray())
            {
                if (c.IsRespawning || IsHidden(c) || OutOfReach(c) || Flat(c.Feet - target) > impactRadius || Mathf.Abs(c.Feet.y - target.y) > 2f) continue;
                Hits++;
                c.ReceiveHit(new HitInfo { origin = target, source = "rapace", sendToCheckpoint = true });
            }
        }

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            revealedUntil = Time.time + duration;
            WorldBubble.ShowAlert(shadow.gameObject.activeSelf ? shadow : transform, duration, 1.4f);
            told = WorldBubble.Say(by, toldText = DiveText(), duration);
        }

        WorldBubble told;
        string toldText;

        string DiveText() => IsDiving || TimeToDive < 0.5f ? "Il plonge !" : $"Il plonge dans {Mathf.Max(1, Mathf.RoundToInt(TimeToDive))} s";

        /// <summary>La bulle de Caléa décompte pour de vrai : elle annonçait encore « 3 s » pendant le plongeon. Elle s'arrête à
        /// « Il plonge ! », ou si une autre phrase a pris sa place.</summary>
        void LateUpdate()
        {
            if (!told) return;
            if (!Hunting || told.Message != toldText || toldText == "Il plonge !") { told = null; return; }
            told.Reword(toldText = DiveText());
        }

        public bool Threatens(Vector3 position, float horizon) =>
            Hunting && (IsWarning || IsDiving || TimeToDive < horizon) && Flat(position - target) < impactRadius + 0.6f;

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
