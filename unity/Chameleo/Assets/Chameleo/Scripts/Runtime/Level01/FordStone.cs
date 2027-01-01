using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Pierre du gué invisible (map 1) : un pilier de pierre enfoui dans la gorge, ni visible ni solide tant que le prisme de Caléane
    /// ne l'a pas fait surgir. Elle monte alors avec sa rune allumée, porte les caméléons quelques secondes, clignote quand elle va
    /// redescendre (jamais sous les pieds de quelqu'un) puis replonge. Une pierre fragile s'effondre dès qu'on y pose le pied, même
    /// en courant (demande de la professeure, décembre 2026 : avec un sursis, on la traversait vite sans tomber) : la Vigilance de
    /// Caléa (IDanger) fait réapparaître ses fissures et un halo rouge-orangé avant qu'on y marche (aucune fissure au repos).
    /// </summary>
    public class FordStone : MonoBehaviour, IDanger
    {
        public enum Phase { Hidden, Rising, Solid, Cracking, Sinking }

        const float RiseTime = 0.55f, SinkTime = 0.7f, WarnBefore = 2.5f, HiddenDepth = 7.5f;

        public bool fragile;
        [Tooltip("Pilier visible (porte le collider)")] public Transform slab;
        public Collider solid;
        [Tooltip("Rune gravée sur le dessus : s'allume à la couleur de Caléane")] public Renderer rune;
        [Tooltip("Fissures d'une pierre fragile : discrètes, rouges quand Caléa les montre ou quand elle craque")] public Renderer cracks;
        public Vector2 size = new Vector2(1.4f, 1.4f);
        public Color runeColor = new Color(0.66f, 0.38f, 0.98f);
        const float TouchMargin = 0.05f, TouchBelow = 0.35f, TouchAbove = 0.3f;   // un pied qui effleure le dessus suffit, un saut au-dessus non

        Phase phase = Phase.Hidden;
        float phaseTime, riseAt = -1f, visibleUntil, anticipatedUntil;
        Vector3 slabRest;
        Renderer[] bodies = new Renderer[0];
        MaterialPropertyBlock block;
        FragileReveal reveal;

        public Phase State => phase;
        /// <summary>L'équipe sait que la pierre est fragile (Caléa l'a montrée, ou elle s'est déjà effondrée).</summary>
        public bool Known { get; private set; }
        public int Collapses { get; private set; }
        public bool IsSolid => phase == Phase.Solid || phase == Phase.Cracking;
        public bool IsCracking => phase == Phase.Cracking;
        public bool IsHidden => phase == Phase.Hidden && riseAt < 0f;
        /// <summary>Secondes pendant lesquelles la pierre restera encore (0 si elle n'est pas là).</summary>
        public float TimeLeft => IsSolid ? Mathf.Max(0f, visibleUntil - Time.time) : 0f;
        /// <summary>Caléa l'a déjà montrée : elle garde une fissure discrète (choix de Radouan, 01/01/2027).</summary>
        public bool ShownByCalea { get; private set; }
        public bool IsAnticipated => Time.time < anticipatedUntil;

        void Awake()
        {
            if (slab) slabRest = slab.localPosition;
            bodies = slab ? slab.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            Hide();
        }

        void OnEnable() { if (fragile) Registry<IDanger>.Add(this); }
        void OnDisable() => Registry<IDanger>.Remove(this);

        /// <summary>Le prisme fait surgir la pierre après <paramref name="delay"/> s ; déjà là, elle reste <paramref name="hold"/> s de plus.</summary>
        public void Show(float delay, float hold)
        {
            visibleUntil = Mathf.Max(visibleUntil, Time.time + delay + hold);
            if (phase == Phase.Hidden && riseAt < 0f) riseAt = Time.time + delay;
            else if (phase == Phase.Sinking && !Known) SetPhase(Phase.Rising);          // rattrapée au vol : elle remonte
        }

        /// <summary>Le caméléon se tient-il sur la pierre (pieds dans son emprise, au sol) ?</summary>
        public bool IsOn(ChameleonCharacter c)
        {
            if (!c || c.IsRespawning || !IsSolid) return false;
            Vector3 l = transform.InverseTransformPoint(c.Feet);
            return Mathf.Abs(l.x) <= size.x * 0.5f + 0.1f && Mathf.Abs(l.z) <= size.y * 0.5f + 0.1f && l.y > -0.4f && l.y < 0.7f
                   && c.Motor.IsGrounded;
        }

        bool Occupied()
        {
            foreach (var c in ChameleonCharacter.All) if (IsOn(c)) return true;
            return false;
        }

        /// <summary>Un pied touche-t-il le dessus de la pierre (au sol ou en pleine course, sans attendre d'être « posé ») ?</summary>
        public bool Touches(ChameleonCharacter c)
        {
            if (!c || c.IsRespawning || !IsSolid) return false;
            Vector3 l = transform.InverseTransformPoint(c.Feet);
            return Mathf.Abs(l.x) <= size.x * 0.5f + TouchMargin && Mathf.Abs(l.z) <= size.y * 0.5f + TouchMargin && l.y > -TouchBelow && l.y < TouchAbove;
        }

        bool Touched()
        {
            foreach (var c in ChameleonCharacter.All) if (Touches(c)) return true;
            return false;
        }

        void Update()
        {
            phaseTime += Time.deltaTime;
            switch (phase)
            {
                case Phase.Hidden:
                    if (riseAt >= 0f && Time.time >= riseAt) Rise();
                    break;
                case Phase.Rising:
                    Rising();
                    break;
                case Phase.Solid:
                    if (fragile && Touched()) Collapse();
                    else if (Time.time >= visibleUntil && !Occupied()) Sink(false);
                    break;
                case Phase.Sinking:
                    Sinking();
                    break;
            }
            Paint();
        }

        void SetPhase(Phase p)
        {
            phase = p;
            phaseTime = 0f;
        }

        void Rise()
        {
            riseAt = -1f;
            SetPhase(Phase.Rising);
            foreach (var r in bodies) if (r && r != cracks) r.enabled = true;   // les fissures ne s'affichent que révélées
            AudioManager.Play(Sfx.Thud, transform.position);
            FxFactory.Burst(FxKind.Sparkle, transform.position + Vector3.up * 0.2f, runeColor, 0.7f);
        }

        void Rising()
        {
            float t = Mathf.Clamp01(phaseTime / RiseTime);
            float e = 1f - (1f - t) * (1f - t) * (1f - t);
            if (slab) slab.localPosition = slabRest + Vector3.down * ((1f - e) * HiddenDepth);
            if (t < 0.7f) return;
            if (solid) solid.enabled = true;
            if (t < 1f) return;
            FxFactory.Burst(FxKind.Dust, transform.position, new Color(0.72f, 0.66f, 0.58f), 0.5f);
            SetPhase(Phase.Solid);
        }

        /// <summary>Pierre fragile touchée : elle cède sur-le-champ (collision ôtée dans la même image), on tombe avec elle.</summary>
        void Collapse()
        {
            AudioManager.Play(Sfx.Crack, transform.position);
            FxFactory.Burst(FxKind.Dust, transform.position, new Color(0.75f, 0.68f, 0.58f), 0.6f);
            Sink(true);
        }

        /// <summary>Replonge : effondrée (fragile) ou simplement redevenue invisible (fin de la révélation).</summary>
        void Sink(bool collapsed)
        {
            SetPhase(Phase.Sinking);
            if (solid) solid.enabled = false;
            if (!collapsed)
            {
                FxFactory.Burst(FxKind.Sparkle, transform.position, runeColor, 0.5f);
                return;
            }
            Known = true;
            Collapses++;
            AudioManager.Play(Sfx.Crumble, transform.position);
            FxFactory.Burst(FxKind.Dust, transform.position, new Color(0.7f, 0.62f, 0.52f), 1.4f);
            GroupCamera.Shake(0.08f, 0.25f);
        }

        void Sinking()
        {
            float t = Mathf.Clamp01(phaseTime / SinkTime);
            if (slab) slab.localPosition = slabRest + Vector3.down * (t * t * HiddenDepth);
            if (t >= 1f) Hide();
        }

        void Hide()
        {
            phase = Phase.Hidden;
            phaseTime = 0f;
            if (solid) solid.enabled = false;
            if (slab) slab.localPosition = slabRest + Vector3.down * HiddenDepth;
            foreach (var r in bodies) if (r) r.enabled = false;
            reveal?.Hide();
        }

        /// <summary>Rune : lueur violette pendant la révélation, qui clignote quand la pierre va replonger ; fissures rouges si repérée.</summary>
        void Paint()
        {
            block ??= new MaterialPropertyBlock();
            if (rune)
            {
                float left = visibleUntil - Time.time;
                float blink = IsSolid && left < WarnBefore ? (Mathf.Sin(Time.time * 14f) > 0f ? 1f : 0.15f) : 1f;
                float k = phase == Phase.Hidden ? 0f : phase == Phase.Rising ? Mathf.Clamp01(phaseTime / RiseTime) : phase == Phase.Sinking ? 0.3f : 1f;
                block.Clear();
                block.SetColor("_BaseColor", runeColor);
                block.SetColor("_EmissionColor", runeColor * (1.8f * k * blink));
                rune.SetPropertyBlock(block);
            }
            if (!fragile || !cracks) return;
            reveal ??= new FragileReveal(cracks, size / FitCracks());
            reveal.Update(IsAnticipated || (Known && phase == Phase.Sinking), phase != Phase.Hidden, ShownByCalea);
        }

        /// <summary>Les fissures et leur halo débordaient sur les pierres voisines : on se trompait de pierre. Ils tiennent maintenant dans la leur.</summary>
        float FitCracks()
        {
            var b = cracks.localBounds;
            float wide = cracks.transform.lossyScale.x;                        // le pilier, leur parent, est lui-même agrandi
            float reach = wide * Mathf.Max((Mathf.Abs(b.center.x) + b.extents.x) * 2f / size.x, (Mathf.Abs(b.center.z) + b.extents.z) * 2f / size.y);
            float k = reach > CrackShare ? CrackShare / reach : 1f;
            cracks.transform.localScale *= k;
            return wide * k;
        }

        const float CrackShare = 0.94f;

        /// <summary>Remet la pierre à sa place sans jeu (tests, reprise) : visible et solide pendant <paramref name="hold"/> s.</summary>
        public void ShowNow(float hold)
        {
            visibleUntil = Time.time + hold;
            riseAt = -1f;
            foreach (var r in bodies) if (r && r != cracks) r.enabled = true;   // les fissures ne s'affichent que révélées
            if (slab) slab.localPosition = slabRest;
            if (solid) solid.enabled = true;
            SetPhase(Phase.Solid);
        }

        // ------------------------------------------------------------------ IDanger (Caléa)

        public Vector3 DangerPosition => transform.position + Vector3.up * 0.2f;
        public bool IsDangerActive => fragile && isActiveAndEnabled && IsSolid;
        public string DangerLabel => "Pierre fragile";

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            anticipatedUntil = Mathf.Max(anticipatedUntil, Time.time + duration);   // révélée pendant toute la durée du pouvoir, puis fondu
            Known = true;
            ShownByCalea = true;
        }

        /// <summary>Le bouclier ne protège pas d'une chute : Caléon ne s'active pas pour une pierre.</summary>
        public bool Threatens(Vector3 position, float horizon) => false;
    }
}
