using System;
using System.Collections;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Pont-levis (map 1) : dressé au repos, il s'abaisse au-dessus du vide quand on actionne son levier.
    /// Le tablier (collision) n'existe qu'une fois le pont abaissé ; dressé, le pont est un mur (on le contourne, on ne le traverse pas).</summary>
    public class Drawbridge : MonoBehaviour
    {
        public Transform leaf;
        [Tooltip("Rotation (monde) qui fait passer le pont de dressé à abaissé, autour de sa charnière")] public Vector3 lowerEuler = new Vector3(90f, 0f, 0f);
        public float lowerTime = 1.3f;
        public Collider deck;
        [Tooltip("Mur invisible à la mesure du pont dressé : personne ne le traverse ; ôté dès que le pont s'abaisse")] public Collider raisedBlock;
        public bool IsDown { get; private set; }
        public event Action Lowered;
        bool moving, started;
        Quaternion up;

        void Start() => Init();

        void Init()
        {
            if (started) return;
            started = true;
            if (leaf) up = leaf.rotation;
            if (deck && !IsDown) deck.enabled = false;
            if (raisedBlock) raisedBlock.enabled = !IsDown;
        }

        public void Lower()
        {
            Init();
            if (IsDown || moving) return;
            if (raisedBlock) raisedBlock.enabled = false;                       // le pont bascule : plus de mur à sa place
            StartCoroutine(Animate());
        }

        IEnumerator Animate()
        {
            moving = true;
            AudioManager.Play(Sfx.LogRoll, transform.position);
            Quaternion down = Quaternion.Euler(lowerEuler) * up;
            for (float t = 0f; t < lowerTime; t += Time.deltaTime)
            {
                float k = t / lowerTime;
                if (leaf) leaf.rotation = Quaternion.Slerp(up, down, k * k);          // chute qui accélère
                yield return null;
            }
            Finish();
            AudioManager.Play(Sfx.Land, transform.position, 0.9f);
            FxFactory.Opened(leaf ? leaf.position : transform.position, UITheme.Success);
        }

        void Finish()
        {
            if (leaf) leaf.rotation = Quaternion.Euler(lowerEuler) * up;
            if (deck) deck.enabled = true;
            if (raisedBlock) raisedBlock.enabled = false;
            moving = false;
            IsDown = true;
            Lowered?.Invoke();
        }

        public void ForceDown()
        {
            Init();
            StopAllCoroutines();
            Finish();
        }
    }
}
