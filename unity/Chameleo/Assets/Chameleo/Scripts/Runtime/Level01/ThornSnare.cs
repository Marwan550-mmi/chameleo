using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Piège de ronces caché sous les feuilles (map 1, autour de la roue cachée) : il ressemble au sol de la forêt. Qui marche dessus
    /// est fouetté et repoussé (jamais renvoyé au point de contrôle), puis le piège se retend. La Vigilance de Caléa (IDanger)
    /// dresse ses épines en rouge : l'équipe voit où ne pas marcher et contourne. Le dôme de Caléon encaisse le coup.
    /// </summary>
    public class ThornSnare : MonoBehaviour, IDanger
    {
        const float RearmTime = 2.5f, Knockback = 5.5f;

        public float radius = 0.75f;
        [Tooltip("Épines : à peine visibles au repos, dressées et rouges quand Caléa les montre ou quand le piège se referme")]
        public Transform thorns;
        public Renderer[] thornRenderers = new Renderer[0];

        float rearmAt, anticipatedUntil, snapAt = -9f;
        Vector3 thornsScale = Vector3.one;
        MaterialPropertyBlock block;

        /// <summary>L'équipe connaît ce piège (montré par Caléa ou déjà déclenché).</summary>
        public bool Known { get; private set; }
        public int Snaps { get; private set; }
        public bool Armed => Time.time >= rearmAt;
        public bool IsAnticipated => Time.time < anticipatedUntil;

        void Awake() { if (thorns) thornsScale = thorns.localScale; }
        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        /// <summary>Le pied d'un caméléon est-il dans le piège (au sol) ?</summary>
        public bool Contains(Vector3 feet)
        {
            Vector3 d = feet - transform.position;
            float y = d.y;
            d.y = 0f;
            return d.magnitude <= radius && y > -0.5f && y < 0.8f;
        }

        void Update()
        {
            if (Armed)
                foreach (var c in ChameleonCharacter.All)
                    if (c && !c.IsRespawning && c.Motor.IsGrounded && Contains(c.Feet)) { Snap(c); break; }
            Paint();
        }

        void Snap(ChameleonCharacter c)
        {
            Snaps++;
            Known = true;
            rearmAt = Time.time + RearmTime;
            snapAt = Time.time;
            AudioManager.Play(Sfx.Crack, transform.position);
            FxFactory.Burst(FxKind.Leaves, transform.position + Vector3.up * 0.3f, new Color(0.35f, 0.5f, 0.2f), 1f);
            c.ReceiveHit(new HitInfo { origin = transform.position, source = "piège de ronces", sendToCheckpoint = false, knockback = Knockback });
        }

        /// <summary>Épines couchées au repos ; dressées et rouges quand Caléa les montre, claquées quand le piège se referme.</summary>
        void Paint()
        {
            float snap = Mathf.Clamp01(1f - (Time.time - snapAt) / 0.6f);
            bool alert = IsAnticipated || snap > 0f;
            float pulse = alert ? 0.75f + 0.25f * Mathf.Sin(Time.time * 9f) : 1f;
            if (thorns) thorns.localScale = new Vector3(thornsScale.x, thornsScale.y * (alert ? 1f + 0.6f * Mathf.Max(snap, 0.5f) : 0.35f), thornsScale.z);
            block ??= new MaterialPropertyBlock();
            Color rest = new Color(0.24f, 0.3f, 0.14f);
            foreach (var r in thornRenderers)
            {
                if (!r) continue;
                block.Clear();
                block.SetColor("_BaseColor", alert ? CollapsingTile.CrackAlert : rest);
                block.SetColor("_EmissionColor", alert ? CollapsingTile.CrackAlert * (1.5f * pulse) : Color.black);
                r.SetPropertyBlock(block);
            }
        }

        // ------------------------------------------------------------------ IDanger (Caléa)

        public Vector3 DangerPosition => transform.position + Vector3.up * 0.1f;
        public bool IsDangerActive => isActiveAndEnabled;
        public string DangerLabel => "Piège de ronces";

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            anticipatedUntil = Mathf.Max(anticipatedUntil, Time.time + duration * 2.5f);   // le temps d'aller jusqu'à la roue
            Known = true;
        }

        public bool Threatens(Vector3 position, float horizon) => false;
    }
}
