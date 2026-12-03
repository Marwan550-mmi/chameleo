using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Décor vivant (décembre 2026), un composant par scène : les buissons, fougères, roseaux et plantes ploient au passage d'un
    /// caméléon (ressort amorti, quelques feuilles qui volettent), les cristaux s'illuminent quand on s'en approche. Peu coûteux : une
    /// distance par élément et par caméléon, au plus quelques dizaines d'éléments en mouvement à la fois.
    /// La végétation concernée n'est pas fusionnée en lots statiques à la construction (Niveau02Builder.FinishEnvironment).
    /// </summary>
    public class LivingDecor : MonoBehaviour
    {
        static readonly string[] Plants = { "Buisson", "Fougere", "Fougère", "Roseaux", "Plante", "Touffe" };
        const float Stiffness = 38f, Damping = 5.5f, MaxTilt = 16f, CrystalReach = 3.2f;

        class Sway
        {
            public Transform t;
            public Quaternion rest;
            public Vector3 restScale, tilt, velocity;
            public float radius, nextLeaves;
            public bool moving;
        }

        class Glow
        {
            public Renderer r;
            public Color baseEmission;
            public float level;
        }

        readonly List<Sway> plants = new List<Sway>();
        readonly List<Glow> crystals = new List<Glow>();
        MaterialPropertyBlock block;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        /// <summary>Végétation qui ploie : à exclure des lots statiques à la construction.</summary>
        public static bool IsReactivePlant(string name)
        {
            foreach (var p in Plants) if (name.Contains(p)) return true;
            return false;
        }

        void Start()
        {
            block = new MaterialPropertyBlock();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.GetComponentInParent<ChameleonCharacter>() || r.isPartOfStaticBatch) continue;
                var b = r.bounds;
                float wide = Mathf.Max(b.size.x, b.size.z);
                if (IsReactivePlant(r.name) && wide < 4f && b.size.y < 4f)
                    plants.Add(new Sway { t = r.transform, rest = r.transform.localRotation, restScale = r.transform.localScale, radius = wide * 0.5f + 0.45f });
                else if (r.name.Contains("Cristal") && r.sharedMaterial && r.sharedMaterial.IsKeywordEnabled("_EMISSION") && wide < 6f)
                    crystals.Add(new Glow { r = r, baseEmission = r.sharedMaterial.GetColor(Emission) });
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var party = ChameleonCharacter.All;
            foreach (var p in plants)
            {
                if (!p.t) continue;
                Vector3 push = Vector3.zero;
                foreach (var c in party)
                {
                    if (!c || c.IsRespawning) continue;
                    Vector3 d = p.t.position - c.Feet;
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist > p.radius || Mathf.Abs(c.Feet.y - p.t.position.y) > 2f) continue;
                    float speed = c.Motor.HorizontalVelocity.magnitude;
                    if (speed < 0.3f) continue;
                    push += (dist > 0.01f ? d / dist : Vector3.forward) * (1f - dist / p.radius) * Mathf.Min(speed / 4f, 1.2f);
                    if (Time.time >= p.nextLeaves && Random.value < 0.35f)
                    {
                        p.nextLeaves = Time.time + 2.5f;
                        FxFactory.Burst(FxKind.Leaves, p.t.position + Vector3.up * 0.6f, new Color(0.45f, 0.75f, 0.35f), 0.45f);
                    }
                }
                if (push == Vector3.zero && !p.moving) continue;
                Vector3 target = new Vector3(push.z, 0f, -push.x) * MaxTilt;          // incliné dans le sens du passage
                p.velocity += ((target - p.tilt) * Stiffness - p.velocity * Damping) * dt;
                p.tilt += p.velocity * dt;
                p.moving = p.tilt.sqrMagnitude > 0.01f || p.velocity.sqrMagnitude > 0.01f || push != Vector3.zero;
                if (!p.moving) { p.t.localRotation = p.rest; p.t.localScale = p.restScale; continue; }
                p.t.localRotation = Quaternion.Euler(p.tilt) * p.rest;
                float squash = Mathf.Clamp01(p.tilt.magnitude / MaxTilt) * 0.08f;
                p.t.localScale = Vector3.Scale(p.restScale, new Vector3(1f + squash, 1f - squash, 1f + squash));
            }
            foreach (var g in crystals)
            {
                if (!g.r) continue;
                float near = 0f;
                foreach (var c in party)
                {
                    if (!c) continue;
                    float d = Vector3.Distance(c.Center, g.r.bounds.center);
                    if (d < CrystalReach) near = Mathf.Max(near, 1f - d / CrystalReach);
                }
                float level = Mathf.MoveTowards(g.level, near, dt * 2.5f);
                if (level == 0f && g.level == 0f) continue;
                g.level = level;
                block.Clear();
                if (level > 0.001f) block.SetColor(Emission, g.baseEmission * (1f + 2.2f * level));
                g.r.SetPropertyBlock(level > 0.001f ? block : null);
            }
        }
    }
}
