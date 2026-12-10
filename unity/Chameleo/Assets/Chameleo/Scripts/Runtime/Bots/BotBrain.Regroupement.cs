using UnityEngine;
using UnityEngine.AI;

namespace Chameleo
{
    /// <summary>
    /// Regroupement pendant une attente souple (<see cref="BotOrder.Wait"/>) : quand un coéquipier est retenu au bord de l'image
    /// du côté opposé à ce bot, le bot qui attend se rapproche de lui de quelques mètres, pour que le cadre lui rende de la place.
    ///  - seulement par un chemin court et complet du NavMesh, sur un sol ferme (ni vide, ni eau, ni appui fragile, pas au bord
    ///    d'un trou) et loin des dangers ; au plus <see cref="RegroupLeash"/> m de son point d'attente ;
    ///  - le décalage reste acquis tant que l'ordre d'attente ne change pas (pas d'allers-retours) ; il est abandonné si le
    ///    coéquipier tombe, ou quand il revient vers le point d'attente sans plus être retenu ;
    ///  - les ordres qui tiennent un mécanisme, couvrent un coéquipier ou gardent un poste (<see cref="BotOrder.Stay"/>) n'en
    ///    profitent jamais.
    /// </summary>
    public partial class BotBrain
    {
        const float RegroupLeash = 4f, RegroupKeep = 2.5f, RegroupStep = 1f, RegroupMinGap = 3f, RegroupDelay = 0.6f,
                    RegroupRetry = 0.5f, RegroupEdge = 1f, RegroupDangerGap = 3f, RegroupMaxClimb = 0.8f, RegroupDetour = 1.4f;

        /// <summary>Coéquipier que ce bot rejoint pendant son attente (null s'il attend à son point).</summary>
        public ChameleonCharacter RegroupingWith { get; private set; }

        bool regroupKnown;
        Vector3 regroupBase, regroupOffset;
        float mateHeldSince = -1f, nextRegroupTry;
        NavMeshPath regroupPath;

        /// <summary>Point où attendre : le point de l'ordre, décalé vers un coéquipier retenu au bord pour une attente souple.</summary>
        Vector3 WaitPoint(BotOrder o)
        {
            if (!o.flexible) { RegroupingWith = null; return o.point; }
            if (!regroupKnown || Flat(o.point - regroupBase) > 0.6f) ResetRegroup(o.point);
            if (RegroupingWith && (RegroupingWith.IsRespawning || Returned(RegroupingWith, o.point))) { regroupOffset = Vector3.zero; RegroupingWith = null; }
            var mate = HeldMate();
            if (!mate) { mateHeldSince = -1f; return o.point + regroupOffset; }
            if (mateHeldSince < 0f) mateHeldSince = Time.time;
            if (Time.time - mateHeldSince < RegroupDelay || Time.time < nextRegroupTry) return o.point + regroupOffset;
            nextRegroupTry = Time.time + RegroupRetry;
            // un nouveau décalage seulement s'il rapproche vraiment (le coéquipier a pu bouger) : pas de piétinement
            if (TryRegroup(o.point, mate, out var offset)
                && Flat(o.point + offset - mate.Feet) < Flat(o.point + regroupOffset - mate.Feet) - 0.5f)
            {
                regroupOffset = offset;
                RegroupingWith = mate;
            }
            return o.point + regroupOffset;
        }

        /// <summary>Le coéquipier rejoint n'est plus retenu et revient vers le point d'attente : le bot y retourne aussi.</summary>
        bool Returned(ChameleonCharacter mate, Vector3 point) =>
            !CameraFrameLimit.IsHeld(mate) && Flat(mate.Feet - point) < Flat(regroupOffset) + RegroupKeep;

        void ResetRegroup(Vector3 point)
        {
            regroupKnown = true;
            regroupBase = point;
            regroupOffset = Vector3.zero;
            RegroupingWith = null;
            mateHeldSince = -1f;
        }

        /// <summary>Coéquipier retenu au bord de l'image qui cherche à s'éloigner du côté où se trouve ce bot (le plus éloigné d'abord).</summary>
        ChameleonCharacter HeldMate()
        {
            ChameleonCharacter best = null;
            float bestGap = RegroupMinGap;
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c == self || c.IsRespawning || !CameraFrameLimit.IsHeld(c)) continue;
                Vector3 away = self.Feet - c.Feet;
                away.y = 0f;
                float behind = -Vector3.Dot(away, CameraFrameLimit.Outward(c));     // > 0 : ce bot est du côté que l'autre veut quitter
                if (behind > bestGap) { bestGap = behind; best = c; }
            }
            return best;
        }

        /// <summary>Plus grand pas sûr (par mètre, du plus loin au plus près) du point d'attente vers le coéquipier.</summary>
        bool TryRegroup(Vector3 basePoint, ChameleonCharacter mate, out Vector3 offset)
        {
            offset = Vector3.zero;
            Vector3 to = mate.Feet - basePoint;
            to.y = 0f;
            float d = to.magnitude;
            float reach = Mathf.Min(RegroupLeash, d - RegroupKeep);
            if (reach < RegroupStep || !NavMesh.SamplePosition(basePoint, out var from, 1.5f, NavMesh.AllAreas)) return false;
            if (regroupPath == null) regroupPath = new NavMeshPath();
            for (float s = reach; s >= RegroupStep - 0.01f; s -= RegroupStep)
            {
                if (!NavMesh.SamplePosition(basePoint + to / d * s, out var hit, 0.6f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(hit.position.y - from.position.y) > RegroupMaxClimb) continue;                 // pas d'un étage à l'autre
                if (!NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, regroupPath)
                    || regroupPath.status != NavMeshPathStatus.PathComplete) continue;
                if (Length(regroupPath.corners) > s * RegroupDetour + 1f) continue;                          // un détour n'est plus un rapprochement
                if (!SafeStand(hit.position) || !SafeWalk(regroupPath.corners)) continue;
                offset = hit.position - basePoint;
                offset.y = 0f;
                return true;
            }
            return false;
        }

        /// <summary>Sol ferme sous ce point et tout autour (pas au bord d'un trou ni de l'eau), aucun danger à proximité.</summary>
        static bool SafeStand(Vector3 p)
        {
            if (!FirmGround(p)) return false;
            for (int k = 0; k < 8; k++)
                if (!FirmGround(p + Quaternion.Euler(0f, 45f * k, 0f) * Vector3.forward * RegroupEdge)) return false;
            foreach (var danger in Registry<IDanger>.All)
                if (danger != null && Flat(danger.DangerPosition - p) < RegroupDangerGap) return false;
            return true;
        }

        static bool SafeWalk(Vector3[] pathCorners)
        {
            for (int i = 1; i < pathCorners.Length; i++)
            {
                float len = Flat(pathCorners[i] - pathCorners[i - 1]);
                for (float t = 0.5f; t < len; t += 0.5f)
                    if (!FirmGround(Vector3.Lerp(pathCorners[i - 1], pathCorners[i], t / len))) return false;
            }
            return true;
        }

        static bool FirmGround(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var hit, 1.8f, Layers.SolidMask, QueryTriggerInteraction.Ignore) && !Treacherous(hit);

        static float Length(Vector3[] pathCorners)
        {
            float total = 0f;
            for (int i = 1; i < pathCorners.Length; i++) total += Vector3.Distance(pathCorners[i - 1], pathCorners[i]);
            return total;
        }
    }
}
