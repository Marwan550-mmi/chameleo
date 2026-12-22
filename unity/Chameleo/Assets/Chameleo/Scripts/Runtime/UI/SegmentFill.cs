using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Segments allumés de la jauge d'attachement (cristaux de la map 3, planches de la map 4) : l'image complète est découverte par
    /// segments entiers, la coupe suivant leur inclinaison. Lit la part affichée sur <see cref="source"/> (ancre droite de la jauge).
    /// </summary>
    public class SegmentFill : MaskableGraphic
    {
        const float Gap = 1.5f, FullAt = 0.999f, EmptyUnder = 0.005f;      // la coupe passe dans le vide entre deux segments

        public RectTransform source;
        public Sprite sprite;
        public int segments = 12;
        public float step = 20f, slant;

        public int Lit { get; private set; } = -1;
        public override Texture mainTexture => sprite ? sprite.texture : base.mainTexture;

        /// <summary>Segments allumés pour une part donnée : au moins un dès que l'attachement existe, tous seulement à 100 %.</summary>
        public static int LitFor(float part, int count)
        {
            if (part <= EmptyUnder) return 0;
            if (part >= FullAt) return count;
            return Mathf.Clamp(Mathf.RoundToInt(part * count), 1, count - 1);
        }

        void LateUpdate()
        {
            if (!source) return;
            int lit = LitFor(source.anchorMax.x, segments);
            if (lit == Lit) return;
            Lit = lit;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!sprite || Lit <= 0) return;
            var r = rectTransform.rect;
            bool full = Lit >= segments;
            float bottom = full ? r.width : Lit * step - Gap, top = full ? r.width : Mathf.Min(r.width, bottom + slant);
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            Vector2 At(float x, float v) => new Vector2(Mathf.Lerp(uv.x, uv.z, x / r.width), v);
            vh.AddVert(new Vector3(r.xMin, r.yMin), color, At(0f, uv.y));
            vh.AddVert(new Vector3(r.xMin, r.yMax), color, At(0f, uv.w));
            vh.AddVert(new Vector3(r.xMin + top, r.yMax), color, At(top, uv.w));
            vh.AddVert(new Vector3(r.xMin + bottom, r.yMin), color, At(bottom, uv.y));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }
}
