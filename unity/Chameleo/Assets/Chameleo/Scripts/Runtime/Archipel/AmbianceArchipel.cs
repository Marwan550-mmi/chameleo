using System;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Ciel de l'archipel : une lumière par étape, et le grand orage violet qui recule d'un cran à chaque île réveillée, traversé
    /// d'éclairs. La fin le dissipe et lève l'aurore.
    /// </summary>
    public class AmbianceArchipel : MonoBehaviour
    {
        [Serializable]
        public struct Ton
        {
            [Tooltip("Brume et horizon")] public Color fog;
            public Color zenith, sky, equator, ground, sun;
            public float density, power;

            public static Ton Mix(Ton a, Ton b, float k) => new Ton
            {
                fog = Color.Lerp(a.fog, b.fog, k), zenith = Color.Lerp(a.zenith, b.zenith, k), sky = Color.Lerp(a.sky, b.sky, k),
                equator = Color.Lerp(a.equator, b.equator, k), ground = Color.Lerp(a.ground, b.ground, k), sun = Color.Lerp(a.sun, b.sun, k),
                density = Mathf.Lerp(a.density, b.density, k), power = Mathf.Lerp(a.power, b.power, k),
            };
        }

        static readonly int NearId = Shader.PropertyToID("_ArchipelOrage");
        static readonly int ZenithId = Shader.PropertyToID("_ArchipelZenith"), FlashId = Shader.PropertyToID("_ArchipelEclair"), SunId = Shader.PropertyToID("_ArchipelSoleil"), StepsId = Shader.PropertyToID("_ArchipelPas"), DawnId = Shader.PropertyToID("_ArchipelAurore"), CalmId = Shader.PropertyToID("_ArchipelCalme");
        const float Rate = 0.9f, Retreat = 9f, FlashFade = 2.6f, FlashRise = 9f, FlashGap = 1.1f;

        public Ton[] places = Array.Empty<Ton>();
        public Ton dawn;
        public Light sun;
        [Tooltip("Lumière d'appoint vers la caméra : le décor l'ignore, elle détache les caméléons même à contre-jour")] public Light fill;
        [Tooltip("Force de l'appoint à chaque étape")] public float[] fillPower = Array.Empty<float>();
        [Tooltip("Les trois rideaux de nuages de l'orage")] public Transform[] storm = Array.Empty<Transform>();
        [Tooltip("Distance de l'orage (z) à chaque étape")] public float[] stormZ = Array.Empty<float>();

        [Tooltip("Pluie battante sous l'orage (étape 5)")] public ParticleSystem rain;
        public const int RainPlace = 5;

        public static AmbianceArchipel Main { get; private set; }
        public float StormZ { get; private set; }
        /// <summary>0 : orage ; 1 : dissipé, aurore.</summary>
        public float Dawn { get; set; }

        [Tooltip("Là où l'on VOIT le soleil : plus bas que la lumière, posé sur la mer de nuages")] public Vector3 seenSun = new Vector3(-0.42f, 0.085f, 0.9f);
        readonly Vector4[] feet = new Vector4[4];

        float dawnK, flash, flashGoal, flashFree, nextFlash, growl, calm;
        int reached = 1;
        Vector3 flashAt;
        Vector3[] rest;
        Ton now;

        void Awake()
        {
            Main = this;
            rest = Array.ConvertAll(storm, s => s.position);
            StormZ = stormZ.Length > 0 ? stormZ[0] : 120f;
        }

        void Start()
        {
            if (places.Length == 0) return;
            reached = Mathf.Max(reached, Place);
            StormZ = Target;
            calm = (reached - 1) / 6f;
            now = places[Mathf.Clamp(Place - 1, 0, places.Length - 1)];
            Apply(now);
        }

        void OnDestroy()
        {
            if (Main == this) Main = null;
            Shader.SetGlobalVector(FlashId, Vector4.zero);
            Shader.SetGlobalFloat(DawnId, 0f);
        }

        public static int Place => LevelDirector.Current && LevelDirector.Current.CurrentZone ? LevelDirector.Current.CurrentZone.index : 1;
        float Target => stormZ.Length == 0 ? 120f : stormZ[Mathf.Clamp(reached - 1, 0, stormZ.Length - 1)];

        /// <summary>Une île est réveillée : l'orage recule.</summary>
        public void Recede(int place)
        {
            if (place <= reached) return;
            reached = place;
            Flash(1f);
            AudioManager.Play(Sfx.Rumble, new Vector3(0f, 0f, StormZ - 40f), 0.5f);
        }

        /// <summary>Lueur d'éclair dans les nuages : une seule montée douce, jamais deux en moins d'une seconde, aucun clignotement (yeux fragiles).</summary>
        public void Flash(float strength)
        {
            if (Time.time < flashFree) return;
            flashFree = Time.time + FlashGap;
            flashGoal = Mathf.Min(strength, 0.85f);
            flashAt = new Vector3(UnityEngine.Random.Range(-55f, 55f), UnityEngine.Random.Range(-16f, 8f), StormZ + UnityEngine.Random.Range(-4f, 10f));
        }

        /// <summary>Applique d'emblée le ton d'un lieu (captures de l'éditeur).</summary>
        public void Preview(int place)
        {
            place = Mathf.Clamp(place, 1, places.Length);
            for (int i = 0; i < storm.Length; i++) storm[i].position = new Vector3(storm[i].position.x, storm[i].position.y, stormZ[place - 1]);
            Shader.SetGlobalFloat(CalmId, (place - 1) / 6f);
            Shader.SetGlobalFloat(NearId, stormZ[place - 1]);
            Apply(places[place - 1]);
        }

        void Update()
        {
            if (places.Length == 0) return;
            float dt = Time.deltaTime;
            reached = Mathf.Max(reached, Place);
            if (Target - StormZ > 65f)                                                    // reprise directe à une étape lointaine : l'orage y est déjà
            {
                StormZ = Target;
                calm = (reached - 1) / 6f;
                now = places[Mathf.Clamp(Place - 1, 0, places.Length - 1)];
            }
            StormZ = Mathf.MoveTowards(StormZ, Target, dt * Mathf.Max(Retreat, Mathf.Abs(Target - StormZ) * 0.6f));
            dawnK = Mathf.MoveTowards(dawnK, Dawn, dt * 0.22f);
            calm = Mathf.MoveTowards(calm, (reached - 1) / 6f, dt * 0.08f);                // chaque île réveillée éclaircit un peu l'orage
            Shader.SetGlobalFloat(CalmId, calm);
            Shader.SetGlobalFloat(NearId, StormZ);                                          // les lanternes de veille suivent l'orage
            for (int i = 0; i < storm.Length; i++)
            {
                float sway = Mathf.Sin(Time.time * 0.16f + i * 1.9f) * (3f + i);
                // à la fin, les trois rideaux s'ouvrent et s'enfoncent dans la mer de nuages
                float open = Mathf.SmoothStep(0f, 1f, dawnK * 1.25f - 0.1f * i);
                storm[i].position = new Vector3(rest[i].x + sway + (i - 1) * 60f * open, rest[i].y - 52f * open, StormZ + 70f * open);
                bool seen = open < 0.995f;
                if (storm[i].gameObject.activeSelf != seen) storm[i].gameObject.SetActive(seen);
            }
            if (Time.time > nextFlash && dawnK < 0.3f)
            {
                nextFlash = Time.time + UnityEngine.Random.Range(2.5f, 7f);
                Flash(UnityEngine.Random.Range(0.45f, 0.85f));
                growl = Time.time + Mathf.Clamp(StormZ / 90f, 0.7f, 2.6f);                // le tonnerre suit l'éclair, comme pour de vrai
            }
            if (growl > 0f && Time.time > growl)
            {
                growl = 0f;
                AudioManager.Play(Sfx.Rumble, flashAt, Place == RainPlace ? 0.34f : 0.13f);
            }
            if (flash < flashGoal) flash = Mathf.MoveTowards(flash, flashGoal, dt * FlashRise);
            else { flashGoal = 0f; flash = Mathf.MoveTowards(flash, 0f, dt * FlashFade * (0.25f + flash)); }
            Shader.SetGlobalVector(FlashId, new Vector4(flashAt.x, flashAt.y, flashAt.z, flash));
            now = Ton.Mix(now, places[Mathf.Clamp(Place - 1, 0, places.Length - 1)], 1f - Mathf.Exp(-Rate * dt));
            Apply(Ton.Mix(now, dawn, Mathf.SmoothStep(0f, 1f, dawnK)));
        }

        /// <summary>Les herbes s'écartent sous les pas : on donne aux shaders où sont les quatre caméléons.</summary>
        void LateUpdate()
        {
            for (int i = 0; i < 4; i++) feet[i] = new Vector4(0f, -999f, 0f, 0f);
            foreach (var c in ChameleonCharacter.All) if (c && (int)c.Id < 4) feet[(int)c.Id] = c.Feet;
            Shader.SetGlobalVectorArray(StepsId, feet);
            if (!rain) return;
            bool wet = Place == RainPlace && LevelDirector.Current && !(LevelDirector.Current.CurrentZone is Etape5Phares { Open: true });
            if (rain.isEmitting != wet) { if (wet) rain.Play(); else rain.Stop(); }
            if (GroupCamera.Main) rain.transform.position = GroupCamera.Main.Focus + new Vector3(-5f, 13f, 3f);
        }

        void Apply(Ton t)
        {
            Shader.SetGlobalVector(SunId, seenSun.normalized);
            RenderSettings.fogColor = t.fog;
            RenderSettings.fogDensity = t.density;
            RenderSettings.ambientSkyColor = t.sky;
            RenderSettings.ambientEquatorColor = t.equator;
            RenderSettings.ambientGroundColor = t.ground;
            Shader.SetGlobalColor(ZenithId, t.zenith);
            Shader.SetGlobalFloat(DawnId, dawnK);
            if (sun) { sun.color = t.sun; sun.intensity = t.power; }
            if (!fill || fillPower.Length == 0) return;
            float want = Mathf.Lerp(fillPower[Mathf.Clamp(Place - 1, 0, fillPower.Length - 1)], 0.7f, dawnK);
            fill.intensity = Mathf.MoveTowards(fill.intensity, want, Time.deltaTime * 0.8f);
        }
    }
}
