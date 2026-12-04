using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Personnalité des caméléons (refonte de décembre 2026) : une couche d'animation procédurale ajoutée au modèle, jamais au
    /// déplacement — seul le visuel se tourne, penche la tête ou sautille ; le corps, la caméra et les commandes ne bougent pas.
    ///  - au repos, chacun regarde ses amis, un danger ou un éclat proche, à sa manière : Caléo fougueux (petits bonds), Caléa
    ///    vigilante (balaie les alentours, fixe les dangers), Caléon calme (respire, se pose), Caléane curieuse (penche la tête,
    ///    se tourne vers ce qui brille) ;
    ///  - réactions : un ami tombe (tous se tournent vers lui), un ami est sauvé (joie, salut au sauveteur), le bouclier protège
    ///    (regard vers le gardien), un éclat est trouvé, un palier est franchi (fête collective, décalée d'un caméléon à l'autre).
    /// Dès que le caméléon bouge, saute, se camoufle ou est pris (eau, langue…), tout revient au neutre en quelques dixièmes de seconde.
    /// </summary>
    [DisallowMultipleComponent]
    public class Personality : MonoBehaviour
    {
        public enum Temper { Bold, Vigilant, Calm, Curious }
        const float LookRange = 9f, ReactRange = 14f, MaxYaw = 70f, FreeSpeed = 0.3f;

        public Temper temper;
        ChameleonCharacter owner;
        float yaw, yawVel, roll, rollVel, hop, nextGaze, nextFidget, fidgetStart = -10f, celebrateAt = -1f, celebrateStart = -10f, attendUntil;
        Vector3 gazePoint;
        bool gazing;
        Transform gazeTarget;

        public float Yaw => yaw;
        public float Roll => roll;
        public float Hop => hop;
        public bool Celebrating => Time.time - celebrateStart < CelebrateTime;

        const float CelebrateTime = 1.3f, FidgetTime = 2.2f;

        public void Init(ChameleonCharacter character)
        {
            owner = character;
            temper = character.Id switch
            {
                CharacterId.Caleo => Temper.Bold,
                CharacterId.Calea => Temper.Vigilant,
                CharacterId.Caleon => Temper.Calm,
                _ => Temper.Curious,
            };
            nextGaze = Time.time + Random.Range(0.8f, 2.5f);
            nextFidget = Time.time + FidgetDelay();
        }

        void OnEnable()
        {
            GameEvents.CharacterFell += OnFell;
            GameEvents.CharacterRescued += OnRescued;
            GameEvents.ShieldAbsorbed += OnShield;
            GameEvents.PalierCompleted += OnPalier;
            ColorShard.Collected += OnShard;
        }

        void OnDisable()
        {
            GameEvents.CharacterFell -= OnFell;
            GameEvents.CharacterRescued -= OnRescued;
            GameEvents.ShieldAbsorbed -= OnShield;
            GameEvents.PalierCompleted -= OnPalier;
            ColorShard.Collected -= OnShard;
        }

        float FidgetDelay() => Random.Range(6f, 11f) * (temper == Temper.Bold ? 0.75f : temper == Temper.Calm ? 1.35f : 1f);

        /// <summary>Libre de s'exprimer : au sol, immobile, dans son état normal, ni camouflé ni en réapparition.</summary>
        bool Free => owner && !owner.IsRespawning && owner.State == CharacterState.Normal && owner.Motor.IsGrounded && !owner.IsCamouflaged
                     && owner.Motor.HorizontalVelocity.magnitude < FreeSpeed;

        void Update()
        {
            if (!owner) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (!Free)
            {
                yaw = Mathf.SmoothDampAngle(yaw, 0f, ref yawVel, 0.08f);
                roll = Mathf.SmoothDampAngle(roll, 0f, ref rollVel, 0.08f);
                hop = Mathf.MoveTowards(hop, 0f, dt * 2f);
                nextFidget = Mathf.Max(nextFidget, Time.time + 2f);       // on ne gigote pas aussitôt arrêté
                return;
            }
            if (celebrateAt > 0f && Time.time >= celebrateAt) StartCelebration();
            if (Time.time >= nextGaze && Time.time >= attendUntil) PickGaze();
            if (Time.time >= nextFidget && !Celebrating) { fidgetStart = Time.time; nextFidget = Time.time + FidgetDelay(); }

            float targetYaw = GazeYaw(), targetRoll = 0f, targetHop = 0f;
            float f = Time.time - fidgetStart;
            if (f < FidgetTime)
            {
                float u = f / FidgetTime;
                switch (temper)
                {
                    case Temper.Bold: targetHop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * 0.16f * (1f - u); break;              // deux, trois bonds
                    case Temper.Vigilant: targetYaw = Mathf.Sin(u * Mathf.PI * 2f) * 55f; break;                                  // balaie les alentours
                    case Temper.Calm: targetHop = -Mathf.Sin(u * Mathf.PI) * 0.07f; break;                                      // se pose, respire
                    default: targetRoll = Mathf.Sin(u * Mathf.PI * 2f) * 16f; targetHop = Mathf.Sin(u * Mathf.PI) * 0.05f; break;  // penche la tête
                }
            }
            float c = Time.time - celebrateStart;
            if (c < CelebrateTime) targetHop = Mathf.Abs(Mathf.Sin(c / CelebrateTime * Mathf.PI * 3f)) * 0.24f;
            float lag = temper == Temper.Bold ? 0.16f : temper == Temper.Calm ? 0.42f : 0.26f;
            yaw = Mathf.SmoothDampAngle(yaw, Mathf.Clamp(targetYaw, -MaxYaw, MaxYaw), ref yawVel, lag);
            roll = Mathf.SmoothDampAngle(roll, targetRoll, ref rollVel, 0.2f);
            hop = targetHop;
        }

        float GazeYaw()
        {
            if (!gazing) return 0f;
            Vector3 p = gazeTarget ? gazeTarget.position : gazePoint;
            Vector3 d = p - owner.Feet;
            d.y = 0f;
            return d.sqrMagnitude < 0.04f ? 0f : Vector3.SignedAngle(owner.transform.forward, d, Vector3.up);
        }

        /// <summary>Choisit quoi regarder selon le tempérament : un ami, un danger (Caléa), un éclat (Caléane), ou les alentours.</summary>
        void PickGaze()
        {
            nextGaze = Time.time + Random.Range(2.5f, 5.5f) * (temper == Temper.Calm ? 1.4f : temper == Temper.Bold ? 0.8f : 1f);
            gazing = true;
            gazeTarget = null;
            if (temper == Temper.Vigilant && Random.value < 0.55f && Nearest(Object.FindObjectsByType<DangerMarker>(FindObjectsSortMode.None), out var danger)) { gazeTarget = danger; return; }
            if (temper == Temper.Curious && Random.value < 0.55f && NearestShard(out var shard)) { gazeTarget = shard; return; }
            if (Random.value < 0.7f && NearestFriend(out var friend)) { gazeTarget = friend.transform; return; }
            if (Random.value < 0.35f) { gazing = false; return; }                    // regarde devant lui
            float a = Random.Range(-100f, 100f);
            gazePoint = owner.Feet + Quaternion.Euler(0f, a, 0f) * owner.transform.forward * 4f;
        }

        bool Nearest<T>(T[] items, out Transform best) where T : Component
        {
            best = null;
            float bestD = LookRange;
            foreach (var it in items)
            {
                if (!it) continue;
                float d = Vector3.Distance(it.transform.position, owner.Feet);
                if (d < bestD) { bestD = d; best = it.transform; }
            }
            return best;
        }

        bool NearestShard(out Transform best)
        {
            best = null;
            float bestD = LookRange + 3f;
            foreach (var s in ColorShard.All)
            {
                if (!s || s.IsTaken) continue;
                float d = Vector3.Distance(s.transform.position, owner.Feet);
                if (d < bestD) { bestD = d; best = s.transform; }
            }
            return best;
        }

        bool NearestFriend(out ChameleonCharacter best)
        {
            best = null;
            float bestD = LookRange;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c == owner || c.IsRespawning) continue;
                float d = Vector3.Distance(c.Feet, owner.Feet);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>Regarde quelqu'un ou quelque chose pendant `seconds`, sans choisir d'autre cible entre-temps.</summary>
        void Attend(Transform target, float seconds)
        {
            if (!target) return;
            gazing = true;
            gazeTarget = target;
            attendUntil = Time.time + seconds;
            nextGaze = attendUntil;
        }

        bool Near(Vector3 p, float range) => owner && Vector3.Distance(owner.Feet, p) < range;

        void OnFell(ChameleonCharacter c)
        {
            if (c != owner && c && Near(c.Feet, ReactRange)) Attend(c.transform, 2f);
        }

        void OnRescued(ChameleonCharacter saved, ChameleonCharacter rescuer)
        {
            if (!saved || !rescuer) return;
            if (owner == saved)
            {
                Attend(rescuer.transform, 2.5f);
                if (Free) owner.Visual.PlayOneShot("Happy", 1f);
            }
            else if (owner == rescuer)
            {
                Attend(saved.transform, 2f);
                if (Free) owner.Visual.PlayOneShot("Wave", 1.2f);
            }
            else if (Near(saved.Feet, ReactRange)) Attend(saved.transform, 1.5f);
        }

        void OnShield(ChameleonCharacter target, ChameleonCharacter guardian)
        {
            if (owner == target && guardian) Attend(guardian.transform, 2f);
        }

        void OnShard(ColorShard shard, int found)
        {
            if (shard && Near(shard.transform.position, 12f)) Attend(shard.transform, 2f);
        }

        /// <summary>Palier franchi : fête collective, chaque caméléon un peu après le précédent.</summary>
        void OnPalier(int index, string title)
        {
            if (owner) celebrateAt = Time.time + 0.15f + (int)owner.Id * 0.14f + Random.Range(0f, 0.08f);
        }

        void StartCelebration()
        {
            celebrateAt = -1f;
            celebrateStart = Time.time;
            Vector3 centre = Vector3.zero;
            int n = 0;
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsRespawning) { centre += c.Feet; n++; }
            if (n > 1)
            {
                gazing = true;
                gazeTarget = null;
                gazePoint = centre / n;
                attendUntil = Time.time + CelebrateTime;
            }
            owner.Visual.PlayOneShot(temper == Temper.Bold ? "Dance" : "Happy", CelebrateTime);
        }
    }
}
