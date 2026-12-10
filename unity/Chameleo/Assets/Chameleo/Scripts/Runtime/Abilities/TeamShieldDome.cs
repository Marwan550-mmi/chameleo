using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Dôme vert du bouclier collectif de Caléon : il se déploie autour de lui, relie par des liens de lumière les caméléons
    /// protégés, ondule à chaque coup encaissé, se fissure (couleur pâle, scintillement) quand il approche de sa limite,
    /// clignote avant de s'éteindre et se dissipe proprement. Purement visuel : les règles sont dans <see cref="ShieldPool"/>.
    /// </summary>
    public class TeamShieldDome : MonoBehaviour
    {
        const float DeployTime = 0.45f, DissipateTime = 0.5f, WarnBefore = 1.2f, BaseAlpha = 0.2f, LinkWidth = 0.07f;
        static readonly Color Cracked = new Color(1f, 0.95f, 0.7f);

        ShieldPool pool;
        Color color;
        Transform shell, rim;
        Material shellMat, rimMat;
        float born, flash, endedAt = -1f, wobble;
        readonly Dictionary<ChameleonCharacter, LineRenderer> links = new Dictionary<ChameleonCharacter, LineRenderer>();

        public static TeamShieldDome Create(ShieldPool pool, Color color)
        {
            var go = new GameObject("Dome_Bouclier_Caleon");
            var dome = go.AddComponent<TeamShieldDome>();
            dome.Init(pool, color);
            return dome;
        }

        void Init(ShieldPool p, Color c)
        {
            pool = p;
            color = c;
            born = Time.time;
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.name = "Coque";
            shell = sphere.transform;
            shell.SetParent(transform, false);
            var r = sphere.GetComponent<Renderer>();
            shellMat = new Material(MaterialLibrary.Transparent(new Color(c.r, c.g, c.b, BaseAlpha), 0.95f));
            r.sharedMaterial = shellMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var ring = new GameObject("Bord_Au_Sol");
            rim = ring.transform;
            rim.SetParent(transform, false);
            rim.localPosition = Vector3.up * 0.05f;
            ring.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.94f, 1f, 72);
            var rr = ring.AddComponent<MeshRenderer>();
            rimMat = new Material(MaterialLibrary.Unlit(new Color(c.r, c.g, c.b, 0.75f)));
            rr.sharedMaterial = rimMat;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            pool.Absorbed += OnAbsorbed;
            pool.Ended += OnEnded;
            Follow();
            FxFactory.Burst(FxKind.Sparkle, pool.Center + Vector3.up * 0.8f, c, 1.4f);   // Caléon rassemble son énergie
        }

        void OnDestroy()
        {
            if (pool == null) return;
            pool.Absorbed -= OnAbsorbed;
            pool.Ended -= OnEnded;
        }

        void OnAbsorbed(Vector3 point)
        {
            flash = 1f;
            wobble = 1f;
            Ripple(point);
            GroupCamera.Shake(0.06f, 0.15f);
        }

        void OnEnded()
        {
            if (endedAt >= 0f) return;
            endedAt = Time.time;
            FxFactory.Burst(FxKind.ShieldPop, pool.Center + Vector3.up * 0.8f, color, 1.6f);
        }

        void Follow()
        {
            if (pool.guardian) transform.position = pool.guardian.Feet;
        }

        void LateUpdate()
        {
            Follow();
            float r = Mathf.Max(0.5f, pool.radius);
            float t = Time.time;
            float grow = Mathf.Clamp01((t - born) / DeployTime);
            float deploy = 1f + 2.2f * Mathf.Pow(grow - 1f, 3f) + 1.2f * Mathf.Pow(grow - 1f, 2f);    // élan puis léger rebond
            float fade = 1f, extra = 0f;
            if (endedAt < 0f && t >= pool.until) OnEnded();
            if (endedAt >= 0f)
            {
                float k = Mathf.Clamp01((t - endedAt) / DissipateTime);
                fade = 1f - k;
                extra = 0.12f * k;
                if (k >= 1f) { Destroy(gameObject); return; }
            }
            wobble = Mathf.MoveTowards(wobble, 0f, Time.deltaTime * 3f);
            float jiggle = 1f + Mathf.Sin(t * 40f) * 0.03f * wobble;
            float s = r * 2f * Mathf.Max(0.05f, deploy) * (1f + extra);
            shell.localScale = new Vector3(s * jiggle, s * 1.25f / jiggle, s * jiggle);
            rim.localScale = Vector3.one * r * Mathf.Max(0.05f, deploy) * (1f + extra);

            float integrity = endedAt >= 0f ? 0f : pool.Integrity;
            float crack = 1f - integrity;                                  // 0 intact → 1 au bord de la rupture
            Color c = Color.Lerp(color, Cracked, crack * 0.75f);
            float flicker = crack > 0.45f ? Mathf.PerlinNoise(t * 9f, 0.3f) * crack * 0.25f : 0f;
            float left = pool.until - t;
            float warn = endedAt < 0f && left < WarnBefore ? (Mathf.Sin(t * 26f) > 0f ? 0.55f : 1f) : 1f;   // va s'éteindre : clignote
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 2.5f);
            float a = (BaseAlpha + 0.35f * flash + 0.05f * Mathf.Sin(t * 3f) - flicker) * fade * warn;
            shellMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, Mathf.Clamp01(a)));
            if (shellMat.HasProperty("_EmissionColor")) shellMat.SetColor("_EmissionColor", c * (0.35f + flash));
            rimMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.75f * fade * warn));
            UpdateLinks(c, fade * warn);
        }

        /// <summary>Liens de lumière entre Caléon et chaque caméléon protégé (légèrement arqués, ils ondulent).</summary>
        void UpdateLinks(Color c, float alpha)
        {
            foreach (var m in pool.members)
                if (m && m != pool.guardian && !links.ContainsKey(m)) links[m] = NewLink();
            var gone = new List<ChameleonCharacter>();
            foreach (var kv in links)
            {
                var m = kv.Key;
                var line = kv.Value;
                bool on = m && pool.members.Contains(m) && pool.guardian && endedAt < 0f;
                if (!on) { gone.Add(m); Destroy(line.gameObject); continue; }
                Vector3 a = pool.guardian.Center + Vector3.up * 0.25f, b = m.Center + Vector3.up * 0.25f;
                for (int i = 0; i < line.positionCount; i++)
                {
                    float k = i / (float)(line.positionCount - 1);
                    Vector3 p = Vector3.Lerp(a, b, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * (0.45f + 0.08f * Mathf.Sin(Time.time * 6f + k * 9f));
                    line.SetPosition(i, p);
                }
                line.startColor = new Color(c.r, c.g, c.b, 0.85f * alpha);
                line.endColor = new Color(c.r, c.g, c.b, 0.45f * alpha);
            }
            foreach (var m in gone) links.Remove(m);
        }

        LineRenderer NewLink()
        {
            var go = new GameObject("Lien_Protection");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 9;
            line.useWorldSpace = true;
            line.widthMultiplier = LinkWidth;
            line.sharedMaterial = MaterialLibrary.Particle(true);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.numCapVertices = 3;
            return line;
        }

        /// <summary>Onde d'impact sur la surface du dôme, orientée selon le point touché.</summary>
        void Ripple(Vector3 point)
        {
            var go = new GameObject("FX_Impact_Dome");
            Vector3 normal = point - pool.Center;
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            go.transform.position = point;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal.normalized);
            go.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.7f, 1f, 40);
            var r = go.AddComponent<MeshRenderer>();
            r.material = new Material(MaterialLibrary.Unlit(new Color(color.r, color.g, color.b, 0.8f)));
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<RingPulse>().Init(1.6f, 0.5f, Color.Lerp(color, Color.white, 0.4f));
            FxFactory.Burst(FxKind.Sparkle, point, color, 0.8f);
        }
    }
}
