using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Silhouette de lumière du caméléon utile : dans le mini-trailer, elle s'avance vers l'épreuve et fait le geste attendu (frapper,
    /// sonder, révéler, protéger) avec l'effet de son pouvoir. On comprend quoi faire sans lire, et rien de caché n'est dévoilé.
    /// Elle ne touche à rien : aucun collider, aucun effet sur le jeu.
    /// </summary>
    public class TrialGhost : MonoBehaviour
    {
        const float WalkTime = 1.1f, Appear = 0.3f, StandOff = 1.2f, WalkFrom = 2.4f, SnapRadius = 1f, MaxRise = 2.5f, EntryStep = 3f;

        Animation anim;
        Vector3 from, to, target;
        float bornAt, dieAt;
        bool acted;
        Transform carrier;
        Vector3 boarded;
        CharacterDefinition definition;
        GameObject dome;
        Vector3 size = Vector3.one;

        public Vector3 Stand => to;
        public bool Acted => acted;

        /// <summary>Place la silhouette au plus près du sujet, sur un sol où l'on peut marcher ; null si aucun endroit ne convient.</summary>
        public static TrialGhost Create(ChameleonCharacter hero, Vector3 subject, Vector3 cameFrom, float life)
        {
            if (!FindStand(hero, subject, cameFrom, out var start, out var stand)) return null;
            var ghost = new GameObject("Silhouette_" + hero.DisplayName).AddComponent<TrialGhost>();
            ghost.Init(hero, start, stand, subject, life);
            return ghost;
        }

        /// <summary>Silhouette posée à un endroit choisi par l'épreuve ; <paramref name="ride"/> l'emporte avec lui (le lotus qui monte).</summary>
        public static TrialGhost Place(ChameleonCharacter hero, Vector3 start, Vector3 stand, Vector3 subject, Transform ride, float life)
        {
            if (!hero || !hero.Visual || !hero.Visual.Root) return null;
            var ghost = new GameObject("Silhouette_" + hero.DisplayName).AddComponent<TrialGhost>();
            ghost.Init(hero, start, stand, subject, life);
            ghost.carrier = ride;
            if (ride) ghost.boarded = ride.position;
            return ghost;
        }

        /// <summary>Le joueur a compris : elle s'efface tout de suite, en douceur.</summary>
        public void Fade() => dieAt = Mathf.Min(dieAt, Time.time + Appear);

        /// <summary>Où elle fera son geste (la caméra du trailer vise cet endroit).</summary>
        public static bool FindStand(ChameleonCharacter hero, Vector3 subject, Vector3 cameFrom, out Vector3 from, out Vector3 at)
        {
            from = at = subject;
            if (!hero || !hero.Visual || !hero.Visual.Root) return false;
            Vector3 back = cameFrom - subject;
            back.y = 0f;
            float length = back.magnitude;
            if (length < 0.5f) return false;
            back /= length;
            // ce qui est caché le reste : pour sonder ou révéler, la silhouette fait le geste depuis l'entrée, jamais sur la bonne réponse
            bool senses = hero.Definition.power.type == PowerType.Anticipation || hero.Definition.power.type == PowerType.Revelation;
            for (float d = senses ? Mathf.Max(StandOff, length - EntryStep) : StandOff; d < length; d += 0.8f)
            {
                Vector3 p = subject + back * d;
                p.y = Mathf.Lerp(subject.y, cameFrom.y, d / length);
                if (!NavMesh.SamplePosition(p, out var stand, SnapRadius + MaxRise, NavMesh.AllAreas) || Flat(stand.position - p) > SnapRadius || !Plain(stand.position)) continue;
                Vector3 start = stand.position + back * WalkFrom;
                start = NavMesh.SamplePosition(start, out var s, MaxRise, NavMesh.AllAreas) && Flat(s.position - start) < SnapRadius ? s.position : stand.position;
                from = start;
                at = stand.position;
                return true;
            }
            return false;
        }

        /// <summary>Sol ordinaire : ni pierre branlante, ni feuille, ni pont (elle ne doit pas désigner un appui).</summary>
        static bool Plain(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out var hit, 1.6f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
            && !hit.collider.GetComponentInParent<UnsafeGround>() && !hit.collider.GetComponentInParent<Level01.SinkingPlatform>()
            && !hit.collider.GetComponentInParent<Level04.FragileLeaf>();

        void Init(ChameleonCharacter hero, Vector3 start, Vector3 stand, Vector3 subject, float life)
        {
            from = start;
            to = stand;
            target = subject;
            bornAt = Time.time;
            dieAt = Time.time + life;
            definition = hero.Definition;
            var body = Instantiate(hero.Visual.Root.gameObject, transform, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            body.transform.localScale = size = Vector3.one;
            var glass = new Material(MaterialLibrary.Transparent(new Color(definition.color.r, definition.color.g, definition.color.b, 0.55f), 0.5f));
            glass.EnableKeyword("_EMISSION");
            glass.SetColor("_EmissionColor", definition.color * 0.9f);
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = glass;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.enabled = true;
            }
            anim = body.GetComponentInChildren<Animation>();
            transform.position = from;
            Face();
            Clip(Flat(to - from) > 0.5f ? "Walk" : "Idle");
            transform.localScale = Vector3.zero;
            FxFactory.Burst(FxKind.Sparkle, from + Vector3.up * 0.6f, definition.color, 1f);
        }

        void Clip(string name)
        {
            if (!anim || anim.GetClip(name) == null) return;
            anim[name].time = 0f;
            anim.CrossFade(name, 0.12f);
        }

        void Face()
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
        }

        void Update()
        {
            float t = Time.time - bornAt;
            if (Time.time >= dieAt) { Destroy(gameObject); return; }
            transform.localScale = size * Mathf.Min(Mathf.SmoothStep(0f, 1f, t / Appear), Mathf.SmoothStep(0f, 1f, (dieAt - Time.time) / Appear));
            transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(t / WalkTime)) + (carrier ? carrier.position - boarded : Vector3.zero);
            Face();
            if (!acted && t >= WalkTime) Act();
        }

        void Act()
        {
            acted = true;
            Color c = definition.color;
            Vector3 at = transform.position + Vector3.up * 0.1f;
            Clip("Magic");
            switch (definition.power.type)
            {
                case PowerType.Force:
                    FxFactory.Burst(FxKind.Dust, Vector3.Lerp(at, target, 0.7f) + Vector3.up * 0.5f, new Color(0.8f, 0.7f, 0.55f), 1.5f);
                    FxFactory.Pulse(at, 2.4f, c);
                    GroupCamera.Shake(0.12f, 0.25f);
                    AudioManager.Play(Sfx.Force, at);
                    break;
                case PowerType.Bouclier:
                    dome = FxFactory.CreateShieldBubble(transform, c, 1.5f);
                    AudioManager.Play(Sfx.ShieldUp, at);
                    break;
                case PowerType.Anticipation:
                    FxFactory.Pulse(at, 6f, c);
                    FxFactory.Pulse(at, 3.5f, c);
                    AudioManager.Play(Sfx.Anticipate, at);
                    break;
                default:
                    FxFactory.Pulse(at, 5f, c);
                    FxFactory.Burst(FxKind.Sparkle, at + Vector3.up, c, 2f);
                    AudioManager.Play(Sfx.Reveal, at);
                    break;
            }
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
