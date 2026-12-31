using System;
using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Les orgues de cristal (palier 2) : quatre dalles, une par caméléon, chacune à sa couleur et devant l'orgue de la même couleur ; quand les
    /// quatre sont tenues en même temps, l'accord sonne et le cristal se fissure : Caléo peut le briser.
    /// </summary>
    public class ChordLock : MonoBehaviour
    {
        const float Hold = 0.5f, Resting = 0.12f, Singing = 0.67f;
        public PressurePlate[] plates = new PressurePlate[0];
        [Tooltip("Une orgue par dalle, dans le même ordre")] public Transform[] organs = new Transform[0];
        public BreakableCrystal crystal;

        public bool Solved { get; private set; }
        public int Held { get; private set; }
        public event Action Opened;
        Renderer[][] pipes = new Renderer[0][];
        Renderer[] crystalParts = new Renderer[0];
        float heldFor;

        void Awake()
        {
            pipes = Array.ConvertAll(organs, o => o ? o.GetComponentsInChildren<Renderer>() : new Renderer[0]);
            crystalParts = crystal.GetComponentsInChildren<Renderer>();
            crystal.locked = !Solved;
            foreach (var p in plates) p.Pressed += _ => { if (!Solved) AudioManager.Play(Sfx.Ring, p.transform.position, 0.6f); };
        }

        void Update()
        {
            Held = 0;
            for (int i = 0; i < plates.Length; i++)
            {
                bool on = Solved || plates[i].IsPressed;
                if (plates[i].IsPressed) Held++;
                if (i >= pipes.Length) continue;
                foreach (var r in pipes[i]) if (r) MaterialLibrary.SetEmission(r, r.sharedMaterial.GetColor("_BaseColor") * (on ? Singing : Resting));
            }
            if (Solved)
            {
                // il bat en orange : à Caléo
                if (!crystal.IsBroken)
                    foreach (var r in crystalParts) if (r) MaterialLibrary.SetEmission(r, crystal.color * (0.35f + 0.25f * Mathf.Sin(Time.time * 4f)));
                return;
            }
            heldFor = Held >= plates.Length ? heldFor + Time.deltaTime : 0f;
            if (heldFor >= Hold) Open(true);
        }

        public void Open(bool show)
        {
            if (Solved) return;
            Solved = true;
            crystal.locked = false;
            if (show)
            {
                AudioManager.Play(Sfx.Charge, crystal.transform.position, 0.6f);
                AudioManager.Play(Sfx.Crack, crystal.transform.position);
                GroupCamera.Shake(0.1f, 0.3f);
                FxFactory.Burst(FxKind.Sparkle, crystal.transform.position + Vector3.up * 1.4f, crystal.color, 1.8f);
            }
            Opened?.Invoke();
        }
    }
}
