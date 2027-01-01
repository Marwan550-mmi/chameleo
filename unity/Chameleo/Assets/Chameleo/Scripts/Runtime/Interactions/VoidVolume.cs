using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>Vide : retour au point de contrôle.</summary>
    public class VoidVolume : MonoBehaviour
    {
        public Vector3 size = new Vector3(10f, 6f, 10f);

        void Update()
        {
            for (int i = ChameleonCharacter.All.Count - 1; i >= 0; i--)
            {
                var c = ChameleonCharacter.All[i];
                if (!c.IsRespawning && CharacterQuery.InBox(c.Feet, transform, size)) c.FallAndRespawn("vide", 0.6f);
            }
        }
    }
}
