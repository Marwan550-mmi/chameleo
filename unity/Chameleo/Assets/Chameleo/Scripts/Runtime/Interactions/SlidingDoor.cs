using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Porte ou passage qui coulisse quand on l'ouvre.</summary>
    public class SlidingDoor : MonoBehaviour
    {
        public Vector3 openOffset = Vector3.down * 3f;
        public float speed = 2f;
        public bool IsOpen { get; private set; }
        Vector3 closed;

        void Awake() => closed = transform.localPosition;
        public void SetOpen(bool open) => IsOpen = open;

        void Update()
        {
            Vector3 target = closed + (IsOpen ? openOffset : Vector3.zero);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, speed * Time.deltaTime);
        }
    }
}
