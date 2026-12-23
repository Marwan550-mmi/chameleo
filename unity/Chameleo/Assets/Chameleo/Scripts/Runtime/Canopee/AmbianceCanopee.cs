using System;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Lumière et brume de chaque lieu de la map 4 : matin doré du ruisseau, nuit bleue du jardin, ambre du défilé, cœur de l'arbre, puis
    /// soleil de la Couronne. On passe de l'une à l'autre sans coupure ; dans le tronc, la lumière revient à mesure que le lotus monte.
    /// Le combat ajoute l'orage de Venon et sa brume ; la fin, l'aube.
    /// </summary>
    public class AmbianceCanopee : MonoBehaviour
    {
        [Serializable]
        public struct Ton
        {
            public Color fog, sky, equator, ground, sun;
            public float density, power;

            public static Ton Mix(Ton a, Ton b, float k) => new Ton
            {
                fog = Color.Lerp(a.fog, b.fog, k), sky = Color.Lerp(a.sky, b.sky, k), equator = Color.Lerp(a.equator, b.equator, k),
                ground = Color.Lerp(a.ground, b.ground, k), sun = Color.Lerp(a.sun, b.sun, k),
                density = Mathf.Lerp(a.density, b.density, k), power = Mathf.Lerp(a.power, b.power, k),
            };
        }

        const float Rate = 1.1f, StormRate = 0.9f, DawnRate = 0.35f, CanopyBreak = 0.6f, MistDensity = 0.013f;

        [Tooltip("Un ton par palier")] public Ton[] places = Array.Empty<Ton>();
        public Ton storm, dawn;
        public Light sun;
        public Palier4Ascension lift;

        public static AmbianceCanopee Main { get; private set; }
        public float Storm { get; set; }
        public float Mist { get; set; }
        public float Dawn { get; set; }
        float stormK, mistK, dawnK;
        Ton now;
        Camera view;

        void Awake() => Main = this;

        void Start()
        {
            if (places.Length == 0) return;
            now = Wanted();
            Apply(now);
        }

        void OnDestroy()
        {
            if (Main == this) Main = null;
        }

        /// <summary>Applique d'emblée le ton d'un lieu (captures de l'éditeur).</summary>
        public void Preview(int place) => Apply(places[place]);

        Ton Wanted()
        {
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            int i = zone ? Mathf.Clamp(zone.index - 1, 0, places.Length - 1) : 0;
            if (!lift || zone != lift || i + 1 >= places.Length) return places[i];
            float up = Mathf.InverseLerp(lift.baseY, lift.topY, lift.Height);
            return Ton.Mix(places[i], places[i + 1], Mathf.InverseLerp(CanopyBreak, 1f, up));
        }

        void Update()
        {
            if (places.Length == 0) return;
            float dt = Time.deltaTime;
            now = Ton.Mix(now, Wanted(), 1f - Mathf.Exp(-Rate * dt));
            stormK = Mathf.MoveTowards(stormK, Storm, dt * StormRate);
            mistK = Mathf.MoveTowards(mistK, Mist, dt * StormRate);
            dawnK = Mathf.MoveTowards(dawnK, Dawn, dt * DawnRate);
            var t = Ton.Mix(Ton.Mix(now, storm, Cue.Smooth(stormK)), dawn, Cue.Smooth(dawnK));
            t.density += MistDensity * mistK;
            Apply(t);
        }

        void Apply(Ton t)
        {
            RenderSettings.fogColor = t.fog;
            RenderSettings.fogDensity = t.density;
            RenderSettings.ambientSkyColor = t.sky;
            RenderSettings.ambientEquatorColor = t.equator;
            RenderSettings.ambientGroundColor = t.ground;
            if (sun) { sun.color = t.sun; sun.intensity = t.power; }
            if (!view) view = Camera.main;
            if (view) view.backgroundColor = t.fog;
        }
    }
}
