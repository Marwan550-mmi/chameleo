using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caléane — Prisme : rayon 10 m, 7 s, recharge 12 s. Elle sent les indices cachés (sa manette l'appelle) ; son prisme fait
    /// apparaître sur la télé l'indice le plus utile et toutes les couleurs cachées à portée, reliés à elle par un fil de lumière.
    /// </summary>
    public class RevealPower : PowerAbility
    {
        const float ShownFor = 20f;

        protected override float MissCooldown => 1f;
        protected override bool CanSense => true;
        public IRevealable LastRevealed { get; private set; }
        public int LastRevealedCount { get; private set; }

        readonly Dictionary<IRevealable, float> shown = new Dictionary<IRevealable, float>();   // indices déjà montrés à l'équipe

        /// <summary>Un indice caché à portée que l'équipe n'a pas encore vu : la manette de Caléane l'appelle.</summary>
        public override bool Senses => IsReady && Owner && Settings != null && FindHint(true) != null;

        bool Shown(IRevealable r) => shown.TryGetValue(r, out float at) && Time.time - at < ShownFor;

        public IRevealable FindHint() => FindHint(false);

        IRevealable FindHint(bool freshOnly)
        {
            IRevealable best = null;
            float bestScore = float.MaxValue;
            foreach (var r in Registry<IRevealable>.All)
            {
                if (r == null || !r.IsRevealRelevant || freshOnly && Shown(r)) continue;
                float d = Vector3.Distance(r.RevealPosition, Owner.Center);
                if (d > Settings.range) continue;
                float score = d - r.RevealPriority * 1.5f;
                if (score < bestScore) { bestScore = score; best = r; }
            }
            return best;
        }

        /// <summary>
        /// Prisme : l'indice le plus utile à portée, plus toutes les couleurs cachées à portée (leviers, symboles) en même temps —
        /// l'équipe voit les couleurs et fait le lien elle-même ; Caléane ne désigne jamais la solution.
        /// </summary>
        protected override bool Execute()
        {
            var hint = FindHint();
            FxFactory.Pulse(Owner.Feet, Settings.range, Owner.Definition.color);
            int count = 0;
            if (hint != null) { Show(hint); count++; }
            var clues = PrismClue.All;
            for (int i = clues.Count - 1; i >= 0; i--)
            {
                var clue = clues[i];
                if (!clue || ReferenceEquals(clue, hint) || !clue.IsRevealRelevant) continue;
                // un symbole de la même énigme vient de l'entraîner : il compte aussi, même de l'autre côté du ravin
                if (!clue.JustRevealed && Vector3.Distance(clue.RevealPosition, Owner.Center) > Settings.range) continue;
                Show(clue);
                hint ??= clue;
                count++;
            }
            LastRevealedCount = count;
            if (count == 0)
            {
                Say("Rien à révéler ici");
                return false;
            }
            LastRevealed = hint;
            AudioManager.Play(Sfx.Reveal, hint.RevealPosition);
            FxFactory.Pulse(Owner.Feet + Vector3.up * 0.05f, 4f, Owner.Definition.color);
            GameEvents.RaisePowerHit(Owner, PowerType.Revelation, count);
            return true;
        }

        void Show(IRevealable r)
        {
            r.Reveal(Settings.duration, Owner);
            shown[r] = Time.time;
            FxFactory.Pulse(r.RevealPosition, 2.5f, Owner.Definition.color);
            PowerMark.Link(Owner.Center, r.RevealPosition, Owner.Definition.color, Settings.duration + 1f);   // lien lumineux Caléane → indice
        }
    }
}
