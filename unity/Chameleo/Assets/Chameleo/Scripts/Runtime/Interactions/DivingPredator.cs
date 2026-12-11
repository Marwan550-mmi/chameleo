using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Prédateur plongeant (rapace de la map 4, « chose qui vit dans le noir » de la map 3) : il tourne au-dessus de la zone puis
    /// plonge sur un caméléon à découvert. Son ombre
    /// marque la cible juste avant le piqué (dès l'alerte si Caléa a utilisé sa Vigilance). Sont épargnés : les caméléons camouflés sous un abri, ceux qui s'écartent de l'ombre
    /// et ceux protégés par le bouclier de Caléon.
    /// </summary>
    public class DivingPredator : MonoBehaviour, IDanger
    {
        public Transform body;
        public Transform defaultImpact;
        public Vector3 areaCenter;
        public float areaRadius = 15f, impactRadius = 2.3f, shelterRadius = 2.6f;
        public Transform[] shelters = new Transform[0];
        public float period = 8f, warning = 1.8f, diveTime = 0.7f, phase = 3f, orbitRadius = 7f;
        public string dangerName = "Rapace", warningText = "Le rapace plonge !";
        [Tooltip("Facultatif : il ne chasse que jusqu'à la fin de ce palier, puis tourne au-dessus de son perchoir sans plonger " +
                 "(l'équipe qui attend au palier suivant n'est plus visée). Vide : il chasse toujours.")]
        public PuzzleZone activeDuring;

        /// <summary>Il chasse encore (pas de palier associé, ou palier pas encore réussi).</summary>
        public bool Hunting => !activeDuring || !activeDuring.IsComplete;

        /// <summary>Hors de son territoire : au-delà de la sortie de son palier (ceux qui l'ont franchie sont à l'abri).</summary>
        bool OutOfReach(ChameleonCharacter c) => activeDuring && activeDuring.IsPastExit(c);
        const float LateShadow = 0.9f;
        float revealedUntil;
        Vector3 target, perch;
        int chosenCycle = -1, struckCycle = -1;
        Transform shadow;
        public int Dives { get; private set; }
        public int Hits { get; private set; }

        float Cycle => Mathf.Repeat(Time.time + phase, period);
        int CycleIndex => Mathf.FloorToInt((Time.time + phase) / period);
        public bool IsDiving => Cycle >= period - diveTime;
        public bool IsWarning => !IsDiving && Cycle >= period - diveTime - warning;
        public float TimeToDive => IsDiving ? 0f : period - diveTime - Cycle;
        public Vector3 Target => target;

        public Vector3 DangerPosition => IsWarning || IsDiving ? target : areaCenter;
        public bool IsDangerActive => isActiveAndEnabled && Hunting;
        public string DangerLabel => dangerName;

        void OnEnable() => Registry<IDanger>.Add(this);
        void OnDisable() => Registry<IDanger>.Remove(this);

        void Start()
        {
            perch = body ? body.position : transform.position;
            target = defaultImpact ? defaultImpact.position : areaCenter;
            var s = new GameObject("Ombre_Rapace", typeof(MeshFilter), typeof(MeshRenderer));
            s.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Disc(1f, 32);
            s.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Unlit(new Color(0.05f, 0.02f, 0.08f, 0.55f));
            shadow = s.transform;
            shadow.gameObject.SetActive(false);
        }

        public bool IsHidden(ChameleonCharacter c)
        {
            if (!c.IsCamouflaged) return false;
            foreach (var s in shelters)
                if (s && Flat(c.Feet - s.position) <= shelterRadius) return true;
            return false;
        }

        void Update()
        {
            int cycle = CycleIndex;
            if (!Hunting || (!IsWarning && !IsDiving))
            {
                float a = Time.time * 0.6f;
                if (body) body.position = perch + new Vector3(Mathf.Cos(a), 0.15f * Mathf.Sin(a * 2f), Mathf.Sin(a)) * orbitRadius;
                if (body) body.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                shadow.gameObject.SetActive(false);
                return;
            }
            if (chosenCycle != cycle) { chosenCycle = cycle; ChooseTarget(); }
            // son ombre ne trahit la cible qu'au dernier moment ; la Vigilance de Caléa la montre dès le début de l'alerte
            shadow.gameObject.SetActive(IsDiving || TimeToDive < LateShadow || Time.time < revealedUntil);
            shadow.position = target + Vector3.up * 0.08f;
            float urgency = IsDiving ? 1f : 1f - TimeToDive / warning;
            shadow.localScale = Vector3.one * Mathf.Lerp(impactRadius * 0.4f, impactRadius, urgency);
            if (!IsDiving) return;
            float k = (Cycle - (period - diveTime)) / diveTime;
            if (body)
            {
                body.position = Vector3.Lerp(perch, target + Vector3.up * 0.6f, Mathf.Sin(k * Mathf.PI * 0.5f));
                body.rotation = Quaternion.LookRotation(target - perch);
            }
            if (k > 0.85f && struckCycle != cycle) { struckCycle = cycle; Strike(); }
        }

        void ChooseTarget()
        {
            ChameleonCharacter best = null;
            float bestD = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsRespawning || IsHidden(c) || OutOfReach(c) || Mathf.Abs(c.Feet.y - areaCenter.y) > 4f) continue;
                float d = Flat(c.Feet - areaCenter);
                if (d > areaRadius) continue;
                if (d < bestD) { bestD = d; best = c; }
            }
            target = best ? best.Feet : (defaultImpact ? defaultImpact.position : areaCenter);
            AudioManager.Play(Sfx.Alert, target, 0.7f);
        }

        void Strike()
        {
            Dives++;
            FxFactory.Burst(FxKind.Dust, target, new Color(0.9f, 0.85f, 0.7f), 1.6f);
            AudioManager.Play(Sfx.Hiss, target);
            foreach (var c in ChameleonCharacter.All.ToArray())
            {
                if (c.IsRespawning || IsHidden(c) || OutOfReach(c) || Flat(c.Feet - target) > impactRadius || Mathf.Abs(c.Feet.y - target.y) > 2f) continue;
                Hits++;
                c.ReceiveHit(new HitInfo { origin = target, source = "rapace", sendToCheckpoint = true });
            }
        }

        public void Anticipate(float duration, ChameleonCharacter by)
        {
            revealedUntil = Time.time + duration;
            WorldBubble.ShowAlert(shadow.gameObject.activeSelf ? shadow : transform, duration, 1.4f);
            WorldBubble.Say(by, IsWarning || IsDiving ? "Il plonge !" : $"Il plonge dans {TimeToDive:0} s", duration);
        }

        public bool Threatens(Vector3 position, float horizon) =>
            Hunting && (IsWarning || IsDiving || TimeToDive < horizon) && Flat(position - target) < impactRadius + 0.6f;

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
