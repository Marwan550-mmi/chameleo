using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Quatre points d'apparition (départ ou point de contrôle d'un palier).</summary>
    public class SpawnGroup : MonoBehaviour
    {
        public Transform[] points = new Transform[0];

        public Pose GetPose(int index)
        {
            if (points == null || points.Length == 0) return new Pose(transform.position, transform.rotation);
            var p = points[Mathf.Abs(index) % points.Length];
            return new Pose(p.position + Vector3.up * 0.05f, p.rotation);
        }
    }
}
