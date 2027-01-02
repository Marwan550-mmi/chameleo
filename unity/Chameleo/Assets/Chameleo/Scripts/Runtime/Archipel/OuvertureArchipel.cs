using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Premières secondes : la caméra découvre tout l'archipel dans le soleil couchant, l'orage au loin, descend tout près des quatre
    /// caméléons, puis recule à sa place de jeu. On peut déjà bouger ; dès qu'un joueur touche ses commandes, elle va droit à sa place.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public class OuvertureArchipel : MonoBehaviour
    {
        [Tooltip("Point de vue et point regardé au tout début")] public Vector3 eye, look;
        public float hold = 1.6f, glide = 3.6f, meet = 1.5f, settle = 1.8f;
        [Tooltip("Distance de la caméra à l'équipe au plus près")] public float near = 9f;
        [Tooltip("Plongée au plus près, en degrés (en jeu : 26)")] public float tilt = 15f;

        /// <summary>Largeur que l'équipe peut occuper à l'image, en part de la distance.</summary>
        const float Share = 0.6f;
        float t, skip;
        bool on;

        public bool Playing => on;
        /// <summary>Gros plan : la caméra est au plus près de l'équipe.</summary>
        public bool Meeting => on && t >= hold + glide && t <= hold + glide + meet;

        static OuvertureArchipel current;
        /// <summary>L'équipe se découvre encore à l'image et personne n'a bougé : les bots attendent, sinon le gros plan filme des absents.</summary>
        public static bool TeamWaits => current && current.on && current.skip <= 0f && current.t < current.hold + current.glide + current.meet;

        void OnEnable() => current = this;
        void OnDisable() { if (current == this) current = null; }
        void Start() => on = !UISettings.ReducedMotion && LevelDirector.Current && LevelDirector.Current.CurrentIndex == 0;

        static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * k * (k * (k * 6f - 15f) + 10f); }

        void LateUpdate()
        {
            if (!on) return;
            if (LevelDirector.Current && LevelDirector.Current.CurrentIndex > 0) { on = false; return; }
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            bool hurry = false, any = false;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c) continue;
                any = true;
                lo = Vector3.Min(lo, c.Feet);
                hi = Vector3.Max(hi, c.Feet);
                if (c.IsHuman && (c.CurrentInput.move.sqrMagnitude > 0.04f || c.CurrentInput.jumpPressed || c.CurrentInput.powerPressed)) hurry = true;
            }
            if (!any) return;
            if (hurry || skip > 0f) skip += Time.deltaTime;                                     // un joueur est parti : plus de gros plan
            t += Time.deltaTime * (skip > 0f ? 3f : 1f);
            if (t < hold && skip > 0f) t = hold;
            float back = Mathf.Max(Ease((t - hold - glide - meet) / settle), Ease(skip / 0.9f));
            if (t > hold && back >= 1f) { on = false; return; }
            transform.GetPositionAndRotation(out var game, out var gameTurn);
            // tout près des quatre : même côté que la caméra de jeu, plus bas ; on recule si l'équipe s'étale
            Vector3 team = (lo + hi) * 0.5f + Vector3.up * 0.75f, behind = game - team;
            behind.y = 0f;
            float far = Mathf.Clamp((hi - lo).magnitude / Share, near, Vector3.Distance(game, team));
            Vector3 close = team + Quaternion.AngleAxis(tilt, Vector3.Cross(behind, Vector3.up).normalized) * behind.normalized * far;
            Vector3 goal = Vector3.Lerp(close, game, back);
            Quaternion goalTurn = Quaternion.Slerp(Quaternion.LookRotation(team - close), gameTurn, back);
            float k = Ease((t - hold) / glide);
            Vector3 from = eye + new Vector3(0.9f, -0.25f, 0.6f) * Mathf.Min(t, hold + glide);   // elle dérive lentement, jamais figée
            Vector3 mid = Vector3.Lerp(from, goal, k) + Vector3.up * (Mathf.Sin(Mathf.PI * k) * 2.5f);
            transform.SetPositionAndRotation(mid, Quaternion.Slerp(Quaternion.LookRotation(look - from), goalTurn, k));
        }
    }
}
