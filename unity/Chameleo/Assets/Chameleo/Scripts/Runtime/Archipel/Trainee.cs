using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Archipel
{
    /// <summary>Ruban de couleur laissé dans l'air par un cerf-volant : il file vers nous et garde la courbe du vol.</summary>
    public class Trainee : MonoBehaviour
    {
        const int Points = 26;
        const float Step = 0.045f, Life = 1.15f;
        struct Mark { public Vector3 p; public float born; }

        public float pace = 11f;
        public bool Flowing { get; set; }
        readonly List<Mark> marks = new List<Mark>();
        LineRenderer line;
        float last;

        public static Trainee Create(Transform on, Vector3 local, Color color, Material material, float width)
        {
            var t = new GameObject("Trainee").AddComponent<Trainee>();
            t.transform.SetParent(on, false);
            t.transform.localPosition = local;
            var l = t.line = t.gameObject.AddComponent<LineRenderer>();
            l.sharedMaterial = material;
            l.useWorldSpace = true;
            l.numCapVertices = 2;
            l.shadowCastingMode = ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(0.5f, width * 0.7f), new Keyframe(1f, 0f));
            l.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.Lerp(color, Color.white, 0.35f), 0f), new GradientColorKey(color, 0.35f), new GradientColorKey(color, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) },
            };
            l.enabled = false;
            return t;
        }

        void LateUpdate()
        {
            float now = Time.time, back = pace * Time.deltaTime;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i];
                if (now - m.born > Life) { marks.RemoveAt(i); continue; }
                m.p.z -= back;
                marks[i] = m;
            }
            if (Flowing && now - last > Step && marks.Count < Points) { last = now; marks.Insert(0, new Mark { p = transform.position, born = now }); }
            line.enabled = marks.Count > 1;
            if (!line.enabled) return;
            line.positionCount = marks.Count + 1;
            line.SetPosition(0, transform.position);
            for (int i = 0; i < marks.Count; i++) line.SetPosition(i + 1, marks[i].p);
        }
    }
}
