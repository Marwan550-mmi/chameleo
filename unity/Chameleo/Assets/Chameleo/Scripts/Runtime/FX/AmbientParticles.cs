using UnityEngine;

namespace Chameleo
{
    /// <summary>Particules d'ambiance qui accompagnent la caméra de groupe : pollen au soleil (map 2), poussière de cristal
    /// scintillante (map 3), feuilles qui tombent dans la lumière du soir (map 4). Discrètes, elles donnent de la profondeur
    /// et de la vie au décor sans gêner la lecture du jeu.</summary>
    public class AmbientParticles : MonoBehaviour
    {
        public enum Preset { Pollen, CrystalDust, Leaves }
        public Preset preset;
        public float distance = 14f;
        ParticleSystem system;
        Transform view;

        void Start()
        {
            view = transform.parent;
            transform.SetParent(null, true);
            system = gameObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = 0.15f;
            main.gravityModifier = preset == Preset.Leaves ? 0.03f : 0f;
            var emission = system.emission;
            emission.rateOverTime = preset == Preset.Leaves ? 7f : 30f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(42f, 16f, 34f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = preset == Preset.Leaves ? 0.8f : 0.35f;
            noise.frequency = 0.25f;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var renderer = GetComponent<ParticleSystemRenderer>();
            switch (preset)
            {
                case Preset.Pollen:
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.7f, 0.7f), new Color(0.85f, 1f, 0.75f, 0.55f));
                    renderer.sharedMaterial = MaterialLibrary.Particle(true);
                    break;
                case Preset.CrystalDust:
                    main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.85f, 1f, 0.9f), new Color(0.85f, 0.6f, 1f, 0.9f));
                    renderer.sharedMaterial = MaterialLibrary.Particle(true);
                    var flicker = system.sizeOverLifetime;
                    flicker.enabled = true;
                    flicker.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1f));
                    break;
                default:
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.25f, 0.9f), new Color(0.55f, 0.75f, 0.25f, 0.9f));
                    main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    renderer.sharedMaterial = MaterialLibrary.Particle(false);
                    var spin = system.rotationOverLifetime;
                    spin.enabled = true;
                    spin.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
                    var drift = system.velocityOverLifetime;
                    drift.enabled = true;
                    drift.space = ParticleSystemSimulationSpace.World;
                    drift.x = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                    drift.y = new ParticleSystem.MinMaxCurve(-0.7f, -0.4f);
                    drift.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                    break;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Follow();
            system.Simulate(6f, true, true);
            system.Play();
        }

        void LateUpdate() => Follow();

        void Follow()
        {
            if (!view) return;
            transform.position = view.position + view.forward * distance;
        }
    }
}
