using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Eau : un courant emporte le personnage tombé (il ne peut pas en sortir seul ; ses frères et sœurs le
    /// rattrapent à la langue) ; une eau calme le laisse flotter. Sans sauvetage, retour au point de contrôle.
    /// </summary>
    public class WaterVolume : MonoBehaviour, IStateOwner
    {
        public enum Mode { Current, Still }
        public Mode mode = Mode.Current;
        public Vector3 size = new Vector3(10f, 3f, 5f);
        public float surfaceY;
        public Vector3 flow = new Vector3(1.6f, 0f, 0f);
        [Tooltip("Petit contrôle du nageur (m/s)")] public float steer = 0.7f;
        [Tooltip("Distance gardée par rapport aux berges : impossible de remonter seul")] public float bankMargin = 1.1f;
        [Tooltip("Sans sauvetage : retour au point de contrôle (s). 0 = valeur commune des statistiques")] public float timeout;

        [Tooltip("Volume cylindrique (rayon = size.x / 2) au lieu d'une boîte")] public bool circular;

        public event Action<ChameleonCharacter> CharacterFell;
        readonly Dictionary<ChameleonCharacter, float> caught = new Dictionary<ChameleonCharacter, float>();
        /// <summary>Plaqué au bout du courant (souvent derrière des rochers, hors de portée de ses frères et sœurs) : depuis quand.</summary>
        readonly Dictionary<ChameleonCharacter, float> stuck = new Dictionary<ChameleonCharacter, float>();
        /// <summary>Secondes au bout du courant avant le retour à la berge (sans cela : toute l'attente commune, 30 s, sans se voir).</summary>
        public const float StuckReturn = 3f;
        /// <summary>Ce caméléon est au bout du courant : il va revenir seul sur la berge, inutile de courir le chercher derrière les rochers.</summary>
        public static bool ReturnsAlone(ChameleonCharacter c) => c && c.State == CharacterState.InWater && c.StateOwner is WaterVolume w && w.stuck.ContainsKey(c);
        public ICollection<ChameleonCharacter> Caught => caught.Keys;

        public bool Contains(Vector3 p)
        {
            if (!circular) return CharacterQuery.InBox(p, transform, size);
            Vector3 l = transform.InverseTransformPoint(p);
            return Mathf.Abs(l.y) <= size.y * 0.5f && new Vector2(l.x, l.z).magnitude <= size.x * 0.5f;
        }

        void OnEnable() => Registry<WaterVolume>.Add(this);
        void OnDisable() => Registry<WaterVolume>.Remove(this);

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var c in ChameleonCharacter.All.ToArray())
            {
                if (c.State == CharacterState.InWater && c.StateOwner == (object)this) { Carry(c, dt); continue; }
                if (c.IsRespawning || !Contains(c.Feet) || c.Feet.y > surfaceY - 0.12f) continue;
                if (c.State == CharacterState.Normal) Catch(c);
            }
        }

        public void Catch(ChameleonCharacter c)
        {
            c.Tongue.Cancel();
            if (!c.TrySetState(CharacterState.InWater, this)) return;
            caught[c] = Time.time;
            stuck.Remove(c);
            FxFactory.Burst(FxKind.Splash, new Vector3(c.Feet.x, surfaceY, c.Feet.z), Color.white);
            AudioManager.Play(Sfx.Splash, c.Center);
            if (mode == Mode.Current) WorldBubble.Say(c, GameText.Help, 2f);
            CharacterFell?.Invoke(c);
        }

        void Carry(ChameleonCharacter c, float dt)
        {
            if (!caught.ContainsKey(c)) caught[c] = Time.time;
            Vector3 p = c.Feet;
            if (mode == Mode.Current) p += flow * dt;
            p += CharacterMotor.InputToWorld(c.CurrentInput.move) * steer * dt;
            Vector3 l = transform.InverseTransformPoint(p);
            float hx = Mathf.Max(0f, size.x * 0.5f - bankMargin), hz = Mathf.Max(0f, size.z * 0.5f - bankMargin);
            if (circular)
            {
                var flat = Vector2.ClampMagnitude(new Vector2(l.x, l.z), hx);
                l.x = flat.x;
                l.z = flat.y;
            }
            else
            {
                Vector3 along = transform.InverseTransformDirection(flow);
                bool end = mode == Mode.Current && (Mathf.Abs(along.x) > 0.01f && l.x * Mathf.Sign(along.x) > hx || Mathf.Abs(along.z) > 0.01f && l.z * Mathf.Sign(along.z) > hz);
                if (!end) stuck.Remove(c);
                else if (!stuck.ContainsKey(c)) stuck[c] = Time.time;
                l.x = Mathf.Clamp(l.x, -hx, hx);
                l.z = Mathf.Clamp(l.z, -hz, hz);
            }
            p = transform.TransformPoint(l);
            p.y = surfaceY - 0.42f + Mathf.Sin(Time.time * 3f + c.GetInstanceID()) * 0.04f;
            c.MoveExternal(p, false);
            if (mode == Mode.Current && flow.sqrMagnitude > 0.01f)
                c.transform.rotation = Quaternion.Slerp(c.transform.rotation, Quaternion.LookRotation(-flow), dt * 2f);
            float limit = timeout > 0f ? timeout : c.Stats.waterRescueTimeout;
            if (Time.time - caught[c] > limit || stuck.TryGetValue(c, out float since) && Time.time - since > StuckReturn)
            {
                caught.Remove(c);
                stuck.Remove(c);
                c.ReleaseState(this);
                c.FallAndRespawn("eau", 0.2f);
            }
        }

        public void OnStateInterrupted(ChameleonCharacter character)
        {
            caught.Remove(character);
            stuck.Remove(character);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.5f, 1f, 0.25f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, size);
        }
    }
}
