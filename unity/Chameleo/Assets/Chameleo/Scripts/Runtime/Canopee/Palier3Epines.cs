using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Palier 3, « Le défilé des épines ». Une branche géante au-dessus du gouffre, sous le feu de trois chardons. On progresse de
    /// coquille en coquille ou sous le dôme de Caléon, Caléa repère les dionées endormies, Caléo pousse le tronc qui barre le chemin.
    /// Au bout, Caléane révèle le cœur des ronces et Caléo le frappe : tout refleurit.
    /// </summary>
    public class Palier3Epines : PuzzleZone
    {
        public Chardon[] thistles = Array.Empty<Chardon>();
        public GameObject[] blossoms = Array.Empty<GameObject>();
        public Dionee[] traps = Array.Empty<Dionee>();
        public Transform[] shelters = Array.Empty<Transform>();
        public Transform log, logStand, heartStand;
        public Collider logBlock, gateBlock;
        public ForcePoint logPush, heart;
        public RevealPoint heartVeil;
        public Renderer[] heartRenderers = Array.Empty<Renderer>();
        public Transform thornGate, flowerGate;

        const float ArrivedNear = 2.6f, StartLine = 63f, SeesHeart = 9f;

        public bool LogGone { get; private set; }
        public bool HeartSeen { get; private set; }
        public bool Purified { get; private set; }
        public override int StepsDone => (LogGone ? 1 : 0) + (HeartSeen ? 1 : 0) + (Purified ? 1 : 0);
        public override int StepsTotal => 3;
        /// <summary>L'entrée : le dôme qui arrête les épines. Au bout : la vision qui montre le cœur. Le tronc, lui, se voit et bat en orange.</summary>
        public override DemoBeat? Demo =>
            Purified ? (DemoBeat?)null
            : !LogGone ? stage == 0 ? new DemoBeat(CharacterId.Caleon, shelters[0].position + Vector3.back * 1.5f, thistles[0].muzzle.position) : (DemoBeat?)null
            : !HeartSeen && NearHeart ? new DemoBeat(CharacterId.Caleane, heartStand.position, heart.transform.position) : (DemoBeat?)null;
        public override bool WantsReveal => LogGone && !HeartSeen && NearHeart;

        bool NearHeart
        {
            get
            {
                var c = ChameleonCharacter.Find(CharacterId.Caleane);
                return c && Cue.Flat(c.Feet, heart.transform.position) < SeesHeart;
            }
        }

        int stage;                                   // coquille visée par les bots

        void Awake()
        {
            logPush.Struck += (by, d) => { if (!LogGone) StartCoroutine(RollLog(by)); };
            heartVeil.Revealed += (d, by) => ShowHeart();
            heart.Struck += (by, d) => { if (!Purified) StartCoroutine(Purify(by)); };
            heart.available = false;
            Cue.Show(heartRenderers, false);
            flowerGate.gameObject.SetActive(false);
            foreach (var b in blossoms) b.SetActive(false);
            ClosePocket();
        }

        const int NarrowShell = 1;
        const float ShellFace = 2.55f, PocketWidth = 1.4f, PocketLength = 3.4f, PocketHeight = 2.6f;

        /// <summary>
        /// Derrière la deuxième coquille, côté vide, la branche ne laisse que 50 cm de sol qui finissent dans le gouffre : on y entrait en
        /// croyant contourner l'abri, et on tombait (Caléon, 4 parties de bots sur 10). La butée ferme ce cul-de-sac ; sa face avant prolonge
        /// exactement celle de la coquille (une encoche entre les deux coincerait un caméléon).
        /// </summary>
        void ClosePocket()
        {
            if (shelters.Length <= NarrowShell) return;
            var stop = new GameObject("Butee_Coquille_" + (NarrowShell + 1));
            stop.transform.SetParent(transform, false);
            stop.transform.SetPositionAndRotation(shelters[NarrowShell].position + new Vector3(ShellFace + PocketWidth * 0.5f, 1.1f, 0f), Quaternion.identity);
            var size = new Vector3(PocketWidth, PocketHeight, PocketLength);
            stop.AddComponent<BoxCollider>().size = size;
            var block = stop.AddComponent<NavMeshObstacle>();
            block.shape = NavMeshObstacleShape.Box;
            block.size = size;
            block.carving = true;
        }

        public override void Begin()
        {
            base.Begin();
            foreach (var t in traps) t.Active = !Purified;
        }

        protected override void Update()
        {
            bool playing = IsStarted && !IsComplete && !Purified;
            foreach (var t in thistles) t.Alert = playing && AnyoneIn(t);
            heartVeil.relevant = IsStarted && !HeartSeen;
            if (playing) Advance();
            base.Update();
        }

        static bool AnyoneIn(Chardon t)
        {
            foreach (var c in ChameleonCharacter.All)
                if (c && !c.IsRespawning && c.Feet.z > Mathf.Max(StartLine, t.fromZ - 5f) && c.Feet.z < t.toZ + 3f) return true;
            return false;
        }

        IEnumerator RollLog(ChameleonCharacter by)
        {
            LogGone = true;
            logPush.available = false;
            logBlock.enabled = false;
            AudioManager.Play(Sfx.LogRoll, log.position);
            GroupCamera.Shake(0.12f, 0.3f);
            AffectionGauge.Add(3f, by);
            Vector3 from = log.position;
            Quaternion rot = log.rotation;
            yield return Cue.Over(1.5f, k =>
            {
                float roll = Mathf.Clamp01(k / 0.45f), drop = Mathf.Clamp01((k - 0.35f) / 0.65f);
                log.position = from + new Vector3(-7.5f * roll - 2f * drop, 0.35f * Mathf.Sin(roll * Mathf.PI) - 16f * drop * drop, 1.6f * roll);
                log.rotation = Quaternion.Euler(roll * 190f, 0f, drop * 55f) * rot;
            });
            log.gameObject.SetActive(false);
        }

        void ShowHeart()
        {
            if (HeartSeen) return;
            HeartSeen = true;
            heartVeil.relevant = false;
            heart.available = true;
            Cue.Show(heartRenderers, true);
            AudioManager.Play(Sfx.Reveal, heart.transform.position);
            FxFactory.Burst(FxKind.Sparkle, heart.transform.position + Vector3.up, Cue.Caleane, 2f);
            StartCoroutine(Cue.Over(0.6f, k => heart.transform.localScale = Vector3.one * Mathf.Max(0.02f, Cue.Pop(k))));
        }

        IEnumerator Purify(ChameleonCharacter by)
        {
            Purified = true;
            heart.available = false;
            AffectionGauge.Add(4f, by);
            AudioManager.Play(Sfx.Crack, heart.transform.position);
            GroupCamera.Shake(0.14f, 0.4f);
            FxFactory.Burst(FxKind.Confetti, heart.transform.position + Vector3.up, new Color(1f, 0.55f, 0.8f), 2f);
            foreach (var t in traps) t.Active = false;
            StartCoroutine(Cue.Over(0.5f, k => heart.transform.localScale = Vector3.one * Mathf.Max(0.001f, 1f - k)));
            for (int i = thistles.Length - 1; i >= 0; i--)
            {
                StartCoroutine(Bloom(i));
                yield return new WaitForSeconds(0.25f);
            }
            yield return OpenGate();
        }

        void Swap(int i)
        {
            thistles[i].Bloom();
            Cue.Show(thistles[i].GetComponentsInChildren<Renderer>(), false);
            blossoms[i].SetActive(true);
        }

        IEnumerator Bloom(int i)
        {
            Swap(i);
            var flower = blossoms[i].transform;
            Vector3 full = flower.localScale;
            FxFactory.Burst(FxKind.Leaves, thistles[i].muzzle.position, new Color(1f, 0.6f, 0.85f), 2.4f);
            AudioManager.Play(Sfx.Success, thistles[i].muzzle.position, 0.4f);
            yield return Cue.Over(0.9f, k => flower.localScale = full * Mathf.Lerp(0.6f, 1f, Cue.Pop(k)));
        }

        IEnumerator OpenGate()
        {
            flowerGate.gameObject.SetActive(true);
            yield return Cue.Over(1.1f, k =>
            {
                thornGate.localScale = new Vector3(1f, Mathf.Max(0.01f, 1f - Cue.Smooth(k * 1.4f)), 1f);
                flowerGate.localScale = new Vector3(1f, Mathf.Max(0.02f, Cue.Pop(k)), 1f);
            });
            thornGate.gameObject.SetActive(false);
            gateBlock.enabled = false;
        }

        protected override void OnForceComplete()
        {
            LogGone = HeartSeen = Purified = true;
            logPush.available = heart.available = heartVeil.relevant = false;
            logBlock.enabled = gateBlock.enabled = false;
            log.gameObject.SetActive(false);
            thornGate.gameObject.SetActive(false);
            flowerGate.gameObject.SetActive(true);
            Cue.Show(heartRenderers, false);
            foreach (var t in traps) t.Active = false;
            for (int i = 0; i < thistles.Length; i++) Swap(i);
        }

        // ------------------------------------------------------------------ bots et indices

        /// <summary>La coquille suivante n'est visée que lorsque tout le monde a rejoint la précédente.</summary>
        void Advance()
        {
            if (stage >= shelters.Length - 1 || stage == 1 && !LogGone) return;
            float z = shelters[stage].position.z;
            if (Cue.Everyone(c => c.Feet.z > z - ArrivedNear)) stage++;
        }

        /// <summary>Le tronçon entre ici et là est-il calme assez longtemps pour courir ?</summary>
        bool Calm(float fromZ, float toZ)
        {
            foreach (var t in thistles)
            {
                if (t.Bloomed || !t.Alert || t.toZ < fromZ || t.fromZ > toZ) continue;
                if (t.Current == Chardon.Phase.Fire || t.Current == Chardon.Phase.Charge && t.PhaseLeft < 0.9f) return false;
            }
            return true;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (Purified) return gateBlock.enabled ? BotOrder.Wait(heartStand.position + Formation(bot), heart.transform.position, "regarde refleurir") : DefaultOrder(bot);
            Vector3 goal = Behind(shelters[stage], bot);
            bool arrived = bot.Feet.z > shelters[stage].position.z - ArrivedNear, last = stage == shelters.Length - 1;
            if (arrived && stage == 1 && !LogGone && bot.Id == CharacterId.Caleo && Ready(bot, logStand.position))
                return BotOrder.Power(logStand.position, log.position, "pousse le tronc");
            if (arrived && last && !HeartSeen && bot.Id == CharacterId.Caleane) return BotOrder.Power(goal, heart.transform.position, "cherche le cœur des ronces");
            if (arrived && last && HeartSeen && bot.Id == CharacterId.Caleo && Ready(bot, heartStand.position))
                return BotOrder.Power(heartStand.position, heart.transform.position, "frappe le cœur");
            if (Mathf.Abs(bot.Feet.z - goal.z) > 1.4f && !Ready(bot, goal)) return BotOrder.Stay(bot.Feet, thistles[0].muzzle.position, "attend la fin de la salve");
            return BotOrder.MoveTo(goal, 0.7f, note: "file à l'abri");
        }

        /// <summary>À découvert ou sous le dôme, on fonce ; à l'abri, on attend l'accalmie.</summary>
        bool Ready(ChameleonCharacter bot, Vector3 goal)
        {
            bool exposed = !Array.Exists(thistles, t => t.Sheltered(bot.Feet));
            return bot.IsShielded || exposed || Calm(Mathf.Min(bot.Feet.z, goal.z), Mathf.Max(bot.Feet.z, goal.z));
        }

        static Vector3 Behind(Transform shelter, ChameleonCharacter c)
        {
            Vector3 f = Formation(c);
            return shelter.position + new Vector3(f.x * 0.55f - 0.2f, 0f, f.z * 1.1f);
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (Purified) return null;
            if (!LogGone) return "D'abri en abri, ou serrés sous le dôme de Caléon. Caléo, le tronc !";
            return HeartSeen ? "Caléo : frappe le cœur des ronces !" : "Caléane : d'où viennent ces ronces ?";
        }
    }
}
