using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleo.Level03
{
    /// <summary>
    /// Palier 5 — Le nid de la Lucioche : sortir du cercle rouge avant qu'elle ne tombe. Après trois piqués esquivés, elle se calme et le
    /// rideau de cristal s'ouvre. On ne l'attaque jamais, et une équipe qui se fait souvent toucher passe quand même, un peu plus tard.
    /// </summary>
    public class NidLucioche : PuzzleZone
    {
        public const int DodgesNeeded = 3, DivesAtMost = 6;
        const float CurtainTime = 1.6f, DodgeMargin = 0.9f;
        static readonly Color Everyone = new Color(1f, 0.86f, 0.55f);

        public LuciocheDuNid lucioche;
        [Tooltip("Où l'équipe et la Lucioche se tiennent, un point par piqué esquivé")] public Transform[] places = new Transform[0];
        public Transform curtain;
        public Collider curtainBody;

        public bool Calm { get; private set; }
        public override int StepsDone => Mathf.Min(lucioche.Dodged, DodgesNeeded);
        Renderer[] curtainParts = new Renderer[0];
        int shownSteps = -1;

        Vector3 Place => places[Mathf.Min(StepsDone, places.Length - 1)].position;

        void Start()
        {
            if (curtain) curtainParts = curtain.GetComponentsInChildren<Renderer>();
            if (!Calm) lucioche.Nest = Place;
        }

        public override void Begin()
        {
            base.Begin();
            if (!Calm) lucioche.Wake();
        }

        protected override void Update()
        {
            base.Update();
            if (Calm || !IsStarted) return;
            lucioche.Nest = Place;
            if (StepsDone != shownSteps) ShowProgress();
            bool settled = lucioche.Now == LuciocheDuNid.Mood.Rising;                // on la voit d'abord atterrir
            if (settled && (lucioche.Dodged >= DodgesNeeded || lucioche.Dives >= DivesAtMost)) CalmDown(true);
        }

        /// <summary>Le rideau de cristal s'éclaire un peu plus à chaque piqué esquivé.</summary>
        void ShowProgress()
        {
            bool gained = shownSteps >= 0;
            shownSteps = StepsDone;
            foreach (var r in curtainParts) MaterialLibrary.SetEmission(r, Everyone * (0.05f + 0.22f * shownSteps));
            if (!gained) return;
            AudioManager.Play(Sfx.Ring, lucioche.transform.position, 0.8f);
            lucioche.rig.Shine(0.45f + 0.12f * shownSteps);
        }

        void CalmDown(bool show)
        {
            Calm = true;
            lucioche.SetFree(show);
            if (curtainBody) curtainBody.enabled = false;
            if (show && isActiveAndEnabled) { StartCoroutine(OpenCurtain()); Refine("La Lucioche est calmée, le passage est ouvert !"); }
            else if (curtain) curtain.gameObject.SetActive(false);
        }

        IEnumerator OpenCurtain()
        {
            AudioManager.Play(Sfx.Rumble, curtain.position);
            Vector3 full = curtain.localScale;
            for (float t = 0f; t < CurtainTime; t += Time.deltaTime)
            {
                curtain.localScale = new Vector3(full.x, full.y * Mathf.Max(0.01f, 1f - Mathf.SmoothStep(0f, 1f, t / CurtainTime)), full.z);
                yield return null;
            }
            curtain.gameObject.SetActive(false);
        }

        protected override void OnForceComplete() { StopAllCoroutines(); CalmDown(false); }

        // ------------------------------------------------------------------ bots, indice

        public override BotOrder GetOrder(ChameleonCharacter bot)
        {
            if (Calm || IsPastExit(bot)) return DefaultOrder(bot);
            if (!lucioche.MarkVisible) return BotOrder.MoveTo(Place + Formation(bot) * 1.4f, 0.6f, note: "guette la Lucioche");
            Vector3 away = bot.Feet - lucioche.Impact;
            away.y = 0f;
            if (away.magnitude > lucioche.impactRadius + 0.5f) return BotOrder.Stay(bot.Feet, lucioche.transform.position, "reste hors du cercle");
            return BotOrder.MoveTo(WayOut(bot, away), 0.3f, direct: true, note: "sort du cercle rouge");
        }

        /// <summary>La sortie du cercle la plus proche où l'on peut marcher (jamais dans une paroi).</summary>
        Vector3 WayOut(ChameleonCharacter bot, Vector3 away)
        {
            if (away.sqrMagnitude < 0.05f) away = Formation(bot);
            float reach = lucioche.impactRadius + DodgeMargin;
            foreach (float turn in new[] { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f })
            {
                Vector3 p = lucioche.Impact + Quaternion.Euler(0f, turn, 0f) * away.normalized * reach;
                if (NavMesh.SamplePosition(p, out var hit, 0.4f, NavMesh.AllAreas)) return hit.position;
            }
            return lucioche.Impact + away.normalized * reach;
        }

        public override string HintFor(ChameleonCharacter c) => Calm ? null : "Sortez du cercle rouge avant qu'elle ne tombe.";
    }
}
