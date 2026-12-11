using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Règles coopératives du groupe (décembre 2026), un composant par scène, créé par le premier caméléon :
    ///  - bousculade : les caméléons ne se traversent plus ; celui qui avance pousse l'autre progressivement (à vitesse réduite),
    ///    deux caméléons face à face s'écartent de côté, deux caméléons arrêtés l'un dans l'autre se séparent doucement.
    ///    Garde-fous : jamais vers le vide, l'eau, un sol instable ou une marche (le pousseur est alors retenu), jamais en l'air,
    ///    sur une tyrolienne, sous la catapulte, dans l'eau ni pendant une mécanique ; un caméléon camouflé ou qui tire la langue
    ///    ne se laisse pas déplacer. Réaction visible (déséquilibre, poussière) et légère vibration de la manette, sans texte ;
    ///  - laisse coopérative : au-delà d'un rayon propre à la map (LevelDirector.coopSpread, plus un bonus d'énigme), la part du
    ///    déplacement qui éloigne du groupe est freinée progressivement, jamais le retour ni les côtés ; pas de laisse en l'air,
    ///    pendant une mécanique, ni pour aller aider un ami dans l'eau ou en difficulté ;
    ///  - retour progressif : un joueur humain immobile resté très loin du groupe y revient en marchant, par le maillage de
    ///    navigation (aucune téléportation ; la moindre commande lui rend la main).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class CoopGroup : MonoBehaviour
    {
        static CoopGroup instance;
        const float BodyGap = 0.62f, HeightGap = 0.8f, DefaultSpread = 9f;

        Vector3 center;
        int members;
        readonly Dictionary<ChameleonCharacter, float> lastBump = new Dictionary<ChameleonCharacter, float>();
        readonly Dictionary<ChameleonCharacter, float> farSince = new Dictionary<ChameleonCharacter, float>();
        readonly Dictionary<ChameleonCharacter, float> idleSince = new Dictionary<ChameleonCharacter, float>();
        readonly List<ChameleonCharacter> active = new List<ChameleonCharacter>();

        /// <summary>Centre du groupe (au sol) et nombre de caméléons qui le forment.</summary>
        public static Vector3 Center => instance ? instance.center : Vector3.zero;
        public static int Members => instance ? instance.members : 0;

        /// <summary>Rayon coopératif courant : réglage de la map, augmenté pendant une énigme qui demande de s'écarter.</summary>
        public static float Spread
        {
            get
            {
                var d = LevelDirector.Current;
                float s = d && d.coopSpread > 0f ? d.coopSpread : DefaultSpread;
                var z = d ? d.CurrentZone : null;
                return s + (z ? z.CoopSpreadBonus : 0f);
            }
        }

        public static void Ensure()
        {
            if (instance) return;
            instance = new GameObject("Regles_Cooperatives").AddComponent<CoopGroup>();
        }

        void Awake() { if (instance && instance != this) Destroy(this); else instance = this; }
        void OnDestroy() { if (instance == this) instance = null; }

        void Update() => UpdateCenter();

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var all = ChameleonCharacter.All;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    Resolve(all[i], all[j], dt);
        }

        // ------------------------------------------------------------------ centre du groupe

        void UpdateCenter()
        {
            active.Clear();
            foreach (var c in ChameleonCharacter.All) if (c && !c.IsRespawning) active.Add(c);
            center = RobustCenter(active, Spread * 1.6f, out members);
        }

        /// <summary>
        /// Centre du groupe : moyenne pondérée (un joueur humain compte double : les bots restent près des joueurs), puis on écarte
        /// les vrais isolés (au-delà de `cut`) et on recentre. Un groupe étalé en largeur reste entier ; un retardataire lointain
        /// ne tire pas le centre vers lui. Partagé par la laisse et la caméra de groupe.
        /// </summary>
        public static Vector3 RobustCenter(List<ChameleonCharacter> chars, float cut, out int count)
        {
            count = 0;
            if (chars.Count == 0) return Vector3.zero;
            Vector3 mean = Mean(chars, null, float.MaxValue, out count);
            for (int it = 0; it < 2; it++)
            {
                Vector3 next = Mean(chars, mean, cut, out int n);
                if (n == 0) break;
                mean = next;
                count = n;
            }
            return mean;
        }

        static Vector3 Mean(List<ChameleonCharacter> chars, Vector3? around, float cut, out int count)
        {
            Vector3 sum = Vector3.zero;
            float weight = 0f;
            count = 0;
            foreach (var c in chars)
            {
                if (around.HasValue && Flat(c.Feet - around.Value) > cut) continue;
                float w = c.IsHuman ? 2f : 1f;
                sum += c.Feet * w;
                weight += w;
                count++;
            }
            return weight > 0f ? sum / weight : Vector3.zero;
        }

        // ------------------------------------------------------------------ laisse coopérative

        /// <summary>
        /// Déplacement voulu, freiné dans sa part qui éloigne du groupe au-delà du rayon coopératif (progressivement, à partir de
        /// GameplayTuning.CoopSoftShare du rayon). Le retour vers le groupe et les déplacements de côté ne sont jamais freinés.
        /// </summary>
        public static Vector3 Limit(ChameleonCharacter c, Vector3 wish)
        {
            if (!instance || !c || instance.members < 2 || wish.sqrMagnitude < 1e-4f) return wish;
            if (c.State != CharacterState.Normal || !c.Motor.IsGrounded || c.IsRespawning || HelpingSomeone(c, wish) || Behind(c)) return wish;
            Vector3 away = c.Feet - instance.center;
            away.y = 0f;
            float d = away.magnitude, hard = Spread, soft = hard * GameplayTuning.CoopSoftShare;
            if (d <= soft) return wish;
            away /= d;
            float outward = Vector3.Dot(wish, away);
            if (outward <= 0f) return wish;
            float keep = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(soft, hard, d));
            return wish - away * outward * (1f - keep);
        }

        /// <summary>
        /// En retard sur le groupe (plus loin de la sortie du palier que lui) : jamais retenu. La laisse empêche de partir devant ;
        /// celui qui est derrière doit pouvoir faire ses détours (revenir à un point d'élan, contourner) — la caméra le suit et le
        /// retour progressif l'aide. Sans palier en cours (tests, menus), on ne sait pas où est « devant » : pas d'exemption.
        /// </summary>
        public static bool Behind(ChameleonCharacter c)
        {
            if (!instance) return false;
            var d = LevelDirector.Current;
            var zone = d ? d.CurrentZone : null;
            if (!zone || !zone.exitPoint) return false;
            Vector3 exit = zone.exitPoint.position;
            return Flat(c.Feet - exit) > Flat(instance.center - exit) + 0.5f;
        }

        /// <summary>Aller vers un ami dans l'eau, assommé ou isolé n'est jamais freiné : on vient toujours aider.</summary>
        static bool HelpingSomeone(ChameleonCharacter c, Vector3 wish)
        {
            foreach (var o in ChameleonCharacter.All)
            {
                if (!o || o == c || !o.WantsHelp) continue;
                Vector3 to = o.Feet - c.Feet;
                to.y = 0f;
                if (to.magnitude < 40f && Vector3.Dot(wish.normalized, to.normalized) > 0.3f) return true;
            }
            return false;
        }

        /// <summary>
        /// Joueur humain immobile resté loin du groupe : un pas de marche vers lui (comme une manette), par le maillage de navigation.
        /// Faux dès que le joueur touche à sa manette ou qu'il est revenu près des autres.
        /// </summary>
        public static bool ReturnAssist(ChameleonCharacter c, Vector2 move, out Vector2 assisted)
        {
            assisted = move;
            if (!instance || !c || !c.IsHuman || instance.members < 2) return false;
            var zone = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
            if (zone && zone.IsPastExit(c)) return false;                 // déjà arrivé : il attend à la sortie, on ne le ramène pas en arrière
            float now = Time.time;
            if (move.sqrMagnitude > 0.01f || c.State != CharacterState.Normal || !c.Motor.IsGrounded)
            {
                instance.idleSince[c] = now;
                instance.farSince.Remove(c);
                return false;
            }
            if (!instance.idleSince.ContainsKey(c)) instance.idleSince[c] = now;
            float d = Flat(c.Feet - instance.center), hard = Spread;
            if (d < hard * GameplayTuning.CoopSoftShare) { instance.farSince.Remove(c); return false; }
            if (d < hard + GameplayTuning.CoopReturnMargin && !instance.farSince.ContainsKey(c)) return false;
            if (!instance.farSince.ContainsKey(c)) instance.farSince[c] = now;
            if (now - instance.farSince[c] < GameplayTuning.CoopReturnDelay || now - instance.idleSince[c] < GameplayTuning.CoopReturnDelay) return false;
            if (!NavMesh.SamplePosition(c.Feet, out var from, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(instance.center, out var to, 4f, NavMesh.AllAreas))
                return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete || path.corners.Length < 2)
                return false;
            Vector3 dir = path.corners[1] - c.Feet;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.04f && path.corners.Length > 2) dir = path.corners[2] - c.Feet;
            assisted = CharacterMotor.WorldToInput(dir.normalized) * GameplayTuning.CoopReturnPace;
            return true;
        }

        // ------------------------------------------------------------------ bousculade

        /// <summary>Peut être déplacé par un contact : au sol, état normal, ni camouflé ni retenu par une mécanique.</summary>
        static bool Movable(ChameleonCharacter c) => !c.IsRespawning && c.State == CharacterState.Normal && c.Motor.IsGrounded && !c.IsCamouflaged
                                                     && c.Motor.Controller && c.Motor.Controller.enabled;

        void Resolve(ChameleonCharacter a, ChameleonCharacter b, float dt)
        {
            if (!a || !b || a.IsRespawning || b.IsRespawning) return;
            if (!a.Motor.IsGrounded || !b.Motor.IsGrounded) return;        // en vol (saut, catapulte, tyrolienne) : on ne se gêne pas
            if (a.State == CharacterState.InWater || b.State == CharacterState.InWater) return;
            if (Mathf.Abs(a.Feet.y - b.Feet.y) > HeightGap) return;
            Vector3 d = b.Feet - a.Feet;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist >= BodyGap) return;
            bool moveA = Movable(a), moveB = Movable(b);
            if (!moveA && !moveB) return;
            Vector3 n = dist > 1e-3f ? d / dist : Quaternion.Euler(0f, (a.GetInstanceID() & 7) * 45f, 0f) * Vector3.forward;
            float pen = BodyGap - dist;
            float va = Mathf.Max(0f, Vector3.Dot(a.Motor.HorizontalVelocity, n));
            float vb = Mathf.Max(0f, Vector3.Dot(b.Motor.HorizontalVelocity, -n));
            Vector3 shiftA, shiftB;
            if (va < 0.2f && vb < 0.2f)
            {
                float s = Mathf.Min(pen * 0.5f, GameplayTuning.CoopSeparateSpeed * dt);          // arrêtés l'un dans l'autre : on se sépare
                shiftA = -n * s;
                shiftB = n * s;
            }
            else if (va > 0.6f && vb > 0.6f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, n);                                       // face à face : chacun s'écarte de côté
                float s = Mathf.Min(pen * 0.5f, GameplayTuning.CoopBodyPushSpeed * dt) * 0.7f;
                shiftA = (side - n) * s;
                shiftB = (n - side) * s;
            }
            else
            {
                float pushed = Mathf.Min(pen, GameplayTuning.CoopBodyPushSpeed * dt), held = pen - pushed;   // l'un pousse l'autre, moins vite
                if (va >= vb) { shiftB = n * pushed; shiftA = -n * held; }
                else { shiftA = -n * pushed; shiftB = n * held; }
            }
            // qui ne peut pas bouger (retenu, ou pas sûr pour lui) reporte tout l'écart sur l'autre
            if (moveA && !Safe(a, shiftA)) moveA = false;
            if (moveB && !Safe(b, shiftB)) moveB = false;
            if (!moveA) { shiftB -= shiftA; shiftA = Vector3.zero; if (moveB && !Safe(b, shiftB)) moveB = false; }
            if (!moveB) { shiftA -= shiftB; shiftB = Vector3.zero; if (moveA && !Safe(a, shiftA)) moveA = false; }
            if (moveA && shiftA.sqrMagnitude > 1e-8f) { a.Motor.Controller.Move(shiftA); Bumped(a, shiftA, dt); }
            if (moveB && shiftB.sqrMagnitude > 1e-8f) { b.Motor.Controller.Move(shiftB); Bumped(b, shiftB, dt); }
        }

        /// <summary>
        /// Le pas est sûr : sol praticable et stable juste après le point d'arrivée (marge vers l'avant), pas plus bas qu'une
        /// marche. Un contact ne fait jamais tomber : ni dans le vide, ni dans l'eau, ni d'un nénuphar.
        /// </summary>
        static bool Safe(ChameleonCharacter c, Vector3 shift)
        {
            if (shift.sqrMagnitude < 1e-10f) return true;
            Vector3 flat = new Vector3(shift.x, 0f, shift.z);
            Vector3 probe = c.Feet + flat + flat.normalized * GameplayTuning.CoopEdgeMargin + Vector3.up * 0.6f;
            if (!Physics.Raycast(probe, Vector3.down, out var hit, 1.4f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.7f || hit.point.y < c.Feet.y - 0.4f || hit.collider.gameObject.layer != Layers.Ground) return false;
            return !hit.collider.GetComponentInParent<UnsafeGround>();
        }

        /// <summary>Déséquilibre visible, poussière aux pieds et petite vibration de la manette (sans texte), avec retenue.</summary>
        void Bumped(ChameleonCharacter c, Vector3 shift, float dt)
        {
            float strength = Mathf.Clamp01(shift.magnitude / Mathf.Max(GameplayTuning.CoopBodyPushSpeed * dt, 1e-4f));
            c.Visual.Bump(shift, strength);
            if (strength < 0.5f || (lastBump.TryGetValue(c, out float t) && Time.time - t < 1.2f)) return;
            lastBump[c] = Time.time;
            FxFactory.Burst(FxKind.Dust, c.Feet, new Color(0.86f, 0.82f, 0.72f), 0.25f);
            if (c.IsHuman) PhoneFeedback.Send(c, PhoneFeedback.Strength.Light, "", PhoneFeedback.Info);
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
