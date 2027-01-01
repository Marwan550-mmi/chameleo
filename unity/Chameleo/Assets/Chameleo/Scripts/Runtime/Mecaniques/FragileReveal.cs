using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Révélation d'une plateforme fragile (dalle, pierre du gué) : au repos elle est strictement identique aux autres (aucune fissure
    /// visible). Quand la Vigilance de Caléa la montre, les fissures réapparaissent et un halo rouge-orangé pulse sur la face
    /// supérieure ; à la fin du pouvoir tout s'estompe en fondu. Une instance par plateforme, pilotée par <see cref="Update"/>.
    /// </summary>
    public class FragileReveal
    {
        const float FadeIn = 0.15f, FadeOut = 0.9f, GlowAlpha = 0.5f;

        static readonly Color RestCrack = new Color(0.13f, 0.1f, 0.09f, 0.7f);

        static Mesh quad;

        readonly Renderer cracks;
        readonly Vector2 size;
        Renderer glow;
        MaterialPropertyBlock crackBlock, glowBlock;
        float level;   // 0 = invisible, 1 = pleinement révélée

        public FragileReveal(Renderer cracks, Vector2 size)
        {
            this.cracks = cracks;
            this.size = size;
            if (cracks) cracks.enabled = false;   // rien de visible au repos
        }

        /// <summary>Intensité actuelle de la révélation (0 à 1), fondu compris.</summary>
        public float Level => level;

        /// <summary>À appeler à chaque image. <paramref name="alert"/> : Caléa la montre ; <paramref name="present"/> : la plateforme est là.</summary>
        /// <param name="remembered">Déjà montrée par Caléa : une fissure sombre et discrète reste après son pouvoir, sans halo.</param>
        public void Update(bool alert, bool present, bool remembered = false)
        {
            if (!cracks) return;
            float target = alert && present ? 1f : 0f;
            float speed = target > level ? 1f / FadeIn : 1f / FadeOut;
            level = Mathf.MoveTowards(level, target, Time.deltaTime * speed);
            bool show = level > 0.001f && present;
            cracks.enabled = show || remembered && present;
            if (glow) glow.enabled = show;
            if (!cracks.enabled) return;
            if (!show)
            {
                crackBlock ??= new MaterialPropertyBlock();
                crackBlock.SetColor("_BaseColor", RestCrack);
                crackBlock.SetColor("_EmissionColor", Color.black);
                cracks.SetPropertyBlock(crackBlock);
                return;
            }

            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 9f);
            crackBlock ??= new MaterialPropertyBlock();
            Color c = CollapsingTile.CrackAlert * pulse;
            c.a = level;
            if (remembered) { c = Color.Lerp(RestCrack, c, level); c.a = Mathf.Lerp(RestCrack.a, 1f, level); }
            crackBlock.SetColor("_BaseColor", c);
            crackBlock.SetColor("_EmissionColor", CollapsingTile.CrackAlert * (1.6f * pulse * level));
            cracks.SetPropertyBlock(crackBlock);

            EnsureGlow();
            if (!glow) return;
            glowBlock ??= new MaterialPropertyBlock();
            Color g = new Color(1f, 0.38f, 0.1f, GlowAlpha * level * (0.6f + 0.4f * Mathf.Sin(Time.time * 6f)));
            glowBlock.SetColor("_BaseColor", g);
            glowBlock.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.08f) * (1.2f * level * pulse));
            glow.SetPropertyBlock(glowBlock);
        }

        /// <summary>Coupe net (plateforme effondrée, remise à zéro).</summary>
        public void Hide()
        {
            level = 0f;
            if (cracks) cracks.enabled = false;
            if (glow) glow.enabled = false;
        }

        /// <summary>Halo : un quad à plat juste au-dessus des fissures, avec leur matériau (transparent), teinté par bloc de propriétés.</summary>
        void EnsureGlow()
        {
            if (glow || !cracks) return;
            if (!quad) quad = BuildQuad();
            var go = new GameObject("HaloFragile", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(cracks.transform, false);
            go.transform.localPosition = Vector3.up * 0.004f;
            go.transform.localScale = new Vector3(size.x, 1f, size.y);
            go.GetComponent<MeshFilter>().sharedMesh = quad;
            glow = go.GetComponent<MeshRenderer>();
            glow.sharedMaterial = cracks.sharedMaterial;
            glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow.receiveShadows = false;
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "HaloFragile" };
            m.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };   // face vers le haut
            return m;
        }
    }
}
