using System;
using System.Collections;
using System.Collections.Generic;
using Chameleo.Canopee;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Archipel
{
    /// <summary>Un nuage-mouton : il broute, s'écarte de qui s'approche, et sautille jusqu'au vide quand on le mène à l'arche.</summary>
    public class MoutonNuage : MonoBehaviour
    {
        public enum Etat { Cache, Pre, Saute, Nuage }
        const float Fear = 2.9f, MaxSpeed = 3.1f, Calm = 6f, GateCall = 4.2f, Hop = 0.2f, StuckAfter = 2.2f, RimFear = 2.2f;

        public RevealPoint veil;
        [Tooltip("Ses agneaux : ils le suivent partout, pour la joie du troupeau (aucun rôle dans le jeu)")] public Transform[] lambs = Array.Empty<Transform>();
        const float Size = 1.2f, LambSize = 0.62f;
        Vector3[] lambSpeed;
        float[] lambPhase;
        Renderer[][] lambSkin;
        public Etat State { get; set; } = Etat.Pre;
        public bool Roams => State == Etat.Pre;
        Vector3 velocity, home, wander;
        float nextWander, phase, stuck, nextBleat, jumpUntil = -1f;
        Renderer[] renderers;

        void Awake()
        {
            home = transform.position;
            phase = UnityEngine.Random.value * 6f;
            renderers = GetComponentsInChildren<Renderer>(true);
            lambSpeed = new Vector3[lambs.Length];
            lambPhase = Array.ConvertAll(lambs, _ => UnityEngine.Random.value * 6f);
            lambSkin = Array.ConvertAll(lambs, l => l.GetComponentsInChildren<Renderer>(true));
            for (int i = 0; i < lambs.Length; i++) lambs[i].position = LambPlace(i);
        }

        Vector3 LambPlace(int i) => transform.position + Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * new Vector3(i % 2 == 0 ? -0.85f : 0.8f, 0f, i % 2 == 0 ? -0.75f : -1.15f);

        /// <summary>Les agneaux trottinent derrière leur mère, avec un temps de retard.</summary>
        void LateUpdate()
        {
            if (State == Etat.Cache || State == Etat.Nuage) return;
            for (int i = 0; i < lambs.Length; i++)
            {
                var l = lambs[i];
                Vector3 was = l.position, at = Vector3.SmoothDamp(new Vector3(was.x, was.y - LambUp(i), was.z), LambPlace(i), ref lambSpeed[i], 0.3f + 0.14f * i);
                Vector3 flat = Vector3.ProjectOnPlane(lambSpeed[i], Vector3.up);
                lambPhase[i] += Time.deltaTime * (1.4f + flat.magnitude * 6f);
                trot[i] = Mathf.Clamp01(flat.magnitude / 0.8f);
                l.position = at + Vector3.up * LambUp(i);
                if (flat.magnitude > 0.2f) l.rotation = Quaternion.RotateTowards(l.rotation, Quaternion.LookRotation(flat), 540f * Time.deltaTime);
                l.localScale = Vector3.one * (LambSize * (1f + 0.03f * Mathf.Sin(Time.time * 2.9f + i)));
            }
        }

        readonly float[] trot = new float[4];
        float LambUp(int i) => Mathf.Abs(Mathf.Sin(lambPhase[i])) * 0.24f * trot[i];

        public void Show(bool on)
        {
            Cue.Show(renderers, on);
            for (int i = 0; i < lambs.Length; i++)
            {
                Cue.Show(lambSkin[i], on);
                if (on) lambs[i].position = LambPlace(i);
                else if (Time.timeSinceLevelLoad > 1f) FxFactory.Burst(FxKind.Mist, lambs[i].position + Vector3.up * 0.3f, Color.white, 0.6f);      // petits nuages qui s'envolent
            }
        }

        /// <summary>Un pas de troupeau : peur des caméléons proches, envie de l'arche quand elle est tout près, jamais par-dessus le bord.</summary>
        /// <param name="call">0 : il broute ; 1 : l'arche l'appelle, il y va tout seul (personne n'avance depuis longtemps).</param>
        public void Graze(Transform gate, float dt, float call)
        {
            Vector3 p = transform.position, push = Vector3.zero;
            float nearest = 99f;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning || Mathf.Abs(c.Feet.y - p.y) > 2f) continue;
                Vector3 away = Vector3.ProjectOnPlane(p - c.Feet, Vector3.up);
                float d = away.magnitude;
                nearest = Mathf.Min(nearest, d);
                if (d > Fear) continue;
                push += (d > 0.05f ? away / d : Vector3.right) * Mathf.Pow(1f - d / Fear, 0.7f) * (c.IsCamouflaged ? 1.2f : 4.6f);
            }
            Vector3 toGate = Vector3.ProjectOnPlane(gate.position - p, Vector3.up);
            if (toGate.magnitude < GateCall) push += toGate.normalized * (push.sqrMagnitude > 0.01f ? 2.4f : 1f);           // tout près, l'arche l'attire toute seule
            if (Vector3.Dot(push, toGate) > 0f) push = Vector3.Lerp(push, toGate.normalized * push.magnitude, 0.38f);   // poussé à peu près du bon côté, il trouve l'arche
            if (toGate.magnitude > GateCall && NavMesh.FindClosestEdge(Flat(p), out var rim, NavMesh.AllAreas) && rim.distance < RimFear)                 // jamais collé au vide, où nul ne passe derrière lui
                push += Vector3.ProjectOnPlane(home - p, Vector3.up).normalized * ((1f - rim.distance / RimFear) * (nearest < Fear ? 2.2f : 1.1f));
            push += toGate.normalized * (1.3f * call);
            if (Time.time > nextWander)
            {
                nextWander = Time.time + UnityEngine.Random.Range(1.8f, 4f);
                wander = UnityEngine.Random.value < 0.45f ? Vector3.zero : Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * 0.45f;
                if (Cue.Flat(p, home) > 3.5f) wander = Vector3.ProjectOnPlane(home - p, Vector3.up).normalized * 0.4f;
            }
            Vector3 want = push.sqrMagnitude > 0.02f ? Vector3.ClampMagnitude(push, MaxSpeed) : wander;
            velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-Calm * dt));
            Vector3 next = p + velocity * dt;
            if (NavMesh.Raycast(Flat(p), Flat(next), out var hit, NavMesh.AllAreas))
            {
                velocity = Vector3.ProjectOnPlane(velocity, hit.normal) * 0.9f;                 // il longe le bord
                next = new Vector3(hit.position.x, p.y, hit.position.z) + hit.normal * 0.02f;
                if (push.sqrMagnitude > 0.5f) stuck += dt;
            }
            else stuck = Mathf.Max(0f, stuck - dt * 0.5f);
            transform.position = new Vector3(next.x, home.y, next.z);
            Gait(dt);
            if (push.sqrMagnitude > 3f && Time.time > nextBleat)
            {
                nextBleat = Time.time + UnityEngine.Random.Range(1.4f, 3f);
                AudioManager.Play(Sfx.Click, transform.position, 0.3f);
                FxFactory.Burst(FxKind.Bubbles, transform.position + Vector3.up * 0.8f, Color.white, 0.5f);
            }
            if (stuck < StuckAfter) return;
            stuck = 0f;                                                                          // acculé au bord : il saute par-dessus tout le monde
            StartCoroutine(Leap(home));
        }

        static Vector3 Flat(Vector3 v) => NavMesh.SamplePosition(v, out var h, 1.2f, NavMesh.AllAreas) ? h.position : v;

        void Gait(float dt)
        {
            float speed = velocity.magnitude;
            phase += dt * (2f + speed * 4.2f);
            float up = Mathf.Abs(Mathf.Sin(phase)) * Hop * Mathf.Clamp01(speed / 1.2f);
            transform.position += Vector3.up * up;
            if (speed > 0.25f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(velocity), 420f * dt);
            transform.localScale = new Vector3(1f + up * 0.25f, 1f - up * 0.3f + 0.02f * Mathf.Sin(Time.time * 2.3f + phase * 0.1f), 1f) * Size;
        }

        IEnumerator Leap(Vector3 to)
        {
            State = Etat.Saute;
            AudioManager.Play(Sfx.Jump, transform.position, 0.6f);
            Vector3 from = new Vector3(transform.position.x, home.y, transform.position.z);
            yield return Cue.Over(0.9f, k => transform.position = Vector3.Lerp(from, to, k) + Vector3.up * (4f * k * (1f - k) * 2.6f));
            velocity = Vector3.zero;
            State = Etat.Pre;
        }

        /// <summary>De marche en marche au-dessus du vide, puis il gonfle et devient nuage.</summary>
        public IEnumerator Become(Vector3 gate, IReadOnlyList<Vector3> steps, Action done)
        {
            State = Etat.Saute;
            AudioManager.Play(Sfx.Success, transform.position, 0.6f);
            Vector3 from = new Vector3(transform.position.x, home.y, transform.position.z);
            var route = new List<Vector3> { gate };
            route.AddRange(steps);
            foreach (var to in route)
            {
                Vector3 a = from, b = to;
                transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(b - a, Vector3.up) + Vector3.forward * 0.01f);
                yield return Cue.Over(0.34f, k => transform.position = Vector3.Lerp(a, b, k) + Vector3.up * (4f * k * (1f - k) * 0.9f));
                AudioManager.Play(Sfx.Land, b, 0.3f);
                from = b;
            }
            yield return Cue.Over(0.3f, k => transform.localScale = Vector3.one * (Size + 0.6f * k));
            FxFactory.Burst(FxKind.Mist, transform.position + Vector3.up * 0.4f, Color.white, 1.4f);
            Show(false);
            State = Etat.Nuage;
            done();
        }
    }
}
