using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level04
{
    /// <summary>Catapulte : Caléo (Force, au contact du levier) propulse les caméléons posés sur la branche jusqu'à l'arbre suivant.</summary>
    public class Catapult : MonoBehaviour, IForceInteractable, IStateOwner
    {
        public Vector3 bedSize = new Vector3(2.4f, 2.5f, 5f);
        public Transform bed, arrival, arm;
        public Collider lever;
        public float flightTime = 1.5f, arcHeight = 7f;
        public int Launched { get; private set; }
        bool launching;

        public bool IsForceAvailable => !launching;
        public Vector3 ClosestPoint(Vector3 from) => lever ? lever.ClosestPoint(from) : transform.position;
        void OnEnable() => Registry<IForceInteractable>.Add(this);
        void OnDisable() => Registry<IForceInteractable>.Remove(this);

        public List<ChameleonCharacter> Riders(ChameleonCharacter except)
        {
            var list = new List<ChameleonCharacter>();
            foreach (var c in ChameleonCharacter.All)
                if (c != except && !c.IsRespawning && c.State == CharacterState.Normal && CharacterQuery.InBox(c.Feet, bed, bedSize)) list.Add(c);
            return list;
        }

        public bool ApplyForce(ChameleonCharacter by, Vector3 direction)
        {
            if (by.Id != CharacterId.Caleo || launching) return false;
            var riders = Riders(by);
            if (riders.Count == 0) { CaleaGuide.Say("catapulte-vide", "Montez d'abord sur la catapulte !", GuideKind.Tip, null, 15f); return false; }
            StartCoroutine(Launch(riders));
            return true;
        }

        IEnumerator Launch(List<ChameleonCharacter> riders)
        {
            launching = true;
            AudioManager.Play(Sfx.Force, transform.position);
            if (arm) StartCoroutine(Flick());
            var starts = new List<Vector3>();
            var goals = new List<Vector3>();
            foreach (var r in riders)
            {
                r.ForceState(CharacterState.Scripted, this);
                starts.Add(r.Feet);
                goals.Add(Landing(arrival.position + PuzzleZone.Formation(r) * 0.8f));
            }
            for (float t = 0f; t < flightTime; t += Time.deltaTime)
            {
                float k = t / flightTime;
                for (int i = 0; i < riders.Count; i++)
                {
                    if (riders[i].StateOwner != (object)this) continue;
                    riders[i].MoveExternal(Vector3.Lerp(starts[i], goals[i], k) + Vector3.up * arcHeight * 4f * k * (1f - k), false);
                }
                yield return null;
            }
            foreach (var r in riders)
            {
                if (r.StateOwner != (object)this) continue;
                r.ReleaseState(this);
                r.Motor.ResetMotion(r.Feet);
                Launched++;
                FxFactory.Burst(FxKind.Leaves, r.Center, new Color(0.4f, 0.7f, 0.3f));
                FxFactory.Burst(FxKind.Dust, r.Feet, new Color(0.85f, 0.75f, 0.6f), 0.9f);   // atterrissage net : poussière, son, vibration
                AudioManager.Play(Sfx.Land, r.Feet);
                PhoneFeedback.Send(r, PhoneFeedback.Strength.Medium, "Atterrissage", PhoneFeedback.Ok, true);
            }
            GroupCamera.Shake(0.1f, 0.2f);
            AffectionGauge.Add(3f * riders.Count, ChameleonCharacter.Find(CharacterId.Caleo));
            launching = false;
        }

        /// <summary>Point d'arrivée recalé sur le sol navigable le plus proche : jamais au bord de la plateforme.</summary>
        static Vector3 Landing(Vector3 wanted)
        {
            return UnityEngine.AI.NavMesh.SamplePosition(wanted, out var hit, 1.6f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : wanted;
        }

        IEnumerator Flick()
        {
            Quaternion rest = arm.localRotation;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                arm.localRotation = rest * Quaternion.Euler(-35f * Mathf.Sin(t / 0.6f * Mathf.PI), 0f, 0f);
                yield return null;
            }
            arm.localRotation = rest;
        }

        public void OnStateInterrupted(ChameleonCharacter character) { }
    }
}
