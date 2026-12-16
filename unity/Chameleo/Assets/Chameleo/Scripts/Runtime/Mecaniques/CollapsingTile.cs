using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Dalle d'un passage suspendu. Une dalle fragile ressemble aux autres, à quelques fissures près : dès qu'un caméléon s'y pose,
    /// elle craque et tremble (avertissement sonore et visuel, le temps de sauter ailleurs), puis s'effondre et se reforme plus tard.
    /// La Vigilance de Caléa (IDanger) fait briller ses fissures en rouge : l'équipe sait où ne pas marcher, personne ne trace le chemin.
    /// </summary>
    public class CollapsingTile : MonoBehaviour, IDanger
    {
        enum Phase { Solid, Cracking, Fallen, Rising }

        public bool fragile;
        [Tooltip("Partie visible qui tremble puis tombe (porte le collider)")] public Transform slab;
        public Collider solid;
        [Tooltip("Fissures : discrètes au repos, rouges quand Caléa les anticipe ou quand la dalle craque")] public Renderer cracks;
        public Vector2 size = new Vector2(1.8f, 1.8f);
        public float warnTime = 0.75f, downTime = 5f, dropDepth = 7f;

        public static readonly Color CrackRest = new Color(0.09f, 0.06f, 0.04f, 0.85f);   // fissures lisibles de loin : un œil attentif repère la dalle fragile
        public static readonly Color CrackAlert = new Color(1f, 0.22f, 0.12f, 1f);
        const float FallDuration = 0.8f, RiseDuration = 0.6f;

        Phase phase = Phase.Solid;
        float phaseTime, anticipatedUntil;
        Vector3 slabRest;
        MaterialPropertyBlock block;

        /// <summary>Danger connu de l'équipe : anticipé par Caléa ou déjà effondré une fois (les bots ne l'évitent qu'à partir de là).</summary>
        public bool Known { get; private set; }
        public int Collapses { get; private set; }
        public bool IsSolid => phase == Phase.Solid || phase == Phase.Cracking;
        public bool IsCracking => phase == Phase.Cracking;
        public bool IsAnticipated => Time.time < anticipatedUntil;

        public Vector3 DangerPosition => transform.position + Vector3.up * 0.2f;
        public bool IsDangerActive => fragile && isActiveAndEnabled && IsSolid;
        public string DangerLabel => "Dalle fragile";

        void OnEnable() { if (fragile) Registry<IDanger>.Add(this); }
        void OnDisable() => Registry<IDanger>.Remove(this);

        void Start()
        {
            if (slab) slabRest = slab.localPosition;
            Paint();
        }

        /// <summary>Le caméléon se tient-il sur la dalle (pieds dans son emprise, au sol) ?</summary>
        public bool IsOn(ChameleonCharacter c)
        {
            if (c.IsRespawning) return false;
            Vector3 l = transform.InverseTransformPoint(c.Feet);
            return Mathf.Abs(l.x) <= size.x * 0.5f + 0.1f && Mathf.Abs(l.z) <= size.y * 0.5f + 0.1f && l.y > -0.4f && l.y < 0.7f
                   && c.Motor.IsGrounded;
        }

        void Update()
        {
            phaseTime += Time.deltaTime;
            switch (phase)
            {
                case Phase.Solid: if (fragile && Occupied()) Crack(); break;
                case Phase.Cracking: Shake(); if (phaseTime >= warnTime) Collapse(); break;
                case Phase.Fallen: Drop(); if (phaseTime >= downTime && !Blocked()) Rise(); break;
                case Phase.Rising: Rising(); break;
            }
            Paint();
        }

        bool Occupied()
        {
            foreach (var c in ChameleonCharacter.All) if (IsOn(c)) return true;
            return false;
        }

        /// <summary>Quelqu'un occupe l'emprise de la dalle, à n'importe quelle hauteur : elle attend avant de se reformer.</summary>
        bool Blocked()
        {
            foreach (var c in ChameleonCharacter.All)
            {
                Vector3 l = transform.InverseTransformPoint(c.Feet);
                if (Mathf.Abs(l.x) <= size.x * 0.5f + 0.3f && Mathf.Abs(l.z) <= size.y * 0.5f + 0.3f && l.y > -dropDepth && l.y < 2f) return true;
            }
            return false;
        }

        void SetPhase(Phase p)
        {
            phase = p;
            phaseTime = 0f;
        }

        void Crack()
        {
            SetPhase(Phase.Cracking);
            AudioManager.Play(Sfx.Crack, transform.position);
            FxFactory.Burst(FxKind.Dust, transform.position, new Color(0.75f, 0.68f, 0.58f), 0.6f);
        }

        void Shake()
        {
            if (!slab) return;
            float k = 0.03f + 0.05f * phaseTime / warnTime;
            slab.localPosition = slabRest + new Vector3(Random.Range(-k, k), Random.Range(-k, 0f), Random.Range(-k, k));
        }

        void Collapse()
        {
            SetPhase(Phase.Fallen);
            Known = true;
            Collapses++;
            if (solid) solid.enabled = false;
            AudioManager.Play(Sfx.Crumble, transform.position);
            FxFactory.Burst(FxKind.Dust, transform.position, new Color(0.7f, 0.62f, 0.52f), 1.4f);
            GroupCamera.Shake(0.08f, 0.25f);
        }

        void Drop()
        {
            if (!slab || !slab.gameObject.activeSelf) return;
            float t = Mathf.Clamp01(phaseTime / FallDuration);
            slab.localPosition = slabRest + Vector3.down * (t * t * dropDepth);
            if (t >= 1f) slab.gameObject.SetActive(false);
        }

        void Rise()
        {
            SetPhase(Phase.Rising);
            if (slab) slab.gameObject.SetActive(true);
        }

        void Rising()
        {
            float t = Mathf.Clamp01(phaseTime / RiseDuration);
            if (slab) slab.localPosition = slabRest + Vector3.down * ((1f - t) * (1f - t) * 1.5f);
            if (t < 1f) return;
            if (solid) solid.enabled = true;
            SetPhase(Phase.Solid);
        }

        void Paint()
        {
            if (!cracks) return;
            block ??= new MaterialPropertyBlock();
            bool alert = IsAnticipated || phase == Phase.Cracking;
            float pulse = alert ? 0.75f + 0.25f * Mathf.Sin(Time.time * 9f) : 1f;
            Color c = alert ? CrackAlert * pulse : CrackRest;
            c.a = alert ? 1f : CrackRest.a;
            block.SetColor("_BaseColor", c);
            block.SetColor("_EmissionColor", alert ? CrackAlert * (1.6f * pulse) : Color.black);
            cracks.SetPropertyBlock(block);
            cracks.enabled = IsSolid || phase == Phase.Rising;
        }

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            anticipatedUntil = Mathf.Max(anticipatedUntil, Time.time + duration * 1.6f);   // le temps de retenir le chemin
            Known = true;
        }

        /// <summary>Le bouclier ne protège pas d'une chute : Caléon ne s'active pas pour une dalle.</summary>
        public bool Threatens(Vector3 position, float horizon) => false;
    }
}
