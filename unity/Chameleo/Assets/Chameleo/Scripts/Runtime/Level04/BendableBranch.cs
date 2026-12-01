using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Branche flexible : seule la langue de Caléo (Force) peut l'abaisser ; elle devient une rampe vers l'arbre suivant.</summary>
    public class BendableBranch : MonoBehaviour, ITongueTarget, ITongueReactive
    {
        public Transform branch, tip;
        public Quaternion loweredRotation;
        public float duration = 1.2f;
        [Tooltip("Passerelle praticable activée quand la branche est abaissée")] public Collider walkway;
        [Tooltip("Collisions du feuillage de la branche, retirées une fois abaissée")] public Collider[] foliage = new Collider[0];
        public bool IsLowered { get; private set; }
        bool moving;
        float hintUntil;

        public Transform TargetTransform => tip ? tip : transform;
        public Vector3 AttachPoint => tip ? tip.position : transform.position;
        public TongueTargetKind TargetKind => TongueTargetKind.Lever;
        public bool CanBeTargetedBy(ChameleonCharacter c) => !IsLowered && !moving;

        void OnEnable() => Registry<ITongueTarget>.Add(this);
        void OnDisable() => Registry<ITongueTarget>.Remove(this);

        public void OnTongueAttached(TongueAbility tongue)
        {
            if (tongue.Owner.Id != CharacterId.Caleo)
            {
                if (Time.time > hintUntil) { WorldBubble.Show(tongue.Owner.transform, "Trop lourde… il faut la Force de Caléo", Color.white, 2.2f); hintUntil = Time.time + 4f; }
                return;
            }
            StartCoroutine(Lower());
        }

        System.Collections.IEnumerator Lower()
        {
            moving = true;
            AudioManager.Play(Sfx.Force, AttachPoint);
            Quaternion start = branch.rotation;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                branch.rotation = Quaternion.Slerp(start, loweredRotation, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            branch.rotation = loweredRotation;
            OpenWalkway();
            Physics.SyncTransforms();
            moving = false;
            IsLowered = true;
            GameEvents.Notify("Caléo abaisse la branche : la voie vers l'arbre suivant est ouverte !", new Color(1f, 0.6f, 0.2f));
        }

        public void ForceLower() { branch.rotation = loweredRotation; OpenWalkway(); IsLowered = true; Physics.SyncTransforms(); }

        void Start() { if (walkway) walkway.enabled = false; }

        void OpenWalkway()
        {
            if (walkway) walkway.enabled = true;
            foreach (var c in foliage) if (c) c.enabled = false;
        }
        public void OnTongueReleased(TongueAbility tongue) { }
        public bool RequestRelease(TongueAbility tongue) => true;
    }
}
