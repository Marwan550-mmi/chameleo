using UnityEngine;

namespace Chameleo.Level02
{
    /// <summary>Embruns légers au pied d'une cascade (remplace les volumes de brume opaques du décor d'origine).</summary>
    public class WaterfallSpray : MonoBehaviour
    {
        public Vector3 area = new Vector3(4f, 0.5f, 2f);
        public float scale = 0.7f, alpha = 0.16f;

        void Start()
        {
            var ps = FxFactory.CreateLoop(FxKind.Mist, transform, new Color(0.93f, 0.98f, 1f, alpha), scale);
            ps.transform.position = transform.position;
            var shape = ps.shape;
            shape.scale = area;
            ps.Play();
        }
    }
}
