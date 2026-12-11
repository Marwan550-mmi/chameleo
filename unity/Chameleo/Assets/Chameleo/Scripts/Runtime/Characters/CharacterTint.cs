using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Couleurs des caméléons réglées à distance (<see cref="SuiviDistant"/>) : recolore la texture du corps et le portrait, pour
    /// toutes les scènes à la fois (le matériau de chaque caméléon est partagé entre l'accueil et les maps).
    /// </summary>
    public static class CharacterTint
    {
        const int BodySize = 1024;
        /// <summary>Couleur réelle de la peau, mesurée sur chaque texture (elle diffère de la couleur officielle de l'interface).</summary>
        static readonly Color[] Skin =
        {
            new Color(0.89f, 0.529f, 0.333f), new Color(0.525f, 0.667f, 0.831f), new Color(0.498f, 0.733f, 0.125f), new Color(0.655f, 0.329f, 0.757f),
        };

        static readonly Texture[] original = new Texture[4];
        static readonly Texture2D[] body = new Texture2D[4];
        static readonly Sprite[] portraits = new Sprite[4];
        static Material blit;

        /// <summary>Portrait recoloré, ou null si le caméléon a sa couleur d'origine.</summary>
        public static Sprite Portrait(CharacterId id) => portraits[(int)id];

        /// <summary>Applique une couleur au corps et au portrait ; null rend l'apparence d'origine.</summary>
        public static void Apply(CharacterDefinition def, Color? color)
        {
            int i = (int)def.id;
            var mat = def.modelMaterial;
            if (mat && !original[i]) original[i] = mat.GetTexture("_BaseMap");
            Clear(i);
            if (mat && original[i]) SetBody(mat, original[i]);
            if (!color.HasValue) return;

            if (mat && original[i])
            {
                body[i] = Recolor(original[i], BodySize, BodySize, i, color.Value, false);
                if (body[i]) SetBody(mat, body[i]);
            }
            var source = Resources.Load<Texture2D>("Chameleo/Portraits/" + def.PhoneKey);
            if (!source) return;
            var tex = Recolor(source, source.width, source.height, i, color.Value, true);
            if (tex) portraits[i] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        static void SetBody(Material mat, Texture tex)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
        }

        static void Clear(int i)
        {
            if (body[i]) Object.Destroy(body[i]);
            if (portraits[i]) { Object.Destroy(portraits[i].texture); Object.Destroy(portraits[i]); }
            body[i] = null;
            portraits[i] = null;
        }

        static Texture2D Recolor(Texture source, int width, int height, int index, Color color, bool background)
        {
            if (!blit)
            {
                var shader = Resources.Load<Shader>("Chameleo/Teinte");
                if (!shader || !shader.isSupported) { Debug.LogWarning("[Chaméléo] Shader de teinte indisponible : couleurs d'origine."); return null; }
                blit = new Material(shader);
            }
            blit.SetVector("_Peau", Skin[index]);          // SetVector : valeurs sRGB transmises sans conversion
            blit.SetVector("_Cible", color);
            blit.SetFloat("_Fond", background ? 1f : 0f);
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt, blit);
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "Teinte_" + (CharacterId)index, wrapMode = source.wrapMode, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply(true, true);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }
    }
}
