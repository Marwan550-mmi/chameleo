using System;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Base commune aux quatre caméléons (Game Design officiel) et réglages techniques dérivés.</summary>
    [CreateAssetMenu(menuName = "Chaméléo/Statistiques communes", fileName = "CharacterStats")]
    public class CharacterStats : ScriptableObject
    {
        [Header("Base commune (Game Design officiel)")]
        [Tooltip("Vitesse de marche (m/s)")] public float walkSpeed = 4f;
        [Tooltip("Hauteur maximale de saut (m)")] public float jumpHeight = 1.5f;
        [Tooltip("Longueur maximale de saut à la vitesse de marche (m)")] public float jumpLength = 3f;
        [Tooltip("Portée maximale de la langue (m)")] public float tongueRange = 6f;

        [Header("Réglages techniques (décisions documentées dans UNITY_NOTES.md)")]
        [Tooltip("Vitesse conservée pendant le camouflage")] public float camouflageSpeedMultiplier = 0.6f;
        [Tooltip("Mise en vitesse au sol (m/s²) : pleine vitesse en ~0,17 s, un peu de poids sans perdre en réactivité")] public float groundAcceleration = 24f;
        [Tooltip("Freinage au sol (m/s²)")] public float groundDeceleration = 30f;
        public float airAcceleration = 30f;
        public float turnSpeed = 600f;
        public float coyoteTime = 0.1f;
        public float jumpBuffer = 0.12f;
        [Tooltip("Vitesse de la pointe de la langue (m/s)")] public float tongueLaunchSpeed = 28f;
        [Tooltip("Vitesse de traction de la langue (m/s)")] public float tonguePullSpeed = 7f;
        public float tongueCooldown = 0.35f;
        public float swingGravity = 18f;
        [Tooltip("Accélération d'aide au balancement (m/s²)")] public float swingAssist = 7f;
        [Tooltip("Durée sans sauvetage avant de réapparaître au point de contrôle (s)")] public float waterRescueTimeout = 30f;

        /// <summary>Durée d'un saut complet à plat : longueur / vitesse = 0,75 s.</summary>
        public float AirTime => jumpLength / walkSpeed;
        /// <summary>Gravité qui donne exactement la hauteur et la longueur officielles : 8h / T² ≈ 21,3 m/s².</summary>
        public float Gravity => 8f * jumpHeight / (AirTime * AirTime);
        /// <summary>Vitesse verticale d'impulsion : g·T/2 = 8 m/s.</summary>
        public float JumpVelocity => Gravity * AirTime * 0.5f;
    }
}
