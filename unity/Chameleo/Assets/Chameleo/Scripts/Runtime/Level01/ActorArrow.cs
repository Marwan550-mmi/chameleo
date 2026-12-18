using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Flèche dans le décor, au-dessus du caméléon qui doit agir (map 1, décembre 2026 : remplace la carte d'étapes à gauche de la
    /// télé). À sa couleur (orange Caléo, bleu Caléa, vert Caléon, violet Caléane), elle rebondit et s'efface dès que l'action est
    /// faite. Rien à lire : on voit tout de suite qui est attendu.
    /// </summary>
    public class ActorArrow : MonoBehaviour
    {
        const float Lift = 1.7f, Bounce = 0.2f, FadeSpeed = 3f, Size = 16f;

        TextMeshPro icon;
        ChameleonCharacter target;
        bool wanted;
        float shown;

        public ChameleonCharacter Target => wanted ? target : null;
        public bool Visible => shown > 0.5f;

        public static ActorArrow Create(Transform parent)
        {
            var go = new GameObject("Fleche_Qui_Agit");
            go.transform.SetParent(parent, false);
            return go.AddComponent<ActorArrow>();
        }

        void Awake()
        {
            var go = new GameObject("Pictogramme", typeof(TextMeshPro));
            go.transform.SetParent(transform, false);
            icon = go.GetComponent<TextMeshPro>();
            icon.font = UITheme.IconFont;
            icon.text = UIIcon.CaretDown;
            icon.fontSize = Size;                                           // lisible sur la TV, de loin
            icon.alignment = TextAlignmentOptions.Center;
            icon.textWrappingMode = TextWrappingModes.NoWrap;
            icon.rectTransform.sizeDelta = new Vector2(2f, 2f);
            icon.outlineWidth = 0.25f;
            icon.outlineColor = new Color32(20, 26, 22, 255);
            icon.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
        }

        /// <summary>Montre la flèche au-dessus de ce caméléon ; null : elle s'efface.</summary>
        public void Point(ChameleonCharacter c)
        {
            wanted = c;
            if (c) target = c;
        }

        void LateUpdate()
        {
            bool on = wanted && target && !target.IsRespawning;
            shown = Mathf.MoveTowards(shown, on ? 1f : 0f, Time.deltaTime * FadeSpeed);
            bool visible = shown > 0.01f && target;
            if (icon.gameObject.activeSelf != visible) icon.gameObject.SetActive(visible);
            if (!visible) return;
            var c = PowerColors.Of(target.Id);
            icon.color = new Color(c.r, c.g, c.b, shown);
            float k = Mathf.Abs(Mathf.Sin(Time.time * 4f));
            transform.position = target.Center + Vector3.up * (Lift + Bounce * k);
            var cam = Camera.main;
            if (cam) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);
            transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, shown);
        }
    }
}
