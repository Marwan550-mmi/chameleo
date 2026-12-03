using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>
    /// Palier 6 — Le nénuphar circulaire : règle collective. Si un seul tombe, tout le groupe tombe. Les petits
    /// nénuphars ne portent qu'un caméléon ; quand les quatre sont sur le nénuphar du cercle, le dernier nénuphar
    /// remonte. Le cercle s'enfonce si le groupe n'est pas réuni à temps.
    /// </summary>
    public class Palier6NenupharCirculaire : PuzzleZone
    {
        public override bool WaitingOnUnsafeGroundExpected => true;
        public WaterVolume pond;
        public Transform padA, padB, center, nearStand, farStand;
        public float padRadius = 0.7f, centerRadius = 1.55f, window = 15f;
        public Renderer centerRenderer;
        public Renderer[] slotLights = new Renderer[0];

        bool bRaised, falling, padBReady;
        float firstOnCenter = -1f;
        Vector3 padBRest;
        public int GroupFalls { get; private set; }
        public bool PadBRaised => bRaised;

        void Start() => InitPadB();

        void InitPadB()
        {
            if (padBReady || !padB) return;
            padBReady = true;
            padBRest = padB.position;
            SetPadB(false, true);
        }

        public override void Begin()
        {
            base.Begin();
            InitPadB();
            if (pond) pond.CharacterFell += c => GroupFall($"{c.DisplayName} est tombé");
        }

        protected override void Update()
        {
            base.Update();
            if (!IsStarted || IsComplete || falling) return;
            int onA = 0, onB = 0, onCenter = 0, active = 0;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c.IsRespawning) continue;
                active++;
                if (On(c, padA, padRadius)) onA++;
                if (On(c, padB, padRadius)) onB++;
                bool here = On(c, center, centerRadius);
                if (here) onCenter++;
                if ((int)c.Id < slotLights.Length) MaterialLibrary.SetEmission(slotLights[(int)c.Id], here ? c.Definition.color * 2.5f : Color.black);
            }
            if (onA > 1 || onB > 1) { GroupFall("deux caméléons sur le même petit nénuphar"); return; }
            if (onCenter > 0 && firstOnCenter < 0f) firstOnCenter = Time.time;
            if (!bRaised && active > 0 && onCenter == active)
            {
                SetPadB(true, false);
                NotificationCenter.Post(NoticeKind.Success, "Le cercle est complet : le nénuphar suivant remonte !", UITheme.Success);
                AudioManager.Play(Sfx.Ring, center.position);
            }
            if (!bRaised && firstOnCenter >= 0f && Time.time - firstOnCenter > window) GroupFall("le cercle s'est enfoncé");
            if (centerRenderer)
            {
                float urgency = firstOnCenter >= 0f && !bRaised ? Mathf.Clamp01((Time.time - firstOnCenter) / window) : 0f;
                MaterialLibrary.SetEmission(centerRenderer, Color.Lerp(new Color(0.2f, 0.5f, 0.25f), new Color(1f, 0.3f, 0.2f), urgency) * (0.6f + urgency));
            }
        }

        public static bool On(ChameleonCharacter c, Transform pad, float radius)
        {
            Vector3 d = c.Feet - pad.position;
            float y = d.y;
            d.y = 0f;
            return d.magnitude <= radius && y > -0.4f && y < 0.8f && c.Motor.IsGrounded;
        }

        public void GroupFall(string reason)
        {
            if (falling || IsComplete) return;
            falling = true;
            GroupFalls++;
            NotificationCenter.Post(NoticeKind.Failure, GameText.CollectiveFall + " " + GameText.Retry(), new Color(1f, 0.6f, 0.4f), "chute-collective", 5f);
            foreach (var c in ChameleonCharacter.All.ToArray())
            {
                if (IsPastExit(c)) continue;
                c.Motor.Velocity = Vector3.up * 3f;
                c.FallAndRespawn("chute collective", 1f);
            }
            StartCoroutine(ResetAfter(1.6f));
        }

        IEnumerator ResetAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            SetPadB(false, false);
            firstOnCenter = -1f;
            falling = false;
        }

        void SetPadB(bool up, bool instant)
        {
            bRaised = up;
            foreach (var col in padB.GetComponentsInChildren<Collider>()) col.enabled = up;
            Vector3 target = padBRest + (up ? Vector3.zero : Vector3.down * 0.9f);
            if (instant) padB.position = target;
            else StartCoroutine(MovePadB(target));
        }

        IEnumerator MovePadB(Vector3 target)
        {
            while ((padB.position - target).sqrMagnitude > 0.0001f)
            {
                padB.position = Vector3.MoveTowards(padB.position, target, Time.deltaTime * 1.5f);
                yield return null;
            }
        }

        Vector3 Slot(ChameleonCharacter c)
        {
            float a = (int)c.Id * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
            return center.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.75f;
        }

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (IsPastExit(bot)) return DefaultOrder(bot);
            if (falling) return BotOrder.Idle("chute collective");
            Vector3 queue = nearStand.position - nearStand.forward * 1.6f + Formation(bot);
            if (On(bot, padB, padRadius + 0.2f)) return BotOrder.Jump(bot.Feet, farStand.position, "dernier saut");
            if (On(bot, center, centerRadius + 0.2f))
            {
                if (!bRaised) return BotOrder.Stay(Slot(bot), center.position, "tient sa place dans le cercle");
                return IsNextToLeave(bot) && Free(padB) ? BotOrder.Jump(Slot(bot), padB.position, "saute sur le nénuphar remonté") : BotOrder.Stay(Slot(bot), padB.position, "attend");
            }
            if (On(bot, padA, padRadius + 0.2f)) return BotOrder.Jump(bot.Feet, Slot(bot), "rejoint le cercle");
            if (!GroupReady() || bRaised) return BotOrder.Stay(queue, center.position, "attend le groupe");
            if (IsNextToEnter(bot) && Free(padA)) return BotOrder.Jump(nearStand.position, padA.position, "saute sur le petit nénuphar");
            return BotOrder.Stay(queue, center.position, "attend son tour");
        }

        bool Free(Transform pad)
        {
            foreach (var c in ChameleonCharacter.All)
                if (On(c, pad, padRadius + 0.3f) || (!c.Motor.IsGrounded && c.State == CharacterState.Normal && Vector3.Distance(c.Feet, pad.position) < 3.2f)) return false;
            return true;
        }

        bool GroupReady()
        {
            foreach (var c in ChameleonCharacter.All)
                if (c.IsHuman && !IsPastExit(c) && Vector3.Distance(c.Feet, nearStand.position) > 6f && !On(c, center, centerRadius) && !On(c, padA, padRadius)) return false;
            return true;
        }

        bool IsNextToEnter(ChameleonCharacter bot)
        {
            foreach (var c in ChameleonCharacter.All)
                if (!c.IsHuman && (int)c.Id < (int)bot.Id && !On(c, center, centerRadius) && !IsPastExit(c)) return false;
            return true;
        }

        bool IsNextToLeave(ChameleonCharacter bot)
        {
            foreach (var c in ChameleonCharacter.All)
                if (!c.IsHuman && (int)c.Id < (int)bot.Id && On(c, center, centerRadius)) return false;
            return true;
        }

        public override string HintFor(ChameleonCharacter c)
        {
            if (IsPastExit(c)) return null;
            if (On(c, center, centerRadius) && !bRaised) return "Restez tous les quatre sur le cercle !";
            return "Un petit nénuphar = un seul caméléon. Si l'un tombe, tout le groupe recommence.";
        }
    }
}
