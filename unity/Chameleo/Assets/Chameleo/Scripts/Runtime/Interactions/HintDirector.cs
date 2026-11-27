using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Aide progressive d'un palier : le niveau monte avec le temps passé bloqué, les échecs et les révélations.
    /// Caléane révèle l'indice du niveau atteint : 1 discret, 2 plus clair, 3 explicite.
    /// </summary>
    public class HintDirector : MonoBehaviour
    {
        public float[] levelTimes = { 0f, 35f, 70f };
        public int[] levelFailures = { 0, 1, 3 };
        public bool Solved { get; set; }
        public int Failures { get; private set; }
        public int CurrentLevel { get; private set; } = 1;
        public float StartTime { get; private set; } = -1f;
        public int MaxLevel => levelTimes.Length;
        int revealsAtLevel;

        public void Begin()
        {
            if (StartTime < 0f) StartTime = Time.time;
        }

        public void AddFailure() => Failures++;

        public void OnHintRevealed(RevealHint hint)
        {
            revealsAtLevel++;
            if (revealsAtLevel >= 2 && CurrentLevel < MaxLevel) { CurrentLevel++; revealsAtLevel = 0; }
        }

        void Update()
        {
            if (Solved || StartTime < 0f) return;
            float t = Time.time - StartTime;
            int level = CurrentLevel;
            for (int i = 0; i < levelTimes.Length; i++)
                if (t >= levelTimes[i] || Failures >= levelFailures[i]) level = Mathf.Max(level, i + 1);
            if (level != CurrentLevel) { CurrentLevel = level; revealsAtLevel = 0; }
        }
    }
}
