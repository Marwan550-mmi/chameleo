using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caméra de groupe pour la télévision (16:9) : plongée d'environ 55° (décalage validé dans Blender : 12 m en
    /// arrière, 17 m au-dessus), recul automatique pour garder le groupe dans une marge de 7 % de l'écran, et effacement
    /// des décors qui masqueraient un personnage (OcclusionFader).
    /// Polissage de décembre 2026 : centre pondéré (un joueur humain compte triple : on ne perd pas de vue son caméléon),
    /// caméléons éloignés de plus de <see cref="GameplayTuning.CameraLeash"/> m exclus du cadrage (une flèche les signale),
    /// recul plafonné (<see cref="GameplayTuning.CameraMaxZoom"/>) et à vitesse limitée, hauteur plafonnée pendant les sauts,
    /// catapultes et tyroliennes, petite secousse pour la Force de Caléo.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class GroupCamera : MonoBehaviour
    {
        public Vector3 offset = new Vector3(0f, 17f, -12f);
        public float minZoom = 1f, maxZoom = 2.2f;
        [Range(0f, 0.3f)] public float safeFrame = 0.07f;
        public float smoothTime = 0.45f;
        [Tooltip("Champ vertical équivalent à l'objectif de 35 mm du rendu Blender")] public float fieldOfView = 32.3f;
        public Transform fadeRoot;

        public static GroupCamera Main { get; private set; }
        public float Zoom => zoom;

        /// <summary>Orientation à plat « face à cette caméra » (son regard projeté au sol) ; l'identité quand elle regarde vers +Z.</summary>
        public Quaternion FlatFacing
        {
            get
            {
                Vector3 look = -offset;
                look.y = 0f;
                return look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(look) : Quaternion.identity;
            }
        }
        public Vector3 Focus => center;
        /// <summary>Centre et recul de l'image réellement affichée (regard vers un élément compris) : base de la limite de déplacement.</summary>
        public Vector3 ShownFocus => hasShown ? shownCenter : center;
        public float ShownZoom => hasShown ? shownZoom : zoom;
        Vector3 shownCenter;
        float shownZoom;
        bool hasShown;
        public int FadedCount => fader ? fader.FadedCount : 0;
        /// <summary>Caméléons trop loin du groupe, hors du cadrage (indiqués par une flèche au bord de l'écran).</summary>
        public readonly List<ChameleonCharacter> Stragglers = new List<ChameleonCharacter>();
        readonly Dictionary<ChameleonCharacter, float> farSince = new Dictionary<ChameleonCharacter, float>();
        readonly List<Vector3> framed = new List<Vector3>();
        float shakeAmount, shakeUntil;

        /// <summary>Depuis combien de secondes ce caméléon est éloigné du groupe (0 s'il ne l'est pas).</summary>
        public float FarFor(ChameleonCharacter c) => c && farSince.TryGetValue(c, out float t) ? Time.time - t : 0f;
        public float MaxZoomLimit => Mathf.Min(maxZoom, CameraFrameLimit.LimitZoom) + ExtraZoom;
        /// <summary>Recul maximal du moment : un peu plus pendant qu'un joueur renvoyé derrière remonte.</summary>
        float Limit => MaxZoomLimit + (guests.Count > 0 ? GameplayTuning.CameraArrivalZoom : 0f);
        /// <summary>Recul accordé par le palier au-delà du maximum commun (équipe séparée par une falaise) ; nul partout ailleurs.</summary>
        static float ExtraZoom { get { var d = LevelDirector.Current; return d && d.CurrentZone ? d.CurrentZone.CameraExtraZoom : 0f; } }
        /// <summary>Caméra réelle (champ, format) : sert au calcul de la limite de déplacement.</summary>
        public Camera View => cam ? cam : cam = GetComponent<Camera>();
        /// <summary>Anticipation actuelle du cadrage (le centre de l'image a cette avance sur le milieu du groupe).</summary>
        public Vector3 Lead => lead;

        /// <summary>Petite secousse (Force de Caléo, impact absorbé) ; ignorée avec les animations réduites.</summary>
        public static void Shake(float amount, float duration)
        {
            if (!Main || UISettings.ReducedMotion) return;
            Main.shakeAmount = Mathf.Max(Main.shakeAmount, amount);
            Main.shakeUntil = Mathf.Max(Main.shakeUntil, Time.time + duration);
        }

        Camera cam;
        Vector3 center, centerVelocity, lastTarget, lead, leadVelocity;
        float zoom = 1f, zoomVelocity, typicalStep = -1f;

        /// <summary>
        /// Pas de temps du recul : celui de l'image, sauf sur une saccade isolée (image bien plus longue que d'habitude) où il est
        /// plafonné — le recul ne saute pas d'un coup, sans ralentir la caméra quand le jeu tourne simplement moins vite.
        /// </summary>
        float ZoomStep()
        {
            float raw = Time.deltaTime;
            if (typicalStep < 0f) typicalStep = raw;
            float dt = Mathf.Min(raw, typicalStep * HitchFactor);
            typicalStep = Mathf.Lerp(typicalStep, raw, StepAverage);
            return dt;
        }
        OcclusionFader fader;
        bool snapped;

        void Awake()
        {
            Main = this;
            commonOffset = offset;
            commonMinZoom = minZoom;
            cam = GetComponent<Camera>();
            cam.fieldOfView = fieldOfView;
            cam.farClipPlane = 900f;
            CharacterMotor.ViewReference = transform;
            if (!TryGetComponent(out fader)) fader = gameObject.AddComponent<OcclusionFader>();   // pas de ?? : objets Unity
        }

        void Start() => CollectFadeables(fadeRoot);

        /// <summary>Décors estompés quand ils masquent l'action (voir <see cref="OcclusionFader"/>) ; toute la scène si la racine est nulle.</summary>
        public void CollectFadeables(Transform root) => fader.Collect(root);

        // ------------------------------------------------------------------ coup d'œil (teaser d'épreuve)

        const float PeekIn = 0.5f, PeekOut = 0.6f, PeekReach = 6f, PeekFitShrink = 0.6f, PeekZoomSmooth = 0.35f, PeekZoomMaxSpeed = 1.2f, HitchFactor = 1.5f, StepAverage = 0.1f;
        float displayZoom = 1f, displayVelocity;
        bool peekSettling;
        const int PeekFitSteps = 5;
        Vector3 peekPoint;
        float peekStart = -1f, peekEnd = -1f, peekPull;

        /// <summary>
        /// Montre un point pendant quelques secondes sans perdre l'équipe : le cadrage glisse vers le point (pull = part du chemin)
        /// et recule assez pour garder les deux. Le suivi de l'équipe continue en dessous ; le cadrage revient seul.
        /// </summary>
        public void Peek(Vector3 point, float duration, float pull = 0.7f)
        {
            peekPoint = point;
            peekStart = Time.time;
            peekEnd = Time.time + Mathf.Max(0.5f, duration);
            peekPull = Mathf.Clamp01(pull);
        }

        public bool Peeking => Time.time < peekEnd;

        /// <summary>Poids du coup d'œil (0 = suivi normal) : montée douce, maintien, retour doux.</summary>
        public float PeekWeight
        {
            get
            {
                if (Time.time >= peekEnd || peekStart < 0f) return 0f;
                float k = Mathf.Min(Mathf.Clamp01((Time.time - peekStart) / PeekIn), Mathf.Clamp01((peekEnd - Time.time) / PeekOut));
                return Mathf.SmoothStep(0f, 1f, k);
            }
        }

        public void Snap()
        {
            FollowZoneView(true);
            if (!Gather(out var c)) return;
            center = c;
            lastTarget = c;
            lead = leadVelocity = Vector3.zero;
            zoom = zoomGoal = RequiredZoom(c);
            Apply();
            snapped = true;
        }

        const float ViewBlendTime = 1.6f;
        Vector3 commonOffset, offsetVelocity;
        float commonMinZoom, minZoomVelocity;

        /// <summary>Un palier peut demander sa propre plongée et son propre recul (<see cref="PuzzleZone.cameraOffset"/>) : on y glisse sans à-coup.</summary>
        void FollowZoneView(bool instantly)
        {
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            Vector3 wantedOffset = zone && zone.cameraOffset != Vector3.zero ? zone.cameraOffset : commonOffset;
            float wantedZoom = zone && zone.cameraMinZoom > 0f ? zone.cameraMinZoom : commonMinZoom;
            if (instantly)
            {
                offset = wantedOffset;
                minZoom = wantedZoom;
                offsetVelocity = Vector3.zero;
                minZoomVelocity = 0f;
                return;
            }
            if (offset != wantedOffset) offset = Vector3.SmoothDamp(offset, wantedOffset, ref offsetVelocity, ViewBlendTime);
            if (!Mathf.Approximately(minZoom, wantedZoom)) minZoom = Mathf.SmoothDamp(minZoom, wantedZoom, ref minZoomVelocity, ViewBlendTime);
        }

        void LateUpdate()
        {
            FollowZoneView(false);
            if (!Gather(out var c)) return;
            if (!snapped) { Snap(); return; }
            // anticipation : le cadrage prend un peu d'avance dans le sens où va le groupe (lissée, plafonnée, à plat)
            float step = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 moving = (c - lastTarget) / step;
            moving.y = 0f;
            // près du recul maximal, plus d'anticipation : le cadre doit garder tout le groupe, pas regarder devant
            Settle(c, ref moving);
            float room = Mathf.InverseLerp(MaxZoomLimit, MaxZoomLimit - 0.3f, zoom);
            Vector3 wantLead = Vector3.ClampMagnitude(moving * GameplayTuning.CameraLookAhead, GameplayTuning.CameraLeadMax) * room;
            lead = Vector3.SmoothDamp(lead, wantLead, ref leadVelocity, 0.6f);
            lastTarget = c;
            center = settling ? Vector3.SmoothDamp(center, c + lead, ref centerVelocity, GameplayTuning.CameraArrivalSmooth, GameplayTuning.CameraArrivalSpeed)
                              : Vector3.SmoothDamp(center, c + lead, ref centerVelocity, smoothTime);
            // quelqu'un pousse contre le bord de l'image : la caméra recule franchement (jusqu'à son maximum) au lieu de grignoter
            float push = GameplayTuning.CameraEdgePush * EdgePressure();
            // quelqu'un revient de loin : on ouvre pour l'image d'arrivée, sans perdre ceux qu'on montrait ; ni rattrapage ni dépassement
            float required = settling ? Mathf.Max(RequiredZoom(c), RequiredZoom(center, settled)) : RequiredZoom(center);
            float need = SteadyZoom(required + push, push > 0.01f);
            float response = need > zoom ? smoothTime * 0.7f : smoothTime * 1.6f;       // retard à combler : réponse plus vive (toujours lissée)
            float dt = ZoomStep();
            float wanted = Mathf.SmoothDamp(zoom, Mathf.Min(need, Limit), ref zoomVelocity, response, Mathf.Infinity, dt);
            // comportement du 10 décembre (recul lissé, vitesse limitée). Seule exception : quelqu'un est réellement hors du cadre
            // (le groupe file devant un retardataire) : le recul rattrape plus vite, mais toujours progressivement — jamais d'un coup
            float outRate = settling ? GameplayTuning.CameraArrivalZoomRate : required > zoom ? GameplayTuning.CameraZoomCatchUpRate : GameplayTuning.CameraZoomOutRate;
            // limite abaissée (zone plus étroite) : le recul y redescend à sa vitesse normale, sans saut
            float ceiling = Mathf.Max(Limit, zoom - GameplayTuning.CameraZoomInRate * dt);
            zoom = Mathf.Clamp(zoom + Mathf.Clamp(wanted - zoom, -GameplayTuning.CameraZoomInRate * dt, outRate * dt), minZoom, ceiling);
            Apply();
        }

        // ------------------------------------------------------------------ joueur renvoyé derrière

        /// <summary>Joueurs renvoyés loin derrière que l'image garde pendant qu'ils remontent ; ils ne retiennent personne.</summary>
        public readonly HashSet<ChameleonCharacter> guests = new HashSet<ChameleonCharacter>();
        readonly Dictionary<ChameleonCharacter, float> arrivedAt = new Dictionary<ChameleonCharacter, float>();
        readonly List<Vector3> guestSpots = new List<Vector3>(), settled = new List<Vector3>();
        const float SettleJump = 2f, SettleMax = 7f, GuestPause = 4f, GuestHeld = 0.35f;
        float settleUntil, guestsHeldFor, guestsPausedUntil;
        bool settling;

        /// <summary>Le cadre visé vient de sauter parce que quelqu'un est réapparu loin (ou qu'on cesse de l'attendre) : glissement lent.</summary>
        void Settle(Vector3 target, ref Vector3 moving)
        {
            if (Flat(target - lastTarget) > SettleJump)
            {
                moving = Vector3.zero;
                foreach (var kv in arrivedAt)
                    if (kv.Key && Time.time - kv.Value < GameplayTuning.CameraArrivalTime + 5f) { settling = true; settleUntil = Time.time + SettleMax; }
            }
            if (settling && (Time.time > settleUntil || Flat(target - center) < 1f && zoom >= zoomGoal - 0.05f)) settling = false;
        }

        /// <summary>
        /// Le joueur renvoyé au départ reste à l'image tant qu'elle peut tenir tout le monde et que cela ne freine personne devant ;
        /// au-delà, une flèche le signale comme avant.
        /// </summary>
        void ChooseGuests(List<ChameleonCharacter> core)
        {
            foreach (var ch in ChameleonCharacter.All) if (ch && ch.IsRespawning) arrivedAt[ch] = Time.time;
            bool held = guests.Count > 0 && core.Exists(ch => ch.IsHuman && CameraFrameLimit.IsHeld(ch));
            guestsHeldFor = held ? guestsHeldFor + Time.deltaTime : 0f;
            if (guestsHeldFor > GuestHeld) { guestsPausedUntil = Time.time + GuestPause; guestsHeldFor = 0f; }
            bool paused = Time.time < guestsPausedUntil;
            guests.RemoveWhere(ch => !Stragglers.Contains(ch));
            foreach (var ch in Stragglers)
            {
                bool wanted = !paused && ch.IsHuman && arrivedAt.TryGetValue(ch, out float at) && Time.time - at < GameplayTuning.CameraArrivalTime
                              && GuestFits(ch, core, guests.Contains(ch));
                if (wanted) guests.Add(ch); else guests.Remove(ch);
            }
        }

        bool GuestFits(ChameleonCharacter guest, List<ChameleonCharacter> core, bool already)
        {
            Vector3 lo = guest.Feet, hi = guest.Feet;
            foreach (var o in core) { lo = Vector3.Min(lo, o.Feet); hi = Vector3.Max(hi, o.Feet); }
            foreach (var o in guests) { lo = Vector3.Min(lo, o.Feet); hi = Vector3.Max(hi, o.Feet); }
            float at = MaxZoomLimit + GameplayTuning.CameraArrivalZoom, inset = already ? 0.03f : CameraFrameLimit.CameraInset;
            transform.GetPositionAndRotation(out var pos, out var rot);
            transform.SetPositionAndRotation((lo + hi) * 0.5f + offset * at, Quaternion.LookRotation(-offset.normalized, Vector3.up));
            bool fits = CameraFrameLimit.InsideWideFrame(cam, guest.Feet) && core.TrueForAll(o => CameraFrameLimit.InsideCameraFrame(cam, o.Feet, inset));
            foreach (var o in guests) fits &= CameraFrameLimit.InsideWideFrame(cam, o.Feet);
            transform.SetPositionAndRotation(pos, rot);
            return fits;
        }

        float zoomGoal = 1f, zoomHeldUntil;

        /// <summary>
        /// Recul visé, stable : il s'ouvre dès que quelqu'un en a besoin, mais ne se resserre que si un cadre nettement plus serré
        /// suffit depuis un moment. Sans cela, chaque petit écart (un saut, un pas de côté, un appui sur le bord) faisait respirer le zoom.
        /// </summary>
        float SteadyZoom(float need, bool pushed)
        {
            need = Mathf.Min(need, Limit);
            float hold = Time.time + (pushed ? GameplayTuning.CameraInDelayAfterPush : GameplayTuning.CameraInDelay);
            if (need > zoomGoal + GameplayTuning.CameraOutDeadZone) { zoomGoal = need; zoomHeldUntil = hold; }
            else if (need > zoomGoal - GameplayTuning.CameraInDeadZone) zoomHeldUntil = Mathf.Max(zoomHeldUntil, hold);
            else if (Time.time >= zoomHeldUntil) zoomGoal = need;
            return zoomGoal = Mathf.Min(zoomGoal, Limit);
        }

        void Apply()
        {
            Vector3 jolt = Vector3.zero;
            if (Time.time < shakeUntil) jolt = Random.insideUnitSphere * shakeAmount * ((shakeUntil - Time.time) * 4f);
            else shakeAmount = 0f;
            Vector3 shown = center;
            float shownZoom = zoom;
            float w = PeekWeight;
            if (w > 0f)
            {
                float pull = peekPull * w;
                shown = Vector3.Lerp(center, peekPoint, pull);
                // toute l'équipe reste dans l'image pendant le regard : moins d'élan vers l'élément si le recul maximal ne suffit pas
                for (int i = 0; i < PeekFitSteps && !FitsAt(shown, MaxZoomLimit); i++)
                {
                    pull *= PeekFitShrink;
                    shown = Vector3.Lerp(center, peekPoint, pull);
                }
                float reach = Mathf.Max(pull, 1f - pull) * Flat(peekPoint - center);            // garder l'équipe et l'élément
                float need = Mathf.Clamp(reach / PeekReach, minZoom, MaxZoomLimit);
                shownZoom = Mathf.Min(Mathf.Max(Mathf.Lerp(zoom, Mathf.Max(zoom, need), w), RequiredZoom(shown)), MaxZoomLimit);
                peekSettling = true;
            }
            // coup d'œil : le recul affiché glisse vers sa cible (début, fin du regard) au lieu de sauter d'une image à l'autre
            if (peekSettling && snapped)
            {
                displayZoom = Mathf.SmoothDamp(displayZoom, shownZoom, ref displayVelocity, PeekZoomSmooth, PeekZoomMaxSpeed, Mathf.Min(Time.deltaTime, typicalStep * HitchFactor));
                if (w <= 0f && Mathf.Abs(displayZoom - zoom) < 0.005f) peekSettling = false;
                shownZoom = displayZoom;
            }
            else { displayZoom = shownZoom; displayVelocity = 0f; }
            shownCenter = shown;
            this.shownZoom = shownZoom;
            hasShown = true;
            transform.position = shown + offset * shownZoom + jolt;
            transform.rotation = Quaternion.LookRotation(-offset.normalized, Vector3.up);
        }

        /// <summary>Centre du groupe et points à cadrer ; met à jour la liste des caméléons éloignés.</summary>
        bool Gather(out Vector3 c)
        {
            c = Vector3.zero;
            framed.Clear();
            Stragglers.Clear();
            var active = new List<ChameleonCharacter>();
            foreach (var ch in ChameleonCharacter.All) if (ch && !ch.IsRespawning) active.Add(ch);
            if (active.Count == 0) return false;                             // tout le groupe tombe : l'image attend, immobile
            // centre robuste partagé avec la laisse coopérative (CoopGroup) : moyenne pondérée sans les vrais isolés ; on cadre tous
            // ceux qui sont dans le rayon coopératif (plus une marge). Hors de ce rayon : catapulte, chute, retardataire (flèche).
            // personne n'est lâché tant qu'il peut tenir dans l'image (la limite du cadrage l'y garde) ; au-delà : chute, catapulte
            float leash = Mathf.Max(CoopGroup.Spread + GameplayTuning.CameraLeashMargin, CameraFrameLimit.Reach(this) + 2f);
            Vector3 mid = CoopGroup.RobustCenter(active, leash, out _);
            UpdateReleased(active, mid);
            // sortie et retour à des distances différentes : un caméléon à la limite ne fait pas sauter le cadrage
            var core = active.FindAll(ch => !released.Contains(ch)
                && (farSince.ContainsKey(ch)
                    ? Flat(ch.Feet - mid) <= leash * GameplayTuning.CameraRejoinShare || FitsWithOthers(ch, active, MaxZoomLimit)
                    // au-delà du rayon mais encore tenu par le bord de l'image : il y reste (l'abandonner recadrait sans raison)
                    : Flat(ch.Feet - mid) <= leash || FitsWithOthers(ch, active, MaxZoomLimit, EdgeTolerance)));
            if (core.Count == 0) core = new List<ChameleonCharacter>(active);
            if (active.Exists(ch => ch.IsHuman) && !core.Exists(ch => ch.IsHuman))          // jamais tous les joueurs humains hors du cadre
                core = active.FindAll(ch => ch.IsHuman);
            foreach (var ch in active)
            {
                if (core.Contains(ch)) { farSince.Remove(ch); continue; }
                Stragglers.Add(ch);
                if (!farSince.ContainsKey(ch)) farSince[ch] = Time.time;
            }
            ChooseGuests(core);
            float ground = float.MaxValue;
            foreach (var ch in core) if (ch.Motor.IsGrounded) ground = Mathf.Min(ground, ch.Feet.y);
            if (ground == float.MaxValue) foreach (var ch in core) ground = Mathf.Min(ground, ch.Feet.y);
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            bool heights = zone && zone.cameraFramesHeights;
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            foreach (var ch in core)
            {
                Vector3 p = ch.Feet;
                if (!heights) p.y = Mathf.Min(p.y, ground + GameplayTuning.CameraMaxLift);     // en vol : on ne suit pas toute la hauteur
                framed.Add(p);
                lo = Vector3.Min(lo, p);
                hi = Vector3.Max(hi, p);
            }
            // quelqu'un vient de tomber : sa place reste dans l'image le temps qu'il réapparaisse (ni zoom avant, ni zoom arrière)
            foreach (var ch in ChameleonCharacter.All)
            {
                if (!ch || !ch.IsRespawning || Flat(ch.FallSpot - mid) > leash) continue;
                framed.Add(ch.FallSpot);
                lo = Vector3.Min(lo, ch.FallSpot);
                hi = Vector3.Max(hi, ch.FallSpot);
            }
            guestSpots.Clear();
            foreach (var ch in guests)
            {
                guestSpots.Add(ch.Feet);
                lo = Vector3.Min(lo, ch.Feet);
                hi = Vector3.Max(hi, ch.Feet);
            }
            // pendant un glissement vers un joueur revenu, on ne perd pas les autres de vue
            settled.Clear();
            foreach (var ch in core) if (!arrivedAt.TryGetValue(ch, out float at) || Time.time - at > SettleMax) settled.Add(ch.Feet);
            c = (lo + hi) * 0.5f;
            return true;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // ------------------------------------------------------------------ retardataires qui ne retiennent personne

        readonly HashSet<ChameleonCharacter> released = new HashSet<ChameleonCharacter>();
        float blockedSince = -1f;

        /// <summary>Laissé libre de rejoindre le groupe : hors du cadrage, il ne bloque personne et n'est pas bloqué.</summary>
        public bool IsReleased(ChameleonCharacter c) => released.Contains(c);

        /// <summary>
        /// Un caméléon qui vient de réapparaître loin derrière, un bot qui traîne, ou quelqu'un qui reste immobile pendant qu'un joueur pousse le bord de l'image,
        /// ne doit pas retenir les autres : il sort du cadrage (une flèche l'indique) jusqu'à ce qu'il les rejoigne.
        /// Il reste toujours au moins un joueur humain dans l'image.
        /// </summary>
        void UpdateReleased(List<ChameleonCharacter> active, Vector3 mid)
        {
            released.RemoveWhere(c => !c || c.IsRespawning || !active.Contains(c));
            // celui qui revient de loin rejoint le cadre quand il y tient presque sans recul (s'il y a un autre joueur à ne pas gêner)
            bool Discreet(ChameleonCharacter c) => c.IsCatchingUp && active.Exists(o => o != c && o.IsHuman && !released.Contains(o));
            float Rejoin(ChameleonCharacter c) => Mathf.Min(MaxZoomLimit, zoom + (guests.Contains(c) ? 0.02f : GameplayTuning.CameraRejoinZoom));
            ChameleonCharacter pusher = null;
            foreach (var c in active) if (c.IsHuman && !released.Contains(c) && CameraFrameLimit.IsHeld(c)) pusher = c;
            if (!pusher) blockedSince = -1f;
            else if (blockedSince < 0f) blockedSince = Time.time;
            bool blocked = pusher && Time.time - blockedSince >= GameplayTuning.CameraReleaseDelay;
            var dawdler = blocked ? SlowBotBehind(active, pusher) : null;
            var ahead = BotAhead(active, pusher);
            foreach (var c in active)
            {
                if (released.Contains(c))
                {
                    // il revient dans le cadrage quand il y tient largement (sinon il en ressortirait aussitôt)
                    if (FitsWithOthers(c, active, Discreet(c) ? Rejoin(c) : MaxZoomLimit * GameplayTuning.CameraRejoinShare)) { released.Remove(c); c.IsCatchingUp = false; }
                    continue;
                }
                // immobile derrière un joueur retenu : il tient encore tout juste dans l'image, et c'est justement ce qui bloque
                bool idle = blocked && c != pusher && c.Motor.HorizontalVelocity.sqrMagnitude < 0.1f && CoopGroup.Behind(c);
                if (c.IsCatchingUp && FitsWithOthers(c, active, Discreet(c) ? Rejoin(c) : MaxZoomLimit)) c.IsCatchingUp = false;
                if (!c.IsCatchingUp && !idle && c != dawdler && c != ahead && !StuckBehind(c)) continue;
                if (c == dawdler) blockedSince = Time.time - GameplayTuning.CameraReleaseDelay + DawdlerGap;   // un seul à la fois
                if (c.IsHuman && !active.Exists(o => o != c && o.IsHuman && !released.Contains(o))) continue;
                released.Add(c);
            }
        }

        const float DawdlerSpeed = 3f, DawdlerGap = 0.6f;

        /// <summary>
        /// Bot le plus en retard qui avance, mais lentement (camouflé, 2,4 m/s) : le joueur qui pousse le bord était ramené à sa vitesse
        /// aussi longtemps qu'il rampait. Un joueur humain n'est jamais sorti de l'image pour cette raison.
        /// </summary>
        ChameleonCharacter SlowBotBehind(List<ChameleonCharacter> active, ChameleonCharacter pusher)
        {
            ChameleonCharacter last = null;
            foreach (var c in active)
            {
                if (c.IsHuman || released.Contains(c) || c.Motor.HorizontalVelocity.magnitude > DawdlerSpeed || !CoopGroup.Behind(c)) continue;
                if (!last || Flat(c.Feet - pusher.Feet) > Flat(last.Feet - pusher.Feet)) last = c;
            }
            return last;
        }

        float humanHeld;

        /// <summary>
        /// Joueur entré par erreur au pied d'une rampe, entre la roche et le bord de l'image, pendant que les bots l'attendaient en haut :
        /// personne ne bougeait plus. S'il pousse le bord assez longtemps, les bots du côté opposé quittent le cadrage un par un (le plus
        /// éloigné d'abord) et il peut ressortir ; ils y reviennent quand il remonte.
        /// </summary>
        ChameleonCharacter BotAhead(List<ChameleonCharacter> active, ChameleonCharacter pusher)
        {
            humanHeld = pusher ? humanHeld + Time.deltaTime : Mathf.Max(0f, humanHeld - Time.deltaTime * 0.5f);
            if (!pusher || humanHeld < GameplayTuning.CameraReleaseAheadDelay) return null;
            ChameleonCharacter far = null;
            float best = AheadGap;
            foreach (var c in active)
            {
                if (c.IsHuman || released.Contains(c)) continue;
                float gap = Vector3.Dot(pusher.Feet - c.Feet, CameraFrameLimit.Outward(pusher));
                if (gap > best) { best = gap; far = c; }
            }
            if (far) humanHeld = GameplayTuning.CameraReleaseAheadDelay - DawdlerGap;
            return far;
        }

        const float AheadGap = 3f;

        readonly Dictionary<ChameleonCharacter, float> botHeld = new Dictionary<ChameleonCharacter, float>();

        /// <summary>
        /// Bot en retard que le bord de l'image empêche de faire son détour (revenir prendre son élan, contourner) : il attendait le
        /// groupe, qui l'attendait. Un joueur humain, lui, reste toujours dans l'image.
        /// </summary>
        bool StuckBehind(ChameleonCharacter c)
        {
            if (c.IsHuman) return false;
            botHeld.TryGetValue(c, out float t);
            t = CameraFrameLimit.IsHeld(c) && CoopGroup.Behind(c) ? t + Time.deltaTime : Mathf.Max(0f, t - Time.deltaTime * 0.5f);
            bool stuck = t >= GameplayTuning.CameraReleaseDelay;
            botHeld[c] = stuck ? 0f : t;
            return stuck;
        }

        /// <summary>Le groupe (sans les caméléons libérés) et lui tiennent-ils ensemble dans l'image avec ce recul ?</summary>
        bool FitsWithOthers(ChameleonCharacter c, List<ChameleonCharacter> active, float atZoom, float inset = CameraFrameLimit.CameraInset)
        {
            Vector3 lo = c.Feet, hi = c.Feet;
            fitting.Clear();
            foreach (var o in active)
            {
                if (o != c && (released.Contains(o) || farSince.ContainsKey(o))) continue;
                fitting.Add(o.Feet);
                lo = Vector3.Min(lo, o.Feet);
                hi = Vector3.Max(hi, o.Feet);
            }
            if (fitting.Count < 2) return true;
            transform.GetPositionAndRotation(out var pos, out var rot);
            transform.SetPositionAndRotation((lo + hi) * 0.5f + offset * atZoom, Quaternion.LookRotation(-offset.normalized, Vector3.up));
            bool fits = fitting.TrueForAll(p => CameraFrameLimit.InsideCameraFrame(cam, p, inset));
            transform.SetPositionAndRotation(pos, rot);
            return fits;
        }

        const float EdgeTolerance = -0.03f;                              // un joueur retenu est exactement sur la limite
        readonly List<Vector3> fitting = new List<Vector3>();

        /// <param name="only">Ces points seulement (sinon : tous ceux que l'image doit garder).</param>
        float RequiredZoom(Vector3 c, List<Vector3> only = null)
        {
            bool AllInside() => only == null ? this.AllInside() : only.TrueForAll(p => CameraFrameLimit.InsideCameraFrame(cam, p));
            Vector3 savedPos = transform.position;
            Quaternion savedRot = transform.rotation;
            transform.rotation = Quaternion.LookRotation(-offset.normalized, Vector3.up);
            float k = minZoom, limit = Limit;
            for (; k < limit; k += 0.05f)
            {
                transform.position = c + offset * k;
                if (AllInside()) break;
            }
            if (k > minZoom && k < limit)                                        // affinage : pas de marches de 0,05 dans le recul
            {
                float lo = k - 0.05f, hi = k;
                for (int i = 0; i < 5; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    transform.position = c + offset * mid;
                    if (AllInside()) hi = mid; else lo = mid;
                }
                k = hi;
            }
            transform.SetPositionAndRotation(savedPos, savedRot);
            return Mathf.Min(k, limit);
        }

        /// <summary>0 à 1 : à quel point quelqu'un est retenu par le bord de l'image (dès qu'il commence à être freiné).</summary>
        static float EdgePressure()
        {
            float most = 0f;
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning) most = Mathf.Max(most, CameraFrameLimit.Held(c));
            return Mathf.Clamp01(most / CameraFrameLimit.HeldThreshold);
        }

        /// <summary>Vrai si tous les caméléons cadrés tiennent dans l'image centrée sur c avec ce recul.</summary>
        bool FitsAt(Vector3 c, float k)
        {
            transform.GetPositionAndRotation(out var savedPos, out var savedRot);
            transform.SetPositionAndRotation(c + offset * k, Quaternion.LookRotation(-offset.normalized, Vector3.up));
            bool fits = AllInside();
            transform.SetPositionAndRotation(savedPos, savedRot);
            return fits;
        }

        bool AllInside()
        {
            foreach (var p in framed)
                if (!CameraFrameLimit.InsideCameraFrame(cam, p)) return false;      // un peu en deçà de la limite de déplacement : on recule avant
            foreach (var p in guestSpots)
                if (!CameraFrameLimit.InsideWideFrame(cam, p)) return false;
            return true;
        }

    }
}
