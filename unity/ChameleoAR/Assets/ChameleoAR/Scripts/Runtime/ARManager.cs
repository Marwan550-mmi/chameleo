using System;
using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Chameleo.AR
{
    /// <summary>
    /// Réalité augmentée du téléphone (AR Foundation : ARCore ou ARKit) : session, caméra, plans détectés, profondeur, lumière.
    /// Sans AR (éditeur, Mac) : une pièce factice et une caméra libre, pour travailler et tester sans téléphone.
    /// </summary>
    public class ARManager : MonoBehaviour
    {
        public Camera Camera { get; private set; }
        public bool Simulated { get; private set; }
        public bool Running { get; private set; }
        /// <summary>Raison qui empêche la réalité augmentée, vide si tout va bien.</summary>
        public string Problem { get; private set; } = "";
        public ARTrackedImageManager Images { get; private set; }
        public Transform World { get; private set; }
        public Transform SimulatedRoom { get; private set; }
        public bool HasDepth => occlusion && occlusion.descriptor != null && occlusion.descriptor.environmentDepthImageSupported == Supported.Supported;

        ARSession session;
        ARPlaneManager planes;
        AROcclusionManager occlusion;
        ARCameraManager cameraManager;
        Light sun;
        float baseSun = 1.15f;

        public bool Tracking => Running && (Simulated ? !SimulateLoss : ARSession.state == ARSessionState.SessionTracking);
        [NonSerialized] public bool SimulateLoss;

        public void Build()
        {
            Simulated = Application.isEditor || !Application.isMobilePlatform;
            sun = new GameObject("Soleil").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.intensity = baseSun;
            sun.transform.rotation = Quaternion.Euler(58f, 35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.66f);

            var rig = new GameObject("XR Origin");
            rig.SetActive(false);                                                    // les gestionnaires s'allument quand le joueur lance la caméra
            World = rig.transform;
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(World, false);
            var camGo = new GameObject("AR Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset, false);
            Camera = camGo.AddComponent<Camera>();
            Camera.nearClipPlane = 0.05f;
            Camera.farClipPlane = 30f;
            Camera.fieldOfView = 55f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.024f, 0.1f, 0.094f);
            camGo.AddComponent<UniversalAdditionalCameraData>().renderShadows = true;
            camGo.AddComponent<AudioListener>();
            if (Simulated) { BuildRoom(); rig.SetActive(true); return; }

            var origin = rig.AddComponent<XROrigin>();
            origin.Camera = Camera;
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            var driver = camGo.AddComponent<TrackedPoseDriver>();
            driver.positionInput = new InputActionProperty(Action("Position", "Vector3", "<XRHMD>/centerEyePosition", "<HandheldARInputDevice>/devicePosition"));
            driver.rotationInput = new InputActionProperty(Action("Rotation", "Quaternion", "<XRHMD>/centerEyeRotation", "<HandheldARInputDevice>/deviceRotation"));
            driver.trackingStateInput = new InputActionProperty();
            driver.ignoreTrackingState = true;
            cameraManager = camGo.AddComponent<ARCameraManager>();
            cameraManager.requestedLightEstimation = LightEstimation.AmbientIntensity | LightEstimation.AmbientColor;
            cameraManager.frameReceived += OnFrame;
            camGo.AddComponent<ARCameraBackground>();
            occlusion = camGo.AddComponent<AROcclusionManager>();
            occlusion.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;
            occlusion.environmentDepthTemporalSmoothingRequested = true;
            planes = rig.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            Images = rig.AddComponent<ARTrackedImageManager>();
            Images.referenceLibrary = ARAssets.Get.markers;
            Images.requestedMaxNumberOfMovingImages = 0;
            rig.AddComponent<ARAnchorManager>();
            var sessionGo = new GameObject("AR Session");
            sessionGo.SetActive(false);
            session = sessionGo.AddComponent<ARSession>();
            sessionGo.AddComponent<ARInputManager>();
        }

        static InputAction Action(string name, string type, params string[] paths)
        {
            var a = new InputAction(name, InputActionType.Value, null, null, null, type);
            foreach (var p in paths) a.AddBinding(p);
            return a;
        }

        /// <summary>Allume la caméra. À appeler après l'explication donnée au joueur : le système demande alors l'autorisation.</summary>
        public void StartCamera() { if (!Running) StartCoroutine(Begin()); }

        IEnumerator Begin()
        {
            Problem = "";
            if (Simulated) { Running = true; yield break; }
#if UNITY_ANDROID
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                bool answered = false;
                var ask = new UnityEngine.Android.PermissionCallbacks();
                ask.PermissionGranted += _ => answered = true;
                ask.PermissionDenied += _ => answered = true;
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera, ask);
                while (!answered) yield return null;
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
                {
                    Problem = "La caméra est nécessaire pour voir l'arène. Autorise-la dans les réglages du téléphone.";
                    yield break;
                }
            }
#endif
            yield return ARSession.CheckAvailability();
            if (ARSession.state == ARSessionState.NeedsInstall) yield return ARSession.Install();
            if (ARSession.state == ARSessionState.Unsupported || ARSession.state == ARSessionState.NeedsInstall)
            {
                Problem = ARSession.state == ARSessionState.Unsupported ? "Ce téléphone ne prend pas en charge la réalité augmentée (ARCore ou ARKit)." : "Installe « Services Google Play pour la RA », puis réessaie.";
                yield break;
            }
            session.gameObject.SetActive(true);
            World.gameObject.SetActive(true);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Running = true;
        }

        /// <summary>Ce que le joueur doit faire pour retrouver un bon suivi.</summary>
        public string TrackingAdvice()
        {
            if (Simulated) return "Suivi perdu (simulation)";
            switch (ARSession.notTrackingReason)
            {
                case NotTrackingReason.ExcessiveMotion: return "Bouge le téléphone plus lentement";
                case NotTrackingReason.InsufficientLight: return "Il fait trop sombre : allume une lumière";
                case NotTrackingReason.InsufficientFeatures: return "Vise une zone avec plus de détails";
                case NotTrackingReason.CameraUnavailable: return "La caméra est utilisée par une autre application";
                default: return "Regarde lentement autour de toi";
            }
        }

        void OnFrame(ARCameraFrameEventArgs e)
        {
            var l = e.lightEstimation;
            float b = l.averageBrightness ?? (l.averageIntensityInLumens.HasValue ? l.averageIntensityInLumens.Value / 2000f : 0.55f);
            float k = Mathf.Clamp(b / 0.55f, 0.45f, 1.35f);
            sun.intensity = Mathf.Lerp(sun.intensity, baseSun * k, 0.05f);
            var tint = l.colorCorrection.HasValue ? l.colorCorrection.Value : Color.white;
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, new Color(0.62f * tint.r, 0.64f * tint.g, 0.66f * tint.b) * k, 0.05f);
        }

        // ------------------------------------------------------------------ plans

        public struct Surface { public Vector3 center, normal, right; public Vector2 half; public bool vertical; public float Area => half.x * half.y * 4f; }

        /// <summary>Surfaces réelles détectées, en coordonnées du monde.</summary>
        public List<Surface> Surfaces()
        {
            var list = new List<Surface>();
            if (Simulated)
            {
                foreach (Transform t in SimulatedRoom)
                    if (t.name == "Mur") list.Add(new Surface { center = t.position, normal = t.forward, right = t.right, half = new Vector2(t.localScale.x, t.localScale.y) / 2f, vertical = true });
                    else if (t.name == "Table") list.Add(new Surface { center = t.position + Vector3.up * t.localScale.y / 2f, normal = Vector3.up, right = t.right, half = new Vector2(t.localScale.x, t.localScale.z) / 2f });
                    else if (t.name == "Sol") list.Add(new Surface { center = Vector3.zero, normal = Vector3.up, right = Vector3.right, half = Vector2.one * 4f });
                return list;
            }
            if (!planes) return list;
            foreach (var p in planes.trackables)
            {
                if (p.subsumedBy || p.trackingState == TrackingState.None || p.alignment == PlaneAlignment.HorizontalDown) continue;
                var c = p.centerInPlaneSpace;
                list.Add(new Surface
                {
                    center = p.transform.TransformPoint(new Vector3(c.x, 0f, c.y)), normal = p.transform.up, right = p.transform.right, half = p.extents,
                    vertical = p.alignment == PlaneAlignment.Vertical,
                });
            }
            return list;
        }

        /// <summary>Hauteur du sol : la plus grande surface horizontale parmi les plus basses. Faux tant qu'aucun sol crédible n'est vu.</summary>
        public bool TryFloor(out float y)
        {
            y = 0f;
            float low = float.MaxValue, best = 0f;
            var all = Surfaces();
            foreach (var s in all) if (!s.vertical && s.Area > 0.5f) low = Mathf.Min(low, s.center.y);
            foreach (var s in all) if (!s.vertical && s.Area > best && s.center.y < low + 0.12f) { best = s.Area; y = s.center.y; }
            return best > 0.5f;
        }

        // ------------------------------------------------------------------ pièce factice (éditeur et tests)

        void BuildRoom()
        {
            SimulatedRoom = new GameObject("Pièce factice").transform;
            void Box(string name, Vector3 pos, Vector3 size, float yaw, Color color)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name;
                g.transform.SetParent(SimulatedRoom, false);
                g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                g.transform.localScale = size;
                var m = new Material(ARAssets.Get.lit);
                m.SetColor("_BaseColor", color);
                g.GetComponent<Renderer>().sharedMaterial = m;
            }
            Box("Sol", new Vector3(0f, -0.05f, 0f), new Vector3(8f, 0.1f, 8f), 0f, new Color(0.62f, 0.5f, 0.38f));
            Box("Fond", new Vector3(0f, 1.3f, 4f), new Vector3(8f, 2.8f, 0.1f), 0f, new Color(0.86f, 0.84f, 0.79f));
            Box("Fond", new Vector3(-4f, 1.3f, 0f), new Vector3(8f, 2.8f, 0.1f), 90f, new Color(0.8f, 0.79f, 0.75f));
            Box("Fond", new Vector3(4f, 1.3f, 0f), new Vector3(8f, 2.8f, 0.1f), 90f, new Color(0.8f, 0.79f, 0.75f));
            Box("Mur", new Vector3(-1.75f, 0.8f, 0.2f), new Vector3(1.1f, 1.6f, 0.12f), 0f, new Color(0.45f, 0.55f, 0.6f));
            Box("Table", new Vector3(2.2f, 0.35f, 0.6f), new Vector3(1f, 0.7f, 0.7f), 15f, new Color(0.5f, 0.36f, 0.25f));
            Camera.transform.SetPositionAndRotation(new Vector3(0f, 1.4f, -2.2f), Quaternion.identity);
        }

        void Update()
        {
            if (!Simulated || !Running || !Application.isFocused || Keyboard.current == null) return;
            var k = Keyboard.current;
            var t = Camera.transform;
            float x = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), z = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
            t.position += Vector3.ProjectOnPlane(t.right * x + t.forward * z, Vector3.up).normalized * (1.2f * Time.deltaTime);
            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                var d = Mouse.current.delta.ReadValue() * 0.12f;
                var e = t.eulerAngles;
                t.rotation = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, e.x) - d.y, -80f, 80f), e.y + d.x, 0f);
            }
        }
    }
}
