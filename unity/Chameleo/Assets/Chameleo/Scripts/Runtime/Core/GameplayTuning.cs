namespace Chameleo
{
    /// <summary>
    /// Réglages d'équilibrage centralisés (polissage de décembre 2026) : caméra de groupe, camouflage à énergie, poussée de Caléo,
    /// sauvetage à la langue et retours sur les téléphones. Un seul endroit à modifier pour régler les sensations.
    /// </summary>
    public static class GameplayTuning
    {
        // ---------------------------------------------------------------- caméra de groupe
        /// <summary>Recul maximal : au-delà, un joueur isolé n'impose plus de dézoom (avant : ×2,2).</summary>
        /// <summary>Anticipation de la caméra : avance du cadrage = vitesse du groupe × ce temps (s), plafonnée à CameraLeadMax (m).</summary>
        public const float CameraLookAhead = 0.35f, CameraLeadMax = 2f;
        public const float CameraMaxZoom = 1.6f;
        /// <summary>Distance (m, au sol) au centre du groupe au-delà de laquelle un caméléon est « éloigné » : la caméra ne le suit plus.</summary>
        public const float CameraLeash = 10f;
        /// <summary>Vitesse maximale du recul (×/s) : jamais de dézoom brutal ; le rapprochement est plus lent encore.</summary>
        public const float CameraZoomOutRate = 0.45f, CameraZoomInRate = 0.25f;
        /// <summary>Hauteur maximale prise en compte au-dessus du sol du groupe (catapulte, tyrolienne, saut) : la caméra ne s'envole pas.</summary>
        public const float CameraMaxLift = 3f;
        /// <summary>Un joueur humain éloigné depuis ce temps reçoit une indication discrète (écran et téléphone).</summary>
        public const float StragglerNotice = 3f;

        // ---------------------------------------------------------------- camouflage
        /// <summary>Durée du camouflage avec une jauge pleine (s), délai avant recharge (s), recharge complète (s).</summary>
        public const float CamouflageCapacity = 9f, CamouflageRechargeDelay = 0.9f, CamouflageRechargeTime = 4.5f;
        /// <summary>Jauge épuisée : il faut revenir à ce niveau pour se camoufler de nouveau (pas d'activations répétées).</summary>
        public const float CamouflageReactivate = 0.3f;
        /// <summary>Seuil « presque épuisé » (clignotement, message sur la manette).</summary>
        public const float CamouflageLow = 0.25f;

        // ---------------------------------------------------------------- poussée d'un camarade par Caléo (Force)
        /// <summary>Temps immobile sur un appui précaire avant d'être « isolé » (secours possible, message d'aide).</summary>
        public const float StrandedDelay = 2.5f;
        public const float PushDistance = 2.4f, PushHeight = 1.3f, PushDuration = 0.45f, PushAllyCooldown = 2f;

        // ---------------------------------------------------------------- téléphones : vibrations (ms) et cadence des messages
        public static readonly int[] VibrateLight = { 15 }, VibrateMedium = { 40 }, VibrateStrong = { 70, 50, 90 };
        /// <summary>Écart minimal entre deux retours envoyés au même téléphone (s) et délai avant de répéter le même message.</summary>
        public const float PhoneFeedbackGap = 0.45f, PhoneSameMessage = 4f;
    }
}
