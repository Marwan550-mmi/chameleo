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
            foreach (var c in ChameleonCharacter.All.ToArray())
                if (!c.IsRespawning && CharacterQuery.InBox(c.Feet, transform, size)) c.FallAndRespawn("vide", 0.6f);
        }
    }
}
