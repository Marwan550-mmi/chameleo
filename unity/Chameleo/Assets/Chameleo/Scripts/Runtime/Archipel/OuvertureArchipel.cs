using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Premières secondes : la caméra découvre tout l'archipel dans le soleil couchant, l'orage au loin, puis descend se poser derrière
    /// l'équipe. On peut déjà bouger ; dès qu'un joueur touche ses commandes, elle se presse.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public class OuvertureArchipel : MonoBehaviour
    {
        [Tooltip("Point de vue et point regardé au tout début")] public Vector3 eye, look;
        public float hold = 1.6f, glide = 4.2f;

        float t;
        bool on;

        void Start() => on = !UISettings.ReducedMotion && LevelDirector.Current && LevelDirector.Current.CurrentIndex == 0;

        void LateUpdate()
        {
            if (!on) return;
            if (LevelDirector.Current && LevelDirector.Current.CurrentIndex > 0) { on = false; return; }
            bool hurry = false;
            foreach (var c in ChameleonCharacter.All)
                if (c && c.IsHuman && (c.CurrentInput.move.sqrMagnitude > 0.04f || c.CurrentInput.jumpPressed || c.CurrentInput.powerPressed)) hurry = true;
            t += Time.deltaTime * (hurry ? 3f : 1f);
            if (t < hold && hurry) t = hold;
            float k = Mathf.Clamp01((t - hold) / glide);
            if (k >= 1f) { on = false; return; }
            k = k * k * k * (k * (k * 6f - 15f) + 10f);
            transform.GetPositionAndRotation(out var p, out var r);
            Vector3 from = eye + new Vector3(0.9f, -0.25f, 0.6f) * t;                          // elle dérive lentement, jamais figée
            Vector3 mid = Vector3.Lerp(from, p, k) + Vector3.up * (Mathf.Sin(Mathf.PI * k) * 2.5f);
            transform.SetPositionAndRotation(mid, Quaternion.Slerp(Quaternion.LookRotation(look - from), r, k));
        }
    }
}
