using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Rafales périodiques : elles poussent les caméléons hors des passages, sauf ceux protégés par le bouclier de Caléon.
    /// Caléa (Anticipation) annonce la prochaine rafale ; les bots traversent pendant l'accalmie.</summary>
    public class WindGust : MonoBehaviour, IDanger
    {
        public Vector3 size = new Vector3(16f, 10f, 10f);
        public Vector3 direction = Vector3.right;
        public float strength = 3.2f, period = 10f, duration = 2.5f, phase, warning = 1.5f;
        ParticleSystem leaves;
        bool warned;
        public int Pushes { get; private set; }

        float Cycle => Mathf.Repeat(Time.time + phase, period);
        public bool IsGusting => Cycle >= period - duration;
        public float TimeToNextGust => IsGusting ? 0f : period - duration - Cycle;
        public float CalmLeft => IsGusting ? 0f : TimeToNextGust;

        public Vector3 DangerPosition => transform.position;
        public bool IsDangerActive => isActiveAndEnabled;
        public string DangerLabel => "Rafale";

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        void Start()
        {
            leaves = FxFactory.CreateLoop(FxKind.Leaves, transform, new Color(0.5f, 0.75f, 0.35f), 1.5f);
            var shape = leaves.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            var main = leaves.main;
            main.startSpeed = 8f;
            leaves.transform.rotation = Quaternion.LookRotation(direction);
            leaves.Play();
        }

        public bool Contains(Vector3 p) => CharacterQuery.InBox(p, transform, size);

        void Update()
        {
            var em = leaves ? leaves.emission : default;
            if (leaves) em.enabled = IsGusting;
            if (!IsGusting && TimeToNextGust < warning && !warned)
            {
                warned = true;
                AudioManager.Play(Sfx.Alert, transform.position, 0.5f);
                foreach (var c in ChameleonCharacter.All)
                    if (Contains(c.Feet)) WorldBubble.Show(c.transform, "Rafale !", new Color(0.7f, 0.85f, 1f), 1.2f);
            }
            if (!IsGusting) return;
            warned = false;
            float dt = Time.deltaTime;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsRespawning || c.IsShielded || !Contains(c.Feet)) continue;
                Vector3 push = direction.normalized * strength * dt;
                if (c.State == CharacterState.Normal && !c.Motor.IsGrounded) c.Motor.Velocity += direction.normalized * strength * 4f * dt;
                else if (c.State == CharacterState.Normal || c.State == CharacterState.Swinging) c.MoveExternal(c.Feet + push, true);
                Pushes++;
            }
        }

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            WorldBubble.ShowAlert(transform, duration, 1f);
            WorldBubble.Show(by.transform, IsGusting ? "Rafale en cours !" : $"Accalmie : {TimeToNextGust:0} s", by.Definition.color, duration);
        }

        public bool Threatens(Vector3 position, float horizon) => Contains(position) && (IsGusting || TimeToNextGust < horizon);
    }
}
