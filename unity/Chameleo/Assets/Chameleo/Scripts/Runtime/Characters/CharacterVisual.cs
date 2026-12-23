using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Affichage d'un caméléon : modèle importé (ou placeholder procédural), animations « legacy » du modèle quand
    /// elles existent, animation procédurale sinon (rebond, étirement au saut), anneau de couleur au sol, bulle de
    /// bouclier et rendu du camouflage.
    /// </summary>
    public class CharacterVisual : MonoBehaviour
    {
        ChameleonCharacter owner;
        Personality personality;
        Vector3 bumpDir;
        float bumpAt = -10f, bumpPower;
        Transform visualRoot, model, rootBone;
        Vector3 rootBoneRest;
        Animation anim;
        Renderer[] renderers;
        Material[][] opaqueMats, camoMats;
        bool camoMaterialsOn;
        GameObject shieldBubble, groundRing;
        float squash, oneShotUntil, hurtUntil, bobPhase, victoryUntil, idleSince, nextIdleLook = 8f, nextDust;
        static readonly Color DustColor = new Color(0.86f, 0.82f, 0.72f);
        string current;
        // cinématique de fin (fusion) : échelle, corps et anneau masqués, passe de lumière par-dessus le corps
        float cinematicScale = 1f;
        bool bodyHidden, ringHidden;
        Material[][] overlayMats;

        public bool HasClips => anim != null && anim.GetClipCount() > 0;
        public bool IsPlaceholder { get; private set; }
        public string CurrentClip => current;
        public float CurrentClipSpeed => HasClips && current != null && anim[current] != null ? anim[current].speed : 0f;
        public Transform Root => visualRoot;
        public float CinematicScale => cinematicScale;
        public bool CinematicHidden => bodyHidden;

        public void Init(ChameleonCharacter character)
        {
            owner = character;
            if (visualRoot) Destroy(visualRoot.gameObject);
            visualRoot = new GameObject("Visual").transform;
            visualRoot.SetParent(transform, false);
            var def = character.Definition;
            if (def.modelPrefab) BuildModel(def);
            else
            {
                model = PlaceholderBuilder.Build(visualRoot, def.color, def.visualHeight).transform;
                IsPlaceholder = true;
            }
            renderers = visualRoot.GetComponentsInChildren<Renderer>();
            CacheMaterials();
            groundRing = FxFactory.CreateGroundRing(transform, def.color);
            shieldBubble = FxFactory.CreateShieldBubble(transform, new Color(0.45f, 1f, 0.55f), 0.85f);
            shieldBubble.SetActive(false);
            character.Motor.Jumped += () =>
            {
                squash = 0.22f;
                AudioManager.Play(Sfx.Jump, owner.Center, 0.6f);
                FxFactory.Burst(FxKind.Dust, owner.Feet, DustColor, 0.45f);
                if (owner.State == CharacterState.Normal) PlayOneShot("JumpStart", 0.2f);   // impulsion, puis la boucle de saut
            };
            character.Motor.Landed += speed =>
            {
                if (speed < 3f) return;
                squash = -Mathf.Clamp(speed / 40f, 0.05f, 0.2f);
                AudioManager.Play(Sfx.Land, owner.Feet, 0.5f);
                FxFactory.Burst(FxKind.Dust, owner.Feet, DustColor, Mathf.Clamp(speed / 10f, 0.4f, 1.1f));
                if (owner.State != CharacterState.Normal || owner.Motor.HorizontalVelocity.magnitude > 1.5f) return;   // en courant : on enchaîne sans s'arrêter
                if (speed > 9f) PlayOneShot("LandHeavy", 0.45f); else PlayOneShot("Land", 0.25f);
            };
        }

        void BuildModel(CharacterDefinition def)
        {
            var go = Instantiate(def.modelPrefab, visualRoot);
            go.name = "Model_" + def.displayName;
            model = go.transform;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            if (def.modelMaterial)
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = def.modelMaterial;
            anim = go.GetComponentInChildren<Animation>();
            model.localRotation = Quaternion.Euler(0f, def.visualYaw, 0f) * model.localRotation;
            FitToHeight(def.visualHeight);
            rootBone = FindDeep(model, "Bone_000");
            if (rootBone) rootBoneRest = visualRoot.InverseTransformPoint(rootBone.position);
            if (HasClips)
            {
                foreach (AnimationState s in anim) s.wrapMode = IsLooping(s.name) ? WrapMode.Loop : WrapMode.ClampForever;
                Play("Idle", 0f);
            }
        }

        static bool IsLooping(string clip) => clip == "Idle" || clip == "Walk" || clip == "Run" || clip == "Camouflage"
                                              || clip == "Hide" || clip == "Dance" || clip == "Crouch";

        /// <summary>Met le modèle à la hauteur voulue, pieds au sol et centré sur le personnage.</summary>
        void FitToHeight(float height)
        {
            var b = MeasureBounds();
            if (b.size.y < 0.01f) return;
            model.localScale *= height / b.size.y;
            b = MeasureBounds();
            Vector3 local = visualRoot.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            model.localPosition -= local;
        }

        Bounds MeasureBounds()
        {
            bool any = false;
            var bounds = new Bounds(visualRoot.position, Vector3.zero);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                smr.BakeMesh(mesh, true);
                foreach (var v in mesh.vertices)
                {
                    Vector3 w = smr.transform.position + smr.transform.rotation * v;
                    if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; }
                    else bounds.Encapsulate(w);
                }
                Destroy(mesh);
            }
            if (!any)
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { bounds = r.bounds; any = true; }
                    else bounds.Encapsulate(r.bounds);
                }
            return bounds;
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t)
            {
                var f = FindDeep(c, n);
                if (f) return f;
            }
            return null;
        }

        void CacheMaterials()
        {
            opaqueMats = new Material[renderers.Length][];
            camoMats = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++)
            {
                opaqueMats[i] = renderers[i].sharedMaterials;
                camoMats[i] = new Material[opaqueMats[i].Length];
                for (int j = 0; j < opaqueMats[i].Length; j++)
                    camoMats[i][j] = MaterialLibrary.MakeTransparentCopy(opaqueMats[i][j]);
            }
        }

        public void Tick(float dt)
        {
            if (!owner) return;
            UpdateClip();
            UpdateProcedural(dt);
            UpdateCamouflage();
            if (groundRing) groundRing.SetActive(!owner.IsRespawning && !ringHidden);
        }

        void LateUpdate()
        {
            if (!rootBone || !HasClips) return;
            Vector3 cur = visualRoot.InverseTransformPoint(rootBone.position);
            cur.x = rootBoneRest.x;
            cur.z = rootBoneRest.z;
            rootBone.position = visualRoot.TransformPoint(cur);   // pas de dérive horizontale des clips
        }

        /// <summary>Accélération maximale des clips de marche. Camouflé, on avance à 2,4 m/s avec un clip fait pour 0,42 à 0,54 m/s : au
        /// même plafond que la course, les pieds glissaient (surtout Caléon et Caléane).</summary>
        const float MaxStepRate = 3.3f, MaxSneakRate = 5.8f;

        void UpdateClip()
        {
            if (!HasClips || Time.time < oneShotUntil) return;
            var m = owner.Motor;
            float speed = m.HorizontalVelocity.magnitude;
            string clip;
            switch (owner.State)
            {
                case CharacterState.Swinging:
                case CharacterState.Ziplining:
                case CharacterState.BeingPulled: clip = "Jump"; break;
                case CharacterState.InWater: clip = "Crouch"; break;
                case CharacterState.Rooted: clip = owner.Tongue.IsAttached ? "Tongue" : "Idle"; break;
                default:
                    var def = owner.Definition;
                    if (Time.time < victoryUntil) clip = Has("Dance") ? "Dance" : "Happy";
                    else if (owner.IsCamouflaged) clip = speed > 0.3f && Has("Hide") ? "Hide" : (Has("Camouflage") ? "Camouflage" : "Hide");
                    else if (!m.IsGrounded) clip = "Jump";
                    else if (speed > def.walkClipSpeed * 2.2f && Has("Run")) clip = "Run";
                    else if (speed > 0.25f) clip = "Walk";
                    else clip = "Idle";
                    break;
            }
            if (clip == "Idle") { if (TryIdleVariation()) return; }
            else idleSince = Time.time;
            Play(clip, clip == "Run" || clip == "Walk" ? 0.12f : 0.18f);
            float natural = clip == "Walk" ? owner.Definition.walkClipSpeed : clip == "Run" ? owner.Definition.runClipSpeed : clip == "Hide" ? owner.Definition.sneakClipSpeed : 0f;
            if (natural > 0f && anim[clip] != null) anim[clip].speed = Mathf.Clamp(speed / natural, 0.5f, clip == "Hide" ? MaxSneakRate : MaxStepRate);   // pieds calés sur le sol
            if (clip == "Run" && Time.time > nextDust) { nextDust = Time.time + 0.34f; FxFactory.Burst(FxKind.Dust, owner.Feet, DustColor, 0.22f); }
        }

        /// <summary>Après quelques secondes immobile, le caméléon regarde autour de lui (il ne reste pas figé).</summary>
        bool TryIdleVariation()
        {
            if (Time.time - idleSince < nextIdleLook || !Has("IdleLook")) return false;
            idleSince = Time.time;
            nextIdleLook = Random.Range(7f, 13f);
            PlayOneShot("IdleLook", 2f);
            return true;
        }

        bool Has(string clip) => anim != null && anim[clip] != null;

        void Play(string clip, float fade)
        {
            if (!Has(clip)) clip = "Idle";
            if (!Has(clip) || current == clip) return;
            current = clip;
            if (fade <= 0f) anim.Play(clip);
            else anim.CrossFade(clip, fade);
        }

        /// <summary>Joue un clip ponctuel (langue, pouvoir) s'il existe ; sinon un étirement procédural.</summary>
        public void PlayOneShot(string clip, float maxDuration = 0.9f)
        {
            squash = Mathf.Max(squash, 0.08f);
            if (!Has(clip)) return;
            current = clip;
            anim[clip].time = 0f;
            anim.CrossFade(clip, 0.08f);
            oneShotUntil = Time.time + Mathf.Min(anim[clip].length, maxDuration);
        }

        /// <summary>Contact d'un autre caméléon : le corps vacille dans le sens de la poussée (visuel seul).</summary>
        public void Bump(Vector3 direction, float strength)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-8f) return;
            bumpDir = direction.normalized;
            bumpPower = Mathf.Max(Mathf.Clamp01(strength), Time.time - bumpAt < 0.4f ? bumpPower * 0.8f : 0f);
            bumpAt = Time.time;
        }

        public void PlayVictory(float duration)
        {
            victoryUntil = Time.time + duration;
            oneShotUntil = 0f;
        }

        void UpdateProcedural(float dt)
        {
            squash = Mathf.MoveTowards(squash, 0f, dt * 1.2f);
            float speed = owner.Motor.HorizontalVelocity.magnitude;
            float stretch = 1f + squash;
            float bob = 0f;
            if (!HasClips)
            {
                bobPhase += dt * (4f + speed * 2.2f);
                bob = owner.Motor.IsGrounded && owner.State == CharacterState.Normal ? Mathf.Abs(Mathf.Sin(bobPhase)) * 0.06f * Mathf.Clamp01(speed) : 0f;
                if (owner.State == CharacterState.InWater) bob = Mathf.Sin(Time.time * 3f) * 0.05f;
                if (Time.time < victoryUntil) bob = Mathf.Abs(Mathf.Sin(Time.time * 7f)) * 0.25f;
            }
            visualRoot.localScale = new Vector3(1f / Mathf.Sqrt(stretch), stretch, 1f / Mathf.Sqrt(stretch)) * cinematicScale;
            if (!personality) personality = GetComponent<Personality>();
            float pYaw = personality ? personality.Yaw : 0f, pRoll = personality ? personality.Roll : 0f, pHop = personality ? personality.Hop : 0f;
            visualRoot.localPosition = new Vector3(0f, bob + pHop, 0f);                  // personnalité : sautille, se pose
            float lean = Mathf.Clamp(speed / 4f, 0f, 1f) * (HasClips ? 4f : 9f);
            float bk = Mathf.Clamp01(1f - (Time.time - bumpAt) / 0.4f) * bumpPower;           // bousculade : déséquilibre bref
            Vector3 local = transform.InverseTransformDirection(bumpDir);
            visualRoot.localRotation = Quaternion.Euler(lean + local.z * 13f * bk, pYaw, pRoll - local.x * 13f * bk);   // se tourne vers un ami, penche la tête
            bool hurtBlink = Time.time < hurtUntil && Mathf.Repeat(Time.time * 12f, 1f) < 0.5f;
            bool shown = !hurtBlink && !owner.IsRespawning && !bodyHidden && cinematicScale > 0.01f;
            foreach (var r in renderers) if (r) r.enabled = shown;
        }

        void UpdateCamouflage()
        {
            float a = owner.Camouflage ? owner.Camouflage.Amount : 0f;
            bool want = a > 0.01f;
            if (want != camoMaterialsOn)
            {
                camoMaterialsOn = want;
                for (int i = 0; i < renderers.Length; i++) if (renderers[i]) renderers[i].sharedMaterials = want ? camoMats[i] : (overlayMats ?? opaqueMats)[i];
            }
            if (!want) return;
            Color env = owner.Camouflage.EnvironmentColor;
            for (int i = 0; i < camoMats.Length; i++)
                for (int j = 0; j < camoMats[i].Length; j++)
                {
                    var src = opaqueMats[i][j];
                    var m = camoMats[i][j];
                    if (!m || !src) continue;
                    Color baseColor = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                    Color c = Color.Lerp(baseColor, env, a * 0.85f);
                    c.a = Mathf.Lerp(1f, 0.3f, a);
                    m.SetColor("_BaseColor", c);
                }
        }

        // ------------------------------------------------------------------ cinématique de fin

        /// <summary>
        /// Cinématique (fusion des quatre caméléons) : échelle du corps (1 = normale), corps et anneau au sol visibles ou non.
        /// L'état normal revient avec <see cref="ClearCinematic"/>.
        /// </summary>
        public void SetCinematic(float scale, bool body, bool ring)
        {
            cinematicScale = Mathf.Max(0f, scale);
            bodyHidden = !body;
            ringHidden = !ring;
        }

        /// <summary>Passe de lumière dessinée par-dessus le corps (le caméléon devient lumière) ; null la retire.</summary>
        public void SetCinematicOverlay(Material overlay)
        {
            if (renderers == null) return;
            overlayMats = null;
            if (overlay)
            {
                overlayMats = new Material[renderers.Length][];
                for (int i = 0; i < renderers.Length; i++)
                {
                    var mats = new Material[opaqueMats[i].Length + 1];
                    opaqueMats[i].CopyTo(mats, 0);
                    mats[mats.Length - 1] = overlay;
                    overlayMats[i] = mats;
                }
            }
            if (camoMaterialsOn) return;
            for (int i = 0; i < renderers.Length; i++) if (renderers[i]) renderers[i].sharedMaterials = (overlayMats ?? opaqueMats)[i];
        }

        public void ClearCinematic()
        {
            SetCinematic(1f, true, true);
            SetCinematicOverlay(null);
        }

        public void SetShieldVisible(bool on)
        {
            if (shieldBubble) shieldBubble.SetActive(on);
        }

        public void Hurt() => hurtUntil = Time.time + 0.8f;

        public void PlayFall()
        {
            FxFactory.Burst(FxKind.Splash, owner.Center, new Color(0.7f, 0.9f, 1f));
            AudioManager.Play(Sfx.Splash, owner.Center);
        }

        public void Appear()
        {
            squash = 0.3f;
            FxFactory.Burst(FxKind.Sparkle, owner.Center, owner.Definition.color);
        }
    }

    /// <summary>Placeholder propre et clairement provisoire (4e personnage), construit à partir de primitives.</summary>
    public static class PlaceholderBuilder
    {
        public static GameObject Build(Transform parent, Color color, float height)
        {
            var root = new GameObject("Placeholder_Modele_Provisoire");
            root.transform.SetParent(parent, false);
            var skin = MaterialLibrary.Lit(color, 0.45f);
            var belly = MaterialLibrary.Lit(Color.Lerp(color, Color.white, 0.45f), 0.4f);
            var white = MaterialLibrary.Lit(Color.white, 0.7f);
            var black = MaterialLibrary.Lit(new Color(0.05f, 0.05f, 0.08f), 0.8f);
            float s = height;
            Part(root, PrimitiveType.Sphere, skin, new Vector3(0f, 0.36f, -0.05f), new Vector3(0.56f, 0.5f, 0.72f), s);
            Part(root, PrimitiveType.Sphere, belly, new Vector3(0f, 0.32f, 0.08f), new Vector3(0.42f, 0.38f, 0.5f), s);
            Part(root, PrimitiveType.Sphere, skin, new Vector3(0f, 0.74f, 0.16f), new Vector3(0.48f, 0.42f, 0.5f), s);
            Part(root, PrimitiveType.Capsule, skin, new Vector3(0f, 0.97f, 0.02f), new Vector3(0.1f, 0.12f, 0.1f), s, new Vector3(70f, 0f, 0f));
            for (int side = -1; side <= 1; side += 2)
            {
                Part(root, PrimitiveType.Sphere, white, new Vector3(0.17f * side, 0.8f, 0.33f), new Vector3(0.18f, 0.18f, 0.18f), s);
                Part(root, PrimitiveType.Sphere, black, new Vector3(0.19f * side, 0.81f, 0.41f), new Vector3(0.08f, 0.08f, 0.06f), s);
                Part(root, PrimitiveType.Capsule, skin, new Vector3(0.2f * side, 0.12f, 0.15f), new Vector3(0.12f, 0.12f, 0.12f), s);
                Part(root, PrimitiveType.Capsule, skin, new Vector3(0.2f * side, 0.12f, -0.22f), new Vector3(0.12f, 0.12f, 0.12f), s);
            }
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                float r = Mathf.Lerp(0.16f, 0.06f, t);
                float ang = t * 260f * Mathf.Deg2Rad;
                Vector3 p = new Vector3(0f, 0.28f + Mathf.Sin(ang) * 0.14f, -0.42f - Mathf.Sin(ang * 0.5f) * 0.18f + Mathf.Cos(ang) * 0.02f);
                Part(root, PrimitiveType.Sphere, skin, p, Vector3.one * r * 2f, s);
            }
            return root;
        }

        static void Part(GameObject root, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale, float s, Vector3 euler = default)
        {
            var p = GameObject.CreatePrimitive(type);
            if (Application.isPlaying) Object.Destroy(p.GetComponent<Collider>());
            else Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(root.transform, false);
            p.transform.localPosition = pos * s;
            p.transform.localScale = scale * s;
            p.transform.localRotation = Quaternion.Euler(euler);
            p.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
