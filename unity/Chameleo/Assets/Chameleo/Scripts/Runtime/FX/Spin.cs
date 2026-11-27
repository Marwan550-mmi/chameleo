using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    public class Spin : MonoBehaviour
    {
        public float speed = 30f;
        public Vector3 axis = Vector3.up;
        void Update() => transform.Rotate(axis, speed * Time.deltaTime, Space.Self);
    }
}
