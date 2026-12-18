using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level01
{
    /// <summary>
    /// Corps du gardien de pierre, fabriqué au lancement : une vingtaine de rochers facettés articulés (bassin, torse, tête, épaules,
    /// bras, poings, jambes), des fissures et un cœur de magma rouges, des yeux sous des sourcils froncés, des cristaux rouge sombre
    /// dans le dos et sur la tête, de la mousse sur les épaules. Pierre sombre et bleutée : il tranche sur les rochers clairs de la
    /// forêt. Ses poses (endormi, réveillé, debout, incliné) sont des squelettes ; les rochers suivent les articulations.
    /// </summary>
    public partial class StoneGiant
    {
        enum P { Pelvis, Torso, Head, ShoulderR, ShoulderL, ArmR, ArmL, ElbowR, ElbowL, ForearmR, ForearmL, FistR, FistL, ThighR, ThighL, KneeR, KneeL, ShinR, ShinL, FootR, FootL }
        const int PartCount = 21;

        /// <summary>Articulations dans le repère du gardien (x : sa droite, y : haut, z : devant), pour une taille 1.</summary>
        struct Skeleton
        {
            public Vector3 pelvis, neck, head;
            public float headPitch;
            public Vector3 shoulderR, elbowR, fistR, shoulderL, elbowL, fistL;
            public Vector3 hipR, kneeR, footR, hipL, kneeL, footL;
        }

        /// <summary>Pose calculée : place, orientation et longueur (os étirables) de chaque rocher.</summary>
        class Pose
        {
            public readonly Vector3[] pos = new Vector3[PartCount];
            public readonly Quaternion[] rot = new Quaternion[PartCount];
            public readonly float[] len = new float[PartCount];
        }

        static Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        static Skeleton Symmetric(Vector3 pelvis, Vector3 neck, Vector3 head, float headPitch, Vector3 shoulder, Vector3 elbow, Vector3 fist, Vector3 hip, Vector3 knee, Vector3 foot)
            => new Skeleton
            {
                pelvis = pelvis, neck = neck, head = head, headPitch = headPitch,
                shoulderR = shoulder, elbowR = elbow, fistR = fist, shoulderL = Mirror(shoulder), elbowL = Mirror(elbow), fistL = Mirror(fist),
                hipR = hip, kneeR = knee, footR = foot, hipL = Mirror(hip), kneeL = Mirror(knee), footL = Mirror(foot),
            };

        // endormi : accroupi, tête basse, poings posés devant lui (un tas de pierre de 3 m qui ferme le passage)
        static readonly Skeleton SleepSkeleton = Symmetric(new Vector3(0f, 1f, -0.35f), new Vector3(0f, 2.55f, 0.85f), new Vector3(0f, 2.4f, 1.5f), 38f,
            new Vector3(1.55f, 2.4f, 0.7f), new Vector3(1.8f, 1.35f, 1.3f), new Vector3(1.5f, 0.5f, 2f),
            new Vector3(0.75f, 0.95f, -0.35f), new Vector3(1.2f, 0.45f, 0.75f), new Vector3(1.3f, 0.3f, -0.75f));

        // réveillé : dressé sur les genoux, poings levés, menaçant
        static readonly Skeleton AwakeSkeleton = Symmetric(new Vector3(0f, 1.55f, -0.2f), new Vector3(0f, 3.45f, 0.35f), new Vector3(0f, 3.95f, 0.65f), 4f,
            new Vector3(1.6f, 3.25f, 0.2f), new Vector3(2.45f, 2.5f, 0.6f), new Vector3(2.5f, 3.35f, 1.3f),
            new Vector3(0.75f, 1.5f, -0.2f), new Vector3(1.2f, 0.5f, 0.6f), new Vector3(1.3f, 0.3f, -0.85f));

        // debout, apaisé, bras le long du corps : il s'écarte du passage
        static readonly Skeleton StandSkeleton = Symmetric(new Vector3(0f, 2.7f, 0f), new Vector3(0f, 4.7f, 0.2f), new Vector3(0f, 5.15f, 0.5f), 18f,
            new Vector3(1.65f, 4.45f, 0.1f), new Vector3(2.15f, 3.35f, 0.2f), new Vector3(2.3f, 2.15f, 0.4f),
            new Vector3(0.85f, 2.65f, 0f), new Vector3(1.2f, 1.55f, 0.3f), new Vector3(1.4f, 0.3f, 0.05f));

        // à genoux sur le côté, tête inclinée, un poing au sol : il salue l'équipe et la laisse passer
        static Skeleton BowSkeleton
        {
            get
            {
                var s = Symmetric(new Vector3(0f, 1.5f, -0.25f), new Vector3(0f, 3.35f, 0.45f), new Vector3(0f, 3.7f, 0.95f), 30f,
                    new Vector3(1.6f, 3.15f, 0.3f), new Vector3(1.95f, 2.05f, 0.75f), new Vector3(1.85f, 0.5f, 1.2f),
                    new Vector3(0.75f, 1.5f, -0.2f), new Vector3(1.2f, 0.5f, 0.6f), new Vector3(1.3f, 0.3f, -0.85f));
                s.elbowL = new Vector3(-2.1f, 2.2f, 0.4f);
                s.fistL = new Vector3(-2.2f, 1f, 0.55f);
                return s;
            }
        }

        // bras droit armé derrière la tête pendant la charge, puis lancé vers l'avant
        static readonly Vector3 ThrowElbow = new Vector3(1.95f, 4.15f, -0.2f), ThrowFist = new Vector3(1.5f, 4.9f, -0.55f);
        static readonly Vector3 SwingElbow = new Vector3(1.9f, 3.1f, 1.2f), SwingFist = new Vector3(1.4f, 2.4f, 2.1f);

        static readonly P[] Bones = { P.Torso, P.ArmR, P.ArmL, P.ForearmR, P.ForearmL, P.ThighR, P.ThighL, P.ShinR, P.ShinL };

        static Quaternion BoneRot(Vector3 dir)
        {
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
            var perp = Vector3.ProjectOnPlane(Vector3.forward, dir);
            if (perp.sqrMagnitude < 0.01f) perp = Vector3.ProjectOnPlane(Vector3.up, dir);
            return Quaternion.LookRotation(perp.normalized, dir);
        }

        static void SetBone(Pose p, P part, Vector3 a, Vector3 b, float along = 0.5f)
        {
            p.pos[(int)part] = Vector3.Lerp(a, b, along);
            p.rot[(int)part] = BoneRot(b - a);
            p.len[(int)part] = Vector3.Distance(a, b);
        }

        static void SetJoint(Pose p, P part, Vector3 at, Quaternion rot)
        {
            p.pos[(int)part] = at;
            p.rot[(int)part] = rot;
            p.len[(int)part] = 1f;
        }

        static Pose Solve(Skeleton s)
        {
            var p = new Pose();
            var spine = BoneRot(s.neck - s.pelvis);
            SetJoint(p, P.Pelvis, s.pelvis, spine);
            SetBone(p, P.Torso, s.pelvis, s.neck, 0.55f);
            SetJoint(p, P.Head, s.head, Quaternion.Euler(s.headPitch, 0f, 0f));
            Limb(p, spine, s.shoulderR, s.elbowR, s.fistR, P.ShoulderR, P.ArmR, P.ElbowR, P.ForearmR, P.FistR);
            Limb(p, spine, s.shoulderL, s.elbowL, s.fistL, P.ShoulderL, P.ArmL, P.ElbowL, P.ForearmL, P.FistL);
            Leg(p, s.hipR, s.kneeR, s.footR, P.ThighR, P.KneeR, P.ShinR, P.FootR);
            Leg(p, s.hipL, s.kneeL, s.footL, P.ThighL, P.KneeL, P.ShinL, P.FootL);
            return p;
        }

        static void Limb(Pose p, Quaternion spine, Vector3 shoulder, Vector3 elbow, Vector3 fist, P sh, P arm, P el, P fore, P hand)
        {
            SetJoint(p, sh, shoulder, spine);
            SetBone(p, arm, shoulder, elbow);
            SetJoint(p, el, elbow, BoneRot(elbow - shoulder));
            SetBone(p, fore, elbow, fist);
            SetJoint(p, hand, fist, BoneRot(fist - elbow));
        }

        static void Leg(Pose p, Vector3 hip, Vector3 knee, Vector3 foot, P thigh, P kn, P shin, P ft)
        {
            SetBone(p, thigh, hip, knee);
            SetJoint(p, kn, knee, BoneRot(knee - hip));
            SetBone(p, shin, knee, foot);
            SetJoint(p, ft, foot, Quaternion.identity);
        }

        // ------------------------------------------------------------------ fabrication

        static readonly Color Basalt = new Color(0.25f, 0.26f, 0.32f), Slate = new Color(0.36f, 0.37f, 0.45f), Moss = new Color(0.32f, 0.5f, 0.22f),
                              Socket = new Color(0.07f, 0.06f, 0.08f), CrystalTint = new Color(0.42f, 0.05f, 0.08f);

        Transform[] parts;
        Transform[] shells;                                   // rocher visible de chaque os (étiré à la longueur de l'os)
        Vector3[] shellSize;
        readonly List<Renderer>[] cracks = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };   // bas, milieu, haut
        Material[] crackMats;
        Material eyeMat, coreMat, crystalMat;
        Transform[] eyes, brows;
        Light coreLight;
        readonly List<TextMeshPro> snores = new List<TextMeshPro>();

        void BuildBody()
        {
            var body = new GameObject("Corps").transform;
            body.SetParent(transform, false);
            var basalt = new Material(MaterialLibrary.Lit(Basalt, 0.12f)) { name = "M_Gardien_Basalte" };
            var slate = new Material(MaterialLibrary.Lit(Slate, 0.15f)) { name = "M_Gardien_Ardoise" };
            var moss = new Material(MaterialLibrary.Lit(Moss, 0.05f)) { name = "M_Gardien_Mousse" };
            var socket = new Material(MaterialLibrary.Lit(Socket, 0f)) { name = "M_Gardien_Orbite" };
            crackMats = new[] { Glowing("M_Gardien_Fissure_Bas", Color.black), Glowing("M_Gardien_Fissure_Milieu", Color.black), Glowing("M_Gardien_Fissure_Haut", Color.black) };
            eyeMat = Glowing("M_Gardien_Yeux", new Color(0.2f, 0.02f, 0.02f));
            coreMat = Glowing("M_Gardien_Coeur", new Color(0.35f, 0.04f, 0.03f));
            crystalMat = Glowing("M_Gardien_Cristal", CrystalTint);
            owned.AddRange(new[] { basalt, slate, moss, socket, eyeMat, coreMat, crystalMat });
            owned.AddRange(crackMats);

            parts = new Transform[PartCount];
            shells = new Transform[PartCount];
            shellSize = new Vector3[PartCount];
            Vector3[] dims =
            {
                new Vector3(1.7f, 0.95f, 1.25f), new Vector3(2.7f, 1f, 1.75f), new Vector3(1.25f, 1f, 1.15f),
                new Vector3(1.35f, 1.2f, 1.3f), new Vector3(1.35f, 1.2f, 1.3f), new Vector3(0.8f, 0.85f, 0.8f), new Vector3(0.8f, 0.85f, 0.8f),
                new Vector3(0.75f, 0.75f, 0.75f), new Vector3(0.75f, 0.75f, 0.75f), new Vector3(0.9f, 0.85f, 0.9f), new Vector3(0.9f, 0.85f, 0.9f),
                new Vector3(1.1f, 1f, 1.1f), new Vector3(1.1f, 1f, 1.1f), new Vector3(0.9f, 0.9f, 0.9f), new Vector3(0.9f, 0.9f, 0.9f),
                new Vector3(0.8f, 0.8f, 0.8f), new Vector3(0.8f, 0.8f, 0.8f), new Vector3(0.85f, 0.9f, 0.85f), new Vector3(0.85f, 0.9f, 0.85f),
                new Vector3(1f, 0.6f, 1.3f), new Vector3(1f, 0.6f, 1.3f),
            };
            for (int i = 0; i < PartCount; i++)
            {
                var part = (P)i;
                parts[i] = new GameObject(part.ToString()).transform;
                parts[i].SetParent(body, false);
                bool light = part == P.ShoulderR || part == P.ShoulderL || part == P.FistR || part == P.FistL || part == P.Head;
                float bumps = part == P.Torso || part == P.Head ? 0.1f : 0.17f;
                shells[i] = Rock("Roche", parts[i], Vector3.zero, dims[i], light ? slate : basalt, 11 + i * 7, bumps).transform;
                shellSize[i] = dims[i];
            }
            DressHead(parts[(int)P.Head], basalt, socket, moss);
            DressTorso(parts[(int)P.Torso]);
            foreach (var s in new[] { P.ShoulderR, P.ShoulderL })
            {
                float side = s == P.ShoulderR ? 1f : -1f;
                Rock("Mousse", parts[(int)s], new Vector3(0.05f * side, 0.5f, 0f), new Vector3(1f, 0.3f, 0.95f), moss, 90 + (int)s, 0.25f);
                Crack(parts[(int)s], 2, new Vector3(0.55f * side, 0.15f, 0.25f), new Vector3(0.6f * side, -0.15f, 0.45f), new Vector3(0.5f * side, -0.35f, 0.5f));
                Spike(parts[(int)s], new Vector3(0.2f * side, 0.45f, -0.35f), Quaternion.Euler(-35f, 0f, -30f * side), 0.75f);
            }
            foreach (var f in new[] { P.ForearmR, P.ForearmL })
            {
                float side = f == P.ForearmR ? 1f : -1f;
                Crack(parts[(int)f], 1, new Vector3(0.42f * side, -0.35f, 0.1f), new Vector3(0.45f * side, 0f, -0.05f), new Vector3(0.42f * side, 0.35f, 0.1f));
            }
            foreach (var t in new[] { P.ThighR, P.ThighL })
                Crack(parts[(int)t], 0, new Vector3(0f, -0.3f, 0.44f), new Vector3(0.08f, 0f, 0.46f), new Vector3(-0.04f, 0.3f, 0.44f));
            Crack(parts[(int)P.Pelvis], 0, new Vector3(-0.45f, 0f, 0.6f), new Vector3(0f, 0.12f, 0.64f), new Vector3(0.45f, 0f, 0.6f));

            var lightGo = new GameObject("Lueur_Coeur", typeof(Light));
            lightGo.transform.SetParent(parts[(int)P.Torso], false);
            lightGo.transform.localPosition = new Vector3(0f, 0.2f, 1.6f);
            coreLight = lightGo.GetComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.range = 7f * size;
            coreLight.shadows = LightShadows.None;
            for (int i = 0; i < 3; i++) snores.Add(Snore(body));
        }

        Material Glowing(string name, Color emission)
        {
            var m = new Material(MaterialLibrary.Lit(new Color(0.08f, 0.03f, 0.03f), 0.6f)) { name = name };
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emission);
            return m;
        }

        void DressHead(Transform head, Material basalt, Material socket, Material moss)
        {
            eyes = new Transform[2];
            brows = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                Piece(PrimitiveType.Cube, "Orbite", head, new Vector3(0.27f * side, 0.06f, 0.47f), new Vector3(0.4f, 0.26f, 0.16f), Quaternion.identity, socket);
                eyes[i] = Piece(PrimitiveType.Sphere, "Oeil", head, new Vector3(0.27f * side, 0.06f, 0.56f), new Vector3(0.32f, 0.17f, 0.12f), Quaternion.identity, eyeMat).transform;
                brows[i] = Piece(PrimitiveType.Cube, "Sourcil", head, new Vector3(0.27f * side, 0.27f, 0.53f), new Vector3(0.52f, 0.17f, 0.3f), Quaternion.identity, basalt).transform;
                Spike(head, new Vector3(0.38f * side, 0.38f, -0.2f), Quaternion.Euler(-20f, 0f, -28f * side), 0.6f);
            }
            Piece(PrimitiveType.Cube, "Machoire", head, new Vector3(0f, -0.33f, 0.47f), new Vector3(0.75f, 0.2f, 0.18f), Quaternion.identity, socket);
            var mouth = Piece(PrimitiveType.Cube, "Bouche", head, new Vector3(0f, -0.31f, 0.56f), new Vector3(0.56f, 0.05f, 0.05f), Quaternion.identity, crackMats[2]);
            cracks[2].Add(mouth);
            Rock("Mousse", head, new Vector3(0f, 0.46f, -0.08f), new Vector3(0.95f, 0.24f, 0.85f), moss, 77, 0.25f);
            Crack(head, 2, new Vector3(-0.15f, 0.5f, 0.42f), new Vector3(-0.05f, 0.4f, 0.52f), new Vector3(0.05f, 0.3f, 0.55f));
        }

        void DressTorso(Transform torso)
        {
            var core = Piece(PrimitiveType.Sphere, "Coeur_De_Magma", torso, new Vector3(0f, 0.15f, 0.8f), new Vector3(0.5f, 0.5f, 0.3f), Quaternion.identity, coreMat);
            cracks[1].Add(core);
            var gem = new GameObject("Cristal_Coeur", typeof(MeshFilter), typeof(MeshRenderer));
            gem.transform.SetParent(torso, false);
            gem.transform.localPosition = new Vector3(0f, 0.15f, 0.78f) * size;
            gem.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            gem.transform.localScale = new Vector3(1.3f, 0.45f, 1.3f) * size;
            gem.GetComponent<MeshFilter>().sharedMesh = LowPolyMeshes.Crystal();
            Quiet(gem.GetComponent<MeshRenderer>(), coreMat);
            // fissures en étoile autour du cœur, sur la poitrine
            Crack(torso, 1, new Vector3(0.2f, 0.25f, 0.82f), new Vector3(0.55f, 0.45f, 0.78f), new Vector3(0.8f, 0.4f, 0.7f), new Vector3(1.05f, 0.6f, 0.55f));
            Crack(torso, 1, new Vector3(-0.2f, 0.3f, 0.82f), new Vector3(-0.45f, 0.62f, 0.76f), new Vector3(-0.75f, 0.68f, 0.68f));
            Crack(torso, 1, new Vector3(0.15f, -0.05f, 0.82f), new Vector3(0.4f, -0.35f, 0.78f), new Vector3(0.3f, -0.6f, 0.72f));
            Crack(torso, 1, new Vector3(-0.2f, -0.02f, 0.82f), new Vector3(-0.55f, -0.25f, 0.77f), new Vector3(-0.7f, -0.55f, 0.66f));
            // crête de cristaux dans le dos : une silhouette hérissée, lisible de loin
            Spike(torso, new Vector3(0f, 0.65f, -0.6f), Quaternion.Euler(-40f, 0f, 0f), 1.35f);
            Spike(torso, new Vector3(0.45f, 0.45f, -0.65f), Quaternion.Euler(-45f, 0f, -25f), 1.05f);
            Spike(torso, new Vector3(-0.45f, 0.5f, -0.65f), Quaternion.Euler(-45f, 0f, 25f), 1.1f);
            Spike(torso, new Vector3(0.15f, 0.05f, -0.75f), Quaternion.Euler(-70f, 0f, -10f), 0.8f);
        }

        GameObject Rock(string name, Transform parent, Vector3 local, Vector3 dims, Material mat, int seed, float bumps)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local * size;
            go.transform.localScale = dims * size;
            go.GetComponent<MeshFilter>().sharedMesh = LowPolyMeshes.Rock(seed, bumps);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        Renderer Piece(PrimitiveType type, string name, Transform parent, Vector3 local, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local * size;
            go.transform.localRotation = rot;
            go.transform.localScale = scale * size;
            var r = go.GetComponent<Renderer>();
            Quiet(r, mat);
            return r;
        }

        static void Quiet(Renderer r, Material mat)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Fissure lumineuse : une ligne brisée de fins segments, un peu enfoncés dans la roche (ils dépassent dans les creux).</summary>
        void Crack(Transform parent, int tier, params Vector3[] points)
        {
            for (int i = 0; i + 1 < points.Length; i++)
            {
                Vector3 a = points[i], b = points[i + 1], along = (b - a).normalized;
                var outward = Vector3.ProjectOnPlane(a + b, along);
                if (outward.sqrMagnitude < 1e-4f) outward = Vector3.forward;
                var seg = Piece(PrimitiveType.Cube, "Fissure", parent, (a + b) * 0.5f, new Vector3(0.075f, Vector3.Distance(a, b) + 0.06f, 0.26f),
                    Quaternion.LookRotation(outward.normalized, along), crackMats[tier]);
                cracks[tier].Add(seg);
            }
        }

        void Spike(Transform parent, Vector3 local, Quaternion rot, float length)
        {
            var go = new GameObject("Cristal", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local * size;
            go.transform.localRotation = rot;
            go.transform.localScale = new Vector3(1.4f, length, 1.4f) * size;
            go.GetComponent<MeshFilter>().sharedMesh = LowPolyMeshes.Crystal();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = crystalMat;
            r.shadowCastingMode = ShadowCastingMode.On;
        }

        TextMeshPro Snore(Transform parent)
        {
            var go = new GameObject("Ronflement", typeof(TextMeshPro));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshPro>();
            t.font = UITheme.DisplayFont;
            t.text = "z";
            t.fontSize = 9f;
            t.color = new Color(1f, 0.97f, 0.9f, 0f);
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(1.5f, 1.5f);
            t.outlineWidth = 0.22f;
            t.outlineColor = new Color32(30, 26, 40, 255);
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            return t;
        }
    }
}
