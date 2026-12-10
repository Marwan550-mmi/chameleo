using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Caléon — Bouclier collectif : un dôme vert de 3,2 m de rayon se déploie autour de lui et le suit. Tout caméléon sous le dôme
    /// est protégé (ceux qui y entrent pendant l'effet aussi ; qui en sort n'est plus couvert). Le dôme encaisse 4 coups
    /// (projectiles, rafales, coups d'ennemis), dure 6 s et se recharge en 14 s : il ouvre une fenêtre de sécurité, il ne rend pas
    /// l'équipe invincible.
    /// </summary>
    public class ShieldPower : PowerAbility
    {
        ShieldPool pool;

        /// <summary>Allié protégé le plus proche lors de la dernière activation (null si Caléon était seul).</summary>
        public ChameleonCharacter LastProtectedAlly { get; private set; }
        public ShieldPool Pool => pool != null && pool.Active ? pool : null;
        public int ProtectedCount => Pool != null ? Pool.members.Count : 0;
        public float Radius => Settings.range;

        protected override bool Execute()
        {
            int hits = Mathf.Max(1, Settings.hits);
            pool = new ShieldPool { guardian = Owner, hits = hits, capacity = hits, until = Time.time + Settings.duration, radius = Settings.range };
            pool.Open();
            Owner.ApplyShield(pool);
            RefreshMembers();
            LastProtectedAlly = NearestAlly();
            if (LastProtectedAlly) AffectionGauge.Add(3f, Owner);
            TeamShieldDome.Create(pool, Owner.Definition.color);
            AudioManager.Play(Sfx.ShieldUp, Owner.Center);
            FxFactory.Pulse(Owner.Feet + Vector3.up * 0.05f, Settings.range, Owner.Definition.color);
            GameEvents.RaisePowerHit(Owner, PowerType.Bouclier, pool.members.Count);
            return true;
        }

        /// <summary>Allié le plus proche sous le dôme.</summary>
        public ChameleonCharacter NearestAlly()
        {
            ChameleonCharacter best = null;
            float bestD = float.MaxValue;
            foreach (var c in ChameleonCharacter.All)
            {
                if (c == Owner || c.IsRespawning) continue;
                if (pool != null ? !pool.members.Contains(c) : Vector3.Distance(c.Center, Owner.Center) > Settings.range) continue;
                float d = Vector3.Distance(c.Center, Owner.Center);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        protected override void OnActiveTick(float dt)
        {
            if (pool == null) return;
            if (!pool.Active) { ActiveRemaining = Mathf.Min(ActiveRemaining, 0.0001f); return; }     // dôme brisé : le pouvoir s'arrête
            RefreshMembers();
        }

        /// <summary>Qui est sous le dôme est protégé ; qui en sort ne l'est plus (Caléon reste toujours couvert).</summary>
        void RefreshMembers()
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c == Owner) continue;
                bool inside = !c.IsRespawning && pool.Covers(c.Feet + Vector3.up * 0.5f);
                if (inside && c.Shield != pool) c.ApplyShield(pool);
                else if (!inside && c.Shield == pool) c.ClearShield(pool);
            }
        }

        protected override void OnEnd()
        {
            pool?.End();
            pool = null;
        }
    }
}
