using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Objet qui réagit à la Force de Caléo (rondin, bloc lourd, cristal, levier lourd).</summary>
    public interface IForceInteractable
    {
        bool IsForceAvailable { get; }
        Vector3 ClosestPoint(Vector3 from);
        /// <summary>Retourne vrai si l'objet a réagi.</summary>
        bool ApplyForce(ChameleonCharacter by, Vector3 direction);
    }

    /// <summary>Ligne sur laquelle un caméléon peut s'accrocher (tyrolienne).</summary>
    public interface IBoardable
    {
        bool TryBoard(ChameleonCharacter character);
    }

    /// <summary>Indice que Caléane peut faire briller (jamais la solution complète).</summary>
    public interface IRevealable
    {
        Vector3 RevealPosition { get; }
        bool IsRevealRelevant { get; }
        int RevealPriority { get; }
        void Reveal(float duration, ChameleonCharacter by);
    }

    /// <summary>Chemin endormi, invisible tant que la Vigilance de Caléa ne l'a pas éveillé (sentier obscur).</summary>
    public interface IHiddenPath
    {
        /// <summary>Endormi, et utile à quelqu'un près de ce point.</summary>
        bool IsDormantNear(Vector3 position, float range);
        void Awaken(float duration, ChameleonCharacter by);
    }

    /// <summary>Danger que l'équipe doit toujours voir : le décor qui le cache à la caméra s'estompe.</summary>
    public interface IMustBeSeen
    {
        bool ShouldBeSeen { get; }
    }

    /// <summary>Danger qui s'annonce lui-même dans le décor (bulles, remous) : la Vigilance l'avance, sans anneau, pastille ni message en plus.</summary>
    public interface ISelfAnnounced { }

    /// <summary>Danger signalé par Caléa (ennemi, plateforme fragile, piège).</summary>
    public interface IDanger
    {
        Vector3 DangerPosition { get; }
        bool IsDangerActive { get; }
        string DangerLabel { get; }
        void Anticipate(float duration, ChameleonCharacter by);
        /// <summary>Vrai si le danger menace ce point dans les prochaines secondes (bots, bouclier).</summary>
        bool Threatens(Vector3 position, float horizon);
    }
}
