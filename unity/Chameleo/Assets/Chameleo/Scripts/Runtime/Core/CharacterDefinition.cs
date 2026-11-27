using System;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Fiche d'un caméléon : identité, pouvoir spécial, profil et visuel (modèle remplaçable).</summary>
    [CreateAssetMenu(menuName = "Chaméléo/Personnage", fileName = "Character")]
    public class CharacterDefinition : ScriptableObject
    {
        public CharacterId id;
        public string displayName;
        public string title;
        [TextArea] public string personality;
        [TextArea] public string role;
        public Color color = Color.white;
        public PowerSettings power = new PowerSettings();
        public CharacterProfile profile;

        [Header("Visuel (remplaçable sans toucher au code)")]
        [Tooltip("Modèle importé (FBX). Vide = placeholder procédural.")] public GameObject modelPrefab;
        [Tooltip("Matériau du modèle")] public Material modelMaterial;
        public bool isPlaceholder;
        [Tooltip("Hauteur affichée (m)")] public float visualHeight = 1f;
        [Tooltip("Rotation du modèle autour de Y pour qu'il regarde vers l'avant")] public float visualYaw;
        [Tooltip("Clip joué quand le pouvoir est utilisé")] public string powerClip = "Magic";

        public string Hex => "#" + ColorUtility.ToHtmlStringRGB(color);
        public string PhoneKey => id.ToString().ToLowerInvariant();
    }
}
