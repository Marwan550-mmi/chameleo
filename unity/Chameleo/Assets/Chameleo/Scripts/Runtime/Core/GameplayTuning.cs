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
        public const float CameraMaxZoom = 1.7f;                    // limite du cadrage (décembre 2026) : le groupe tient dans l'image sans recul excessif
        /// <summary>Recul supplémentaire par mètre de rayon coopératif ajouté par une énigme qui demande de s'écarter.</summary>
        public const float CameraZoomPerSpread = 0.04f;
        /// <summary>Recul ajouté tant qu'un caméléon pousse contre le bord de l'image (le cadre s'ouvre devant lui, sans à-coup).</summary>
        public const float CameraEdgePush = 0.25f;
        /// <summary>Distance (m, au sol) au centre du groupe au-delà de laquelle un caméléon est « éloigné » : la caméra ne le suit plus.</summary>
        public const float CameraLeash = 10f;
        /// <summary>Marge (m) au-delà du rayon coopératif avant qu'un caméléon ne sorte du cadrage (cas extrêmes : catapulte, chute).</summary>
        public const float CameraLeashMargin = 4f;
        /// <summary>Vitesse maximale du recul (×/s) : jamais de dézoom brutal ; le rapprochement est plus lent encore.</summary>
        public const float CameraZoomOutRate = 0.45f, CameraZoomInRate = 0.25f;
        /// <summary>Recul maximal par seconde quand quelqu'un est déjà hors du cadre (rattrapage progressif, jamais un saut d'image).</summary>
        public const float CameraZoomCatchUpRate = 1.6f;
        /// <summary>Hauteur maximale prise en compte au-dessus du sol du groupe (catapulte, tyrolienne, saut) : la caméra ne s'envole pas.</summary>
        public const float CameraMaxLift = 3f;
        /// <summary>Un joueur humain éloigné depuis ce temps reçoit une indication discrète (écran et téléphone).</summary>
        public const float StragglerNotice = 3f;

        /// <summary>Le recul ne change que si la situation le demande vraiment : écart minimal avant d'ouvrir ou de resserrer le cadre,
        /// et temps pendant lequel un cadre plus serré doit suffire avant de s'en rapprocher (plus long si quelqu'un poussait le bord).</summary>
        public const float CameraOutDeadZone = 0.03f, CameraInDeadZone = 0.14f, CameraInDelay = 1.4f, CameraInDelayAfterPush = 3f;
        /// <summary>Un caméléon éloigné ne revient dans le cadrage qu'à cette part de la distance qui l'en a fait sortir (pas de va-et-vient).</summary>
        public const float CameraRejoinShare = 0.85f;
        /// <summary>Un joueur retenu au bord depuis ce temps par un retardataire immobile est libéré (s).</summary>
        public const float CameraReleaseDelay = 2f;
        /// <summary>Même joueur retenu, mais par des bots arrivés devant lui : ils quittent l'image après ce temps de poussée (s).</summary>
        public const float CameraReleaseAheadDelay = 3f;
        /// <summary>Joueur renvoyé loin derrière : l'image s'élargit jusqu'à lui en douceur (recul par seconde, vitesse du centre en m/s, recul
        /// accordé en plus du maximum), pendant ce temps au plus (s) et tant que cela ne freine personne devant.</summary>
        public const float CameraArrivalZoomRate = 0.32f, CameraArrivalSpeed = 4.4f, CameraArrivalSmooth = 0.8f, CameraArrivalZoom = 0.15f, CameraArrivalTime = 20f;
        /// <summary>Celui qui remonte ne rentre dans le cadre commun que si cela ne recule presque plus l'image des autres.</summary>
        public const float CameraRejoinZoom = 0.12f;
        /// <summary>Joueur sans commande depuis ce temps alors qu'un autre l'attend à la sortie : relayé par un bot (s).</summary>
        public const float AutoPilotDelay = 30f;
        /// <summary>Même relais sans attendre la sortie : son pouvoir (ou sa présence à la finale) peut manquer à des joueurs actifs (s).</summary>
        public const float AutoPilotAbsentDelay = 60f, ActivePlayerIdle = 10f;
        /// <summary>Tous les joueurs sont sortis du palier : les bots restés derrière les rejoignent après ce temps (s).</summary>
        public const float BotCatchUpDelay = 8f;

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
        /// <summary>Joueur tombé dans un creux du décor, ou coincé entre deux rochers sans pouvoir sauter : temps avant d'être ramené au dernier endroit sûr (StuckRescue).</summary>
        public const float PitDelay = 4f, WedgedDelay = 2f;
        public const float PushDistance = 2.4f, PushHeight = 1.3f, PushDuration = 0.45f, PushAllyCooldown = 2f;
        // ---------------------------------------------------------------- coopération : bousculade et laisse (CoopGroup)
        /// <summary>Vitesse (m/s) à laquelle un caméléon poussé avance ; séparation de deux caméléons arrêtés l'un dans l'autre.</summary>
        public const float CoopBodyPushSpeed = 1.8f, CoopSeparateSpeed = 1.2f;
        /// <summary>Marge (m) de sol sûr exigée devant un caméléon poussé : jamais de chute sur un simple contact.</summary>
        public const float CoopEdgeMargin = 0.35f;
        /// <summary>La laisse commence à freiner à cette part du rayon coopératif (et bloque l'éloignement au rayon).</summary>
        public const float CoopSoftShare = 0.65f;
        /// <summary>Retour progressif : au-delà du rayon + marge (m), immobile depuis ce délai (s), marche à cette allure (0..1).</summary>
        public const float CoopReturnMargin = 3f, CoopReturnDelay = 4f, CoopReturnPace = 0.75f;

        // ---------------------------------------------------------------- téléphones : vibrations (ms) et cadence des messages
        public static readonly int[] VibrateLight = { 15 }, VibrateMedium = { 40 }, VibrateStrong = { 70, 50, 90 };
        /// <summary>Écart minimal entre deux retours envoyés au même téléphone (s) et délai avant de répéter le même message.</summary>
        public const float PhoneFeedbackGap = 0.45f, PhoneSameMessage = 4f;
    }
}
