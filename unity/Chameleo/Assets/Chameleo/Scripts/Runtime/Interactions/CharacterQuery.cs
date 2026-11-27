using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Requêtes communes sur les personnages.</summary>
    public static class CharacterQuery
    {
        public static bool StandsOn(ChameleonCharacter c, Transform surface)
        {
            var g = c.Motor.GroundCollider;
            return c.Motor.IsGrounded && g && g.transform.IsChildOf(surface);
        }

        public static bool InBox(Vector3 p, Transform box, Vector3 size)
        {
            Vector3 l = box.InverseTransformPoint(p);
            return Mathf.Abs(l.x) <= size.x * 0.5f && Mathf.Abs(l.y) <= size.y * 0.5f && Mathf.Abs(l.z) <= size.z * 0.5f;
        }

        public static IEnumerable<ChameleonCharacter> Active()
        {
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning) yield return c;
        }
    }
}
