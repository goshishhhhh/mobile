using System;
using System.Collections.Generic;
using Mothlight.Core;
using Mothlight.Data;
using Mothlight.UI;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Mothlight.AR
{
    public class ARTerrariumController : MonoBehaviour
    {
        private const string SlabChildName = "PhysicsSlab";
        private const int MaxOrbs = 12;
        private const int MaxCloudParticles = 140;
        private const PlaneDetectionMode TargetDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
        private const TrackableType PlaneRaycastMask = TrackableType.PlaneWithinPolygon;
        private const string TerrariumRootName = "TerrariumRoot";
        private const float MaxPlacementDistance = 8f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int GridFocusId = Shader.PropertyToID("_MothlightGridFocus");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int AmbientStrengthId = Shader.PropertyToID("_AmbientStrength");
        private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
        private static readonly int ShadeStepsId = Shader.PropertyToID("_ShadeSteps");
        private static readonly Color HorizontalGridColor = new(0.28f, 0.88f, 1.0f, 0.60f);
        private static readonly Color VerticalGridColor = new(1.0f, 0.76f, 0.24f, 0.64f);

        [Header("UI и ассеты")]
        [SerializeField] private RectTransform hudParent;
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite primaryButtonSprite;
        [SerializeField] private Sprite secondaryButtonSprite;
        [SerializeField] private Sprite badgeSprite;
        [SerializeField] private Sprite reticleSprite;
        [SerializeField] private Material planeGridMaterial;
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Material pointCloudMaterial;
        [SerializeField] private Material orbMaterial;
        [SerializeField] private ParticleSystem burstPrefab;
        [SerializeField] private GameObject fallbackCreaturePrefab;

        private ARPlaneManager planeManager;
        private ARRaycastManager raycastManager;
        private ARAnchorManager anchorManager;
        private ARPointCloudManager pointCloudManager;
        private ARCameraManager cameraManager;
        private Camera arCamera;

        private struct SurfaceHit
        {
            public Pose Pose;
            public ARPlane Plane;
            public bool IsVertical;
            public bool IsFromPlane;
        }

        private struct PlaneCache
        {
            public MeshRenderer Renderer;
            public ARPlaneMeshVisualizer Visualizer;
            public BoxCollider Slab;
            public bool Initialized;
            public bool LastInactive;
            public bool LastVertical;
            public bool LastShowPlanes;
            public Vector2 LastSize;
            public Vector2 LastCenter;
        }

        private readonly List<ARRaycastHit> rayHits = new();
        private readonly List<RaycastResult> uiHits = new();
        private readonly List<CreatureData> catalog = new();
        private readonly List<ARTerrariumCreature> spawnedCreatures = new();
        private readonly List<ARTerrariumPhysicsOrb> spawnedOrbs = new();
        private readonly Dictionary<TrackableId, PlaneCache> planeCaches = new();

        private PointerEventData pointerData;
        private MaterialPropertyBlock planeColorBlock;

        private GameObject pointCloudObject;
        private ParticleSystem pointCloudParticles;
        private ParticleSystemRenderer pointCloudRenderer;
        private ParticleSystem.Particle[] cloudBuffer;
        private float nextCloudUpdateTime;
        private int lastFeaturePointCount;

        private Vector3 reticleTargetPos;
        private Quaternion reticleTargetRot = Quaternion.identity;
        private bool reticleHasTargetPose;
        private bool reticleWasVertical;
        private float nextTelemetryTime;
        private string lastTelemetryMain;
        private string lastTelemetrySub;
        private float nextEnsureModeTime;
        private float nextFallbackFloorTime;

        private GameObject reticleObject;
        private SpriteRenderer reticleRenderer;
        private bool hasReticleHit;
        private SurfaceHit lastReticleHit;
        private bool anchorOpInFlight;
        private int sceneGeneration;
        private PhysicsMaterial sharedOrbPhysicsMaterial;
        private Material sharedOrbMaterial;
        private bool hasAnyActivePlane;

        private bool isSurfaceLocked;
        private ARAnchor lockedAnchor;
        private ARPlane lockedPlane;
        private bool lockedIsVertical;
        private Transform terrariumRoot;
        private bool orbsPaused;
        private float nextReacquireTime;
        private GameObject lockedSurfaceVisual;
        private Mesh lockedSurfaceMesh;
        private MeshRenderer lockedSurfaceRenderer;
        private MeshCollider lockedSurfaceCollider;

        private GameObject fallbackFloorObject;
        private BoxCollider fallbackFloorCollider;

        private TMP_Text telemetryMainText;
        private TMP_Text telemetrySubText;
        private TMP_Text speciesText;
        private TMP_Text gridButtonText;
        private Button primaryActionButton;
        private TMP_Text primaryActionText;
        private Button dropOrbButton;
        private Button removeButton;
        private Button surfaceToggleButton;
        private TMP_Text surfaceToggleText;
        private Button clearButton;
        private GameObject hudRoot;

        private int selectedSpeciesIndex;
        private ARTerrariumCreature selectedCreature;
        private bool showPlanes = true;

        private string toastMessage;
        private float toastUntil;

        private Vector2 singleStartPos;
        private bool singleStartedOverUi;
        private bool hadMultiTouch;
        private bool prevPinchValid;
        private float prevPinchDist;
        private float prevPinchAngle;

        private void Awake()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsTerrariumMode)
            {
                enabled = false;
                return;
            }

            planeColorBlock = new MaterialPropertyBlock();
            ResolveARComponents();
            ActivateARSubsystems();
            DisableCatchOverlays();
            LoadCreatureCatalog();
            BuildPointCloudVisual();
            BuildReticle();
            BuildHud();
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            ActivateARSubsystems();
            if (planeManager != null)
            {
                planeManager.trackablesChanged.AddListener(OnPlanesChanged);
                ConfigureExistingPlanes();
            }
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector(GridFocusId, Vector4.zero);
            if (planeManager != null)
            {
                planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
            }

            EnhancedTouchSupport.Disable();
        }

        private void OnDestroy()
        {
            Shader.SetGlobalVector(GridFocusId, Vector4.zero);
            if (pointCloudObject != null)
            {
                Destroy(pointCloudObject);
            }

            if (reticleObject != null)
            {
                Destroy(reticleObject);
            }

            if (hudRoot != null)
            {
                Destroy(hudRoot);
            }

            if (fallbackFloorObject != null)
            {
                Destroy(fallbackFloorObject);
            }

            if (sharedOrbPhysicsMaterial != null)
            {
                Destroy(sharedOrbPhysicsMaterial);
                sharedOrbPhysicsMaterial = null;
            }

            if (sharedOrbMaterial != null)
            {
                Destroy(sharedOrbMaterial);
                sharedOrbMaterial = null;
            }

            if (lockedSurfaceVisual != null)
            {
                Destroy(lockedSurfaceVisual);
                lockedSurfaceVisual = null;
            }

            if (lockedSurfaceMesh != null)
            {
                Destroy(lockedSurfaceMesh);
                lockedSurfaceMesh = null;
            }

            if (terrariumRoot != null)
            {
                Destroy(terrariumRoot.gameObject);
                terrariumRoot = null;
            }

            if (lockedAnchor != null)
            {
                SafeRemoveAnchor(lockedAnchor);
                lockedAnchor = null;
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextEnsureModeTime)
            {
                nextEnsureModeTime = Time.unscaledTime + 1.0f;
                EnsurePlaneDetectionMode();
            }

            if (isSurfaceLocked)
            {
                if (lockedAnchor == null && Time.unscaledTime >= nextReacquireTime)
                {
                    nextReacquireTime = Time.unscaledTime + 0.5f;
                    TryReacquireAnchor();
                }

            }

            PruneCreatures();
            PruneOrbs();
            if (!isSurfaceLocked)
            {
                UpdatePointCloudVisual();
            }

            UpdateReticle();
            HandleInput();
            if (Time.unscaledTime >= nextTelemetryTime)
            {
                nextTelemetryTime = Time.unscaledTime + 0.25f;
                UpdateTelemetry();
            }

            UpdateButtonsState();
        }

        private void LateUpdate()
        {
            if (!isSurfaceLocked || terrariumRoot == null)
            {
                return;
            }

            bool healthy = IsTrackingHealthy()
                && lockedAnchor != null
                && lockedAnchor.trackingState == TrackingState.Tracking;

            if (healthy)
            {
                Transform anchorTf = lockedAnchor.transform;
                terrariumRoot.SetPositionAndRotation(anchorTf.position, anchorTf.rotation);
            }

            SetOrbsPaused(!healthy);
        }

        private void ResolveARComponents()
        {
            planeManager = FindAnyObjectByType<ARPlaneManager>(FindObjectsInactive.Include);
            raycastManager = FindAnyObjectByType<ARRaycastManager>(FindObjectsInactive.Include);
            anchorManager = FindAnyObjectByType<ARAnchorManager>(FindObjectsInactive.Include);
            cameraManager = FindAnyObjectByType<ARCameraManager>(FindObjectsInactive.Include);

            ARCameraBackground bg = FindAnyObjectByType<ARCameraBackground>();
            arCamera = bg != null ? bg.GetComponent<Camera>() : Camera.main;

            if (planeManager != null)
            {
                pointCloudManager = planeManager.GetComponent<ARPointCloudManager>();
                if (pointCloudManager == null)
                {
                    pointCloudManager = FindAnyObjectByType<ARPointCloudManager>(FindObjectsInactive.Include);
                }

                if (pointCloudManager == null)
                {
                    pointCloudManager = planeManager.gameObject.AddComponent<ARPointCloudManager>();
                }
            }
        }

        private void ActivateARSubsystems()
        {
            if (cameraManager != null)
            {
                cameraManager.autoFocusRequested = true;
            }

            if (planeManager != null)
            {
                planeManager.requestedDetectionMode = TargetDetectionMode;
                if (!planeManager.enabled)
                {
                    planeManager.enabled = true;
                }
            }

            if (raycastManager != null && !raycastManager.enabled)
            {
                raycastManager.enabled = true;
            }

            if (anchorManager != null && !anchorManager.enabled)
            {
                anchorManager.enabled = true;
            }

            if (pointCloudManager != null && !pointCloudManager.enabled)
            {
                pointCloudManager.enabled = true;
            }
        }

        private void EnsurePlaneDetectionMode()
        {
            if (planeManager == null)
            {
                return;
            }

            if (planeManager.subsystem != null && planeManager.subsystem.running && planeManager.currentDetectionMode != TargetDetectionMode)
            {
                planeManager.requestedDetectionMode = TargetDetectionMode;
            }
        }

        private static void DisableCatchOverlays()
        {
            PlaneScanUI scanUi = FindAnyObjectByType<PlaneScanUI>(FindObjectsInactive.Include);
            if (scanUi != null)
            {
                scanUi.HideFallbackButton();
                scanUi.gameObject.SetActive(false);
            }

            GameObject fallbackObj = GameObject.Find("FallbackSpawnButton");
            if (fallbackObj != null)
            {
                fallbackObj.SetActive(false);
            }

            ARSummonRift rift = FindAnyObjectByType<ARSummonRift>(FindObjectsInactive.Include);
            if (rift != null)
            {
                rift.gameObject.SetActive(false);
            }
        }

        private void LoadCreatureCatalog()
        {
            catalog.Clear();
            GameManager game = GameManager.Instance;
            if (game?.Bestiary?.Database?.Creatures != null)
            {
                foreach (CreatureData data in game.Bestiary.Database.Creatures)
                {
                    if (data != null)
                    {
                        catalog.Add(data);
                    }
                }
            }

            selectedSpeciesIndex = 0;
        }

        private void ConfigureExistingPlanes()
        {
            if (planeManager == null)
            {
                return;
            }

            foreach (ARPlane plane in planeManager.trackables)
            {
                if (plane != null)
                {
                    ConfigurePlane(plane);
                }
            }

            if (!isSurfaceLocked)
            {
                UpdateFallbackFloorCollider();
            }
        }

        private void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            for (int i = 0; i < args.removed.Count; i++)
            {
                ARPlane removed = args.removed[i].Value;
                if (removed != null)
                {
                    planeCaches.Remove(removed.trackableId);
                }
            }

            for (int i = 0; i < args.added.Count; i++)
            {
                if (args.added[i] != null)
                {
                    ConfigurePlane(args.added[i]);
                }
            }

            for (int i = 0; i < args.updated.Count; i++)
            {
                if (args.updated[i] != null)
                {
                    ConfigurePlane(args.updated[i]);
                }
            }

            if (!isSurfaceLocked && Time.unscaledTime >= nextFallbackFloorTime)
            {
                nextFallbackFloorTime = Time.unscaledTime + 0.25f;
                UpdateFallbackFloorCollider();
            }
        }

        private static bool IsPlaneVertical(ARPlane plane)
        {
            return plane != null && (plane.alignment == PlaneAlignment.Vertical || Mathf.Abs(plane.normal.y) < 0.55f);
        }

        private void ConfigurePlane(ARPlane plane)
        {
            bool inactive = isSurfaceLocked || plane.subsumedBy != null || plane.trackingState != TrackingState.Tracking;
            TrackableId id = plane.trackableId;

            if (!planeCaches.TryGetValue(id, out PlaneCache cache))
            {
                Transform slabTf = plane.transform.Find(SlabChildName);
                BoxCollider slabBox = slabTf != null ? slabTf.GetComponent<BoxCollider>() : null;
                cache = new PlaneCache
                {
                    Renderer = plane.GetComponent<MeshRenderer>(),
                    Visualizer = plane.GetComponent<ARPlaneMeshVisualizer>(),
                    Slab = slabBox,
                    Initialized = false
                };

                LineRenderer lineRenderer = plane.GetComponent<LineRenderer>();
                if (lineRenderer != null)
                {
                    lineRenderer.forceRenderingOff = true;
                    lineRenderer.enabled = false;
                }
            }

            if (inactive)
            {
                if (!cache.Initialized || !cache.LastInactive)
                {
                    if (isSurfaceLocked && cache.Visualizer != null)
                    {
                        cache.Visualizer.enabled = false;
                    }

                    if (cache.Renderer != null)
                    {
                        cache.Renderer.forceRenderingOff = true;
                        cache.Renderer.enabled = false;
                    }

                    if (cache.Slab != null)
                    {
                        cache.Slab.enabled = false;
                    }

                    cache.Initialized = true;
                    cache.LastInactive = true;
                    planeCaches[id] = cache;
                }

                return;
            }

            bool vertical = IsPlaneVertical(plane);
            Vector2 size = plane.size;
            Vector2 center = plane.centerInPlaneSpace;

            bool stateChanged = !cache.Initialized
                || cache.LastInactive
                || cache.LastVertical != vertical
                || cache.LastShowPlanes != showPlanes;

            bool geomChanged = !cache.Initialized
                || cache.LastInactive
                || Mathf.Abs(size.x - cache.LastSize.x) > 0.03f
                || Mathf.Abs(size.y - cache.LastSize.y) > 0.03f
                || Mathf.Abs(center.x - cache.LastCenter.x) > 0.03f
                || Mathf.Abs(center.y - cache.LastCenter.y) > 0.03f;

            if (stateChanged)
            {
                if (cache.Visualizer != null && !cache.Visualizer.enabled)
                {
                    cache.Visualizer.enabled = true;
                }

                if (cache.Renderer != null)
                {
                    cache.Renderer.enabled = true;
                    cache.Renderer.forceRenderingOff = !showPlanes;
                    if (planeGridMaterial != null && cache.Renderer.sharedMaterial != planeGridMaterial)
                    {
                        cache.Renderer.sharedMaterial = planeGridMaterial;
                    }

                    Color tint = vertical ? VerticalGridColor : HorizontalGridColor;
                    cache.Renderer.GetPropertyBlock(planeColorBlock);
                    planeColorBlock.SetColor(BaseColorId, tint);
                    cache.Renderer.SetPropertyBlock(planeColorBlock);
                }
            }

            if (geomChanged)
            {
                cache.Slab = UpdatePlanePhysicsSlab(plane, cache.Slab);
                cache.LastSize = size;
                cache.LastCenter = center;
            }

            cache.Initialized = true;
            cache.LastInactive = false;
            cache.LastVertical = vertical;
            cache.LastShowPlanes = showPlanes;
            planeCaches[id] = cache;
        }

        private static BoxCollider UpdatePlanePhysicsSlab(ARPlane plane, BoxCollider cachedBox)
        {
            BoxCollider box = cachedBox;
            if (box == null)
            {
                Transform slab = plane.transform.Find(SlabChildName);
                if (slab == null)
                {
                    var go = new GameObject(SlabChildName);
                    go.transform.SetParent(plane.transform, false);
                    box = go.AddComponent<BoxCollider>();
                }
                else
                {
                    box = slab.GetComponent<BoxCollider>() ?? slab.gameObject.AddComponent<BoxCollider>();
                }
            }

            box.enabled = true;
            Vector2 size = plane.size;
            Vector2 center = plane.centerInPlaneSpace;
            box.center = new Vector3(center.x, -0.04f, center.y);
            box.size = new Vector3(Mathf.Max(0.15f, size.x), 0.08f, Mathf.Max(0.15f, size.y));
            return box;
        }

        private void UpdateFallbackFloorCollider()
        {
            if (planeManager == null)
            {
                return;
            }

            ARPlane lowestPlane = null;
            float minY = float.MaxValue;
            foreach (ARPlane plane in planeManager.trackables)
            {
                if (plane == null || plane.subsumedBy != null || plane.trackingState == TrackingState.None || IsPlaneVertical(plane))
                {
                    continue;
                }

                float y = plane.center.y;
                if (y < minY)
                {
                    minY = y;
                    lowestPlane = plane;
                }
            }

            if (lowestPlane == null)
            {
                if (fallbackFloorCollider != null)
                {
                    fallbackFloorCollider.enabled = false;
                }

                return;
            }

            if (fallbackFloorObject == null)
            {
                fallbackFloorObject = new GameObject("TerrariumFallbackFloor");
                fallbackFloorCollider = fallbackFloorObject.AddComponent<BoxCollider>();
                fallbackFloorCollider.size = new Vector3(20f, 0.10f, 20f);
            }

            fallbackFloorObject.transform.position = new Vector3(lowestPlane.center.x, minY - 0.06f, lowestPlane.center.z);
            fallbackFloorCollider.enabled = true;
        }

        private void BuildPointCloudVisual()
        {
            pointCloudObject = new GameObject("TerrariumPointCloud");
            pointCloudParticles = pointCloudObject.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = pointCloudParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = MaxCloudParticles;
            main.startLifetime = 10f;
            main.startSize = 0.016f;
            main.startColor = new Color(0.70f, 0.92f, 1f, 0.72f);

            ParticleSystem.EmissionModule emission = pointCloudParticles.emission;
            emission.enabled = false;

            pointCloudRenderer = pointCloudObject.GetComponent<ParticleSystemRenderer>();
            if (pointCloudRenderer != null && pointCloudMaterial != null)
            {
                pointCloudRenderer.sharedMaterial = pointCloudMaterial;
            }

            cloudBuffer = new ParticleSystem.Particle[MaxCloudParticles];
        }

        private void UpdatePointCloudVisual()
        {
            if (pointCloudParticles == null || pointCloudManager == null)
            {
                return;
            }

            bool anyPlane = false;
            if (planeManager != null)
            {
                foreach (ARPlane plane in planeManager.trackables)
                {
                    if (plane != null && plane.subsumedBy == null && plane.trackingState != TrackingState.None)
                    {
                        anyPlane = true;
                        break;
                    }
                }
            }

            hasAnyActivePlane = anyPlane;
            if (pointCloudRenderer != null)
            {
                pointCloudRenderer.forceRenderingOff = !showPlanes || hasAnyActivePlane;
            }

            if (Time.unscaledTime < nextCloudUpdateTime)
            {
                return;
            }

            nextCloudUpdateTime = Time.unscaledTime + 0.12f;

            int written = 0;
            foreach (ARPointCloud cloud in pointCloudManager.trackables)
            {
                if (cloud == null || !cloud.positions.HasValue)
                {
                    continue;
                }

                NativeSlice<Vector3> positions = cloud.positions.Value;
                Transform cloudTf = cloud.transform;
                for (int i = 0; i < positions.Length && written < MaxCloudParticles; i++)
                {
                    cloudBuffer[written].position = cloudTf.TransformPoint(positions[i]);
                    cloudBuffer[written].startColor = new Color(0.65f, 0.90f, 1f, 0.75f);
                    cloudBuffer[written].startSize = 0.016f;
                    cloudBuffer[written].remainingLifetime = 1f;
                    cloudBuffer[written].startLifetime = 1f;
                    written++;
                }
            }

            lastFeaturePointCount = written;
            pointCloudParticles.SetParticles(cloudBuffer, written);
        }

        private void BuildReticle()
        {
            reticleObject = new GameObject("TerrariumReticle");
            reticleObject.transform.localScale = Vector3.one * 0.20f;
            reticleRenderer = reticleObject.AddComponent<SpriteRenderer>();
            reticleRenderer.sprite = reticleSprite;
            reticleRenderer.color = new Color(0.76f, 0.86f, 1f, 0.92f);
            reticleObject.SetActive(false);
        }

        private static bool IsTrackingHealthy()
        {
            return ARSession.state == ARSessionState.SessionTracking
                && ARSession.notTrackingReason == NotTrackingReason.None;
        }

        private static ARPlane ResolvePlaneRoot(ARPlane plane)
        {
            int guard = 0;
            while (plane != null && plane.subsumedBy != null && guard++ < 16)
            {
                plane = plane.subsumedBy;
            }

            return plane;
        }

        private static bool IsPointOverPlane(ARPlane plane, Vector3 worldPoint, float margin)
        {
            if (plane == null)
            {
                return false;
            }

            Vector3 local = plane.transform.InverseTransformPoint(worldPoint);
            Vector2 center = plane.centerInPlaneSpace;
            Vector2 half = plane.size * 0.5f;
            return Mathf.Abs(local.x - center.x) <= half.x + margin
                && Mathf.Abs(local.z - center.y) <= half.y + margin;
        }

        private Quaternion BuildSurfaceRotation(ARPlane plane, bool isVertical, Vector3 point)
        {
            Vector3 normal = plane != null ? plane.normal : Vector3.up;
            if (normal.sqrMagnitude < 0.001f)
            {
                normal = Vector3.up;
            }
            else
            {
                normal.Normalize();
            }

            Vector3 camPos = arCamera != null ? arCamera.transform.position : point + Vector3.up;
            if (Vector3.Dot(normal, camPos - point) < 0f)
            {
                normal = -normal;
            }

            if (!isVertical)
            {
                Vector3 flatForward = arCamera != null
                    ? new Vector3(arCamera.transform.forward.x, 0f, arCamera.transform.forward.z)
                    : Vector3.forward;
                if (flatForward.sqrMagnitude < 0.001f)
                {
                    flatForward = Vector3.forward;
                }

                flatForward.Normalize();
                Vector3 up = normal.y > 0.2f ? normal : Vector3.up;
                return Quaternion.LookRotation(flatForward, up);
            }

            Vector3 wallNormal = new(normal.x, 0f, normal.z);
            if (wallNormal.sqrMagnitude < 0.001f)
            {
                wallNormal = camPos - point;
                wallNormal.y = 0f;
            }

            if (wallNormal.sqrMagnitude < 0.001f)
            {
                wallNormal = Vector3.forward;
            }

            wallNormal.Normalize();
            return Quaternion.FromToRotation(Vector3.up, wallNormal);
        }

        private bool TryRaycastSurface(Vector2 screenPos, out SurfaceHit hit)
        {
            hit = default;
            if (raycastManager == null || !raycastManager.enabled || planeManager == null || !IsTrackingHealthy())
            {
                return false;
            }

            rayHits.Clear();
            if (!raycastManager.Raycast(screenPos, rayHits, PlaneRaycastMask) || rayHits.Count == 0)
            {
                return false;
            }

            Vector3 camPos = arCamera != null ? arCamera.transform.position : Vector3.zero;
            bool hasCamera = arCamera != null;
            ARPlane bestPlane = null;
            float bestDist = float.MaxValue;
            Vector3 bestPoint = default;

            for (int i = 0; i < rayHits.Count; i++)
            {
                ARRaycastHit rayHit = rayHits[i];
                if ((rayHit.hitType & TrackableType.PlaneWithinPolygon) == 0)
                {
                    continue;
                }

                ARPlane plane = planeManager.GetPlane(rayHit.trackableId);
                plane = ResolvePlaneRoot(plane);
                if (plane == null || plane.trackingState != TrackingState.Tracking)
                {
                    continue;
                }

                Vector3 point = rayHit.pose.position;
                float dist = hasCamera ? Vector3.Distance(camPos, point) : 0f;
                if (hasCamera && (dist < 0.22f || dist > MaxPlacementDistance))
                {
                    continue;
                }

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestPlane = plane;
                    bestPoint = point;
                }
            }

            if (bestPlane == null)
            {
                return false;
            }

            bool isVertical = IsPlaneVertical(bestPlane);
            Quaternion rot = BuildSurfaceRotation(bestPlane, isVertical, bestPoint);
            hit = new SurfaceHit
            {
                Pose = new Pose(bestPoint, rot),
                Plane = bestPlane,
                IsVertical = isVertical,
                IsFromPlane = true
            };
            return true;
        }

        private ARPlane ResolveLockedPlaneRoot()
        {
            ARPlane root = ResolvePlaneRoot(lockedPlane);
            if (root != null)
            {
                lockedPlane = root;
                return root;
            }

            if (planeManager == null || terrariumRoot == null)
            {
                return null;
            }

            Vector3 rootPos = terrariumRoot.position;
            Vector3 rootUp = terrariumRoot.up;
            ARPlane best = null;
            float bestScore = float.MaxValue;
            foreach (ARPlane plane in planeManager.trackables)
            {
                if (plane == null || plane.subsumedBy != null || plane.trackingState != TrackingState.Tracking)
                {
                    continue;
                }

                if (IsPlaneVertical(plane) != lockedIsVertical)
                {
                    continue;
                }

                Vector3 n = plane.normal;
                if (Vector3.Dot(n, rootUp) < 0f)
                {
                    n = -n;
                }

                if (Vector3.Dot(n, rootUp) < 0.85f)
                {
                    continue;
                }

                if (!IsPointOverPlane(plane, rootPos, 0.45f))
                {
                    continue;
                }

                float planeDist = Mathf.Abs(Vector3.Dot(rootPos - plane.center, n));
                if (planeDist > 0.45f || planeDist >= bestScore)
                {
                    continue;
                }

                bestScore = planeDist;
                best = plane;
            }

            if (best != null)
            {
                lockedPlane = best;
            }

            return best;
        }

        private bool TryRaycastLockedSurface(Vector2 screenPos, out SurfaceHit hit)
        {
            hit = default;
            if (!isSurfaceLocked || raycastManager == null || !raycastManager.enabled || planeManager == null || !IsTrackingHealthy())
            {
                return false;
            }

            ARPlane lockedRoot = ResolveLockedPlaneRoot();
            if (lockedRoot == null || lockedRoot.trackingState != TrackingState.Tracking)
            {
                return false;
            }

            rayHits.Clear();
            if (!raycastManager.Raycast(screenPos, rayHits, PlaneRaycastMask) || rayHits.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < rayHits.Count; i++)
            {
                ARRaycastHit rayHit = rayHits[i];
                if ((rayHit.hitType & TrackableType.PlaneWithinPolygon) == 0)
                {
                    continue;
                }

                ARPlane candidate = planeManager.GetPlane(rayHit.trackableId);
                ARPlane candidateRoot = ResolvePlaneRoot(candidate);
                if (candidateRoot == null || candidateRoot != lockedRoot || candidateRoot.trackingState != TrackingState.Tracking)
                {
                    continue;
                }

                if (IsPlaneVertical(candidateRoot) != lockedIsVertical)
                {
                    continue;
                }

                Quaternion rot = terrariumRoot != null
                    ? terrariumRoot.rotation
                    : BuildSurfaceRotation(candidateRoot, lockedIsVertical, rayHit.pose.position);
                hit = new SurfaceHit
                {
                    Pose = new Pose(rayHit.pose.position, rot),
                    Plane = candidateRoot,
                    IsVertical = lockedIsVertical,
                    IsFromPlane = true
                };
                return true;
            }

            return false;
        }

        private void UpdateReticle()
        {
            Vector2 center = new(Screen.width * 0.5f, Screen.height * 0.5f);
            SurfaceHit hit;
            bool hasHit = isSurfaceLocked
                ? TryRaycastLockedSurface(center, out hit)
                : TryRaycastSurface(center, out hit);

            hasReticleHit = hasHit;
            lastReticleHit = hit;

            if (!hasHit)
            {
                reticleHasTargetPose = false;
                Shader.SetGlobalVector(GridFocusId, Vector4.zero);
                if (reticleObject != null && reticleObject.activeSelf)
                {
                    reticleObject.SetActive(false);
                }

                return;
            }

            Shader.SetGlobalVector(GridFocusId, new Vector4(hit.Pose.position.x, hit.Pose.position.y, hit.Pose.position.z, 1f));

            bool nearCreature = false;
            if (isSurfaceLocked)
            {
                for (int i = 0; i < spawnedCreatures.Count; i++)
                {
                    ARTerrariumCreature creature = spawnedCreatures[i];
                    if (creature != null && Vector3.Distance(creature.transform.position, hit.Pose.position) < 0.24f)
                    {
                        nearCreature = true;
                        break;
                    }
                }
            }

            if (reticleObject == null)
            {
                return;
            }

            if (nearCreature)
            {
                if (reticleObject.activeSelf)
                {
                    reticleObject.SetActive(false);
                }

                return;
            }

            Vector3 desiredPos = hit.Pose.position + hit.Pose.up * 0.01f;
            Quaternion desiredRot = hit.Pose.rotation * Quaternion.Euler(90f, 0f, 0f);
            bool orientationChanged = hit.IsVertical != reticleWasVertical;
            reticleWasVertical = hit.IsVertical;
            bool wasInactive = !reticleObject.activeSelf;
            if (wasInactive)
            {
                reticleObject.SetActive(true);
            }

            if (wasInactive || !reticleHasTargetPose || orientationChanged)
            {
                reticleObject.transform.SetPositionAndRotation(desiredPos, desiredRot);
                reticleHasTargetPose = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
                reticleObject.transform.SetPositionAndRotation(
                    Vector3.Lerp(reticleObject.transform.position, desiredPos, k),
                    Quaternion.Slerp(reticleObject.transform.rotation, desiredRot, k));
            }

            reticleRenderer.color = hit.IsVertical
                ? new Color(1f, 0.84f, 0.35f, 0.94f)
                : new Color(0.55f, 0.95f, 1f, 0.94f);
        }

        private void HandleInput()
        {
            int count = Touch.activeTouches.Count;
            if (count == 0)
            {
                hadMultiTouch = false;
                prevPinchValid = false;
                return;
            }

            if (count >= 2)
            {
                Touch t0 = Touch.activeTouches[0];
                Touch t1 = Touch.activeTouches[1];
                if (IsOverUI(t0.screenPosition) || IsOverUI(t1.screenPosition))
                {
                    prevPinchValid = false;
                    return;
                }

                hadMultiTouch = true;
                Vector2 p0 = t0.screenPosition;
                Vector2 p1 = t1.screenPosition;
                float dist = Vector2.Distance(p0, p1);
                float angle = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;

                if (prevPinchValid && selectedCreature != null)
                {
                    if (prevPinchDist > 8f && dist > 8f)
                    {
                        selectedCreature.ApplyScaleMultiplier(dist / prevPinchDist);
                    }

                    float deltaAng = Mathf.DeltaAngle(prevPinchAngle, angle);
                    if (Mathf.Abs(deltaAng) > 1.2f)
                    {
                        selectedCreature.ApplyYawDelta(-deltaAng * 1.25f);
                    }
                }

                prevPinchDist = dist;
                prevPinchAngle = angle;
                prevPinchValid = true;
                return;
            }

            prevPinchValid = false;
            Touch touch = Touch.activeTouches[0];
            if (touch.phase == TouchPhase.Began)
            {
                singleStartPos = touch.screenPosition;
                singleStartedOverUi = IsOverUI(touch.screenPosition);
            }
            else if (touch.phase == TouchPhase.Ended)
            {
                if (!singleStartedOverUi && !hadMultiTouch && !IsOverUI(touch.screenPosition)
                    && Vector2.Distance(singleStartPos, touch.screenPosition) < 32f)
                {
                    HandleSingleTap(touch.screenPosition);
                }
            }
        }

        private void HandleSingleTap(Vector2 screenPos)
        {
            if (!isSurfaceLocked)
            {
                if (anchorOpInFlight)
                {
                    return;
                }

                if (TryRaycastSurface(screenPos, out SurfaceHit scanHit))
                {
                    LockSurfaceAsync(scanHit);
                }

                return;
            }

            if (arCamera != null)
            {
                Ray ray = arCamera.ScreenPointToRay(screenPos);
                RaycastHit[] hits = Physics.RaycastAll(ray, 12f);
                ARTerrariumCreature closestCreature = null;
                float bestDist = float.MaxValue;
                for (int i = 0; i < hits.Length; i++)
                {
                    ARTerrariumCreature candidate = hits[i].collider.GetComponentInParent<ARTerrariumCreature>();
                    if (candidate != null && hits[i].distance < bestDist)
                    {
                        bestDist = hits[i].distance;
                        closestCreature = candidate;
                    }
                }

                if (closestCreature != null)
                {
                    SelectCreature(closestCreature);
                    closestCreature.TriggerTapReaction();
                    SpawnBurst(closestCreature.transform.position + Vector3.up * 0.25f, new Color(1f, 0.86f, 0.42f));
                    GameManager.Instance?.Audio?.PlayRiftTap(2, 3);
                    GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
                    string label = closestCreature.Data != null ? closestCreature.Data.DisplayName : "Дух";
                    ShowToast($"Выбран: {label}");
                    return;
                }
            }

            if (!TryRaycastLockedSurface(screenPos, out SurfaceHit hit))
            {
                return;
            }

            if (selectedCreature != null)
            {
                MoveCreatureOnLockedSurface(selectedCreature, hit);
            }
            else
            {
                PlaceCreatureOnLockedSurface(hit);
            }
        }

        private void OnPrimaryActionClicked()
        {
            if (!hasReticleHit)
            {
                ShowToast(isSurfaceLocked
                    ? "Наведи прицел на сетку"
                    : "Наведи прицел на пол или стену");
                return;
            }

            if (!isSurfaceLocked)
            {
                LockSurfaceAsync(lastReticleHit);
            }
            else
            {
                PlaceCreatureOnLockedSurface(lastReticleHit);
            }
        }

        private void OnSurfaceToggleClicked()
        {
            if (isSurfaceLocked)
            {
                UnlockSurface(showToast: true);
            }
            else
            {
                ResetARTracking();
            }
        }

        private bool IsAnchorManagerReady()
        {
            return anchorManager != null && anchorManager.enabled && anchorManager.subsystem != null && anchorManager.subsystem.running;
        }

        private void SafeRemoveAnchor(ARAnchor anchor)
        {
            if (anchor == null || anchorManager == null || !anchorManager.enabled || anchorManager.subsystem == null)
            {
                return;
            }

            try
            {
                anchorManager.TryRemoveAnchor(anchor);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ARTerrariumController] TryRemoveAnchor: {e.Message}");
            }
        }

        private async void LockSurfaceAsync(SurfaceHit hit)
        {
            if (anchorOpInFlight || isSurfaceLocked)
            {
                return;
            }

            if (!IsAnchorManagerReady())
            {
                ShowToast("AR-трекинг ещё запускается");
                return;
            }

            ARPlane plane = ResolvePlaneRoot(hit.Plane);
            if (plane == null || plane.trackingState != TrackingState.Tracking)
            {
                ShowToast("Поверхность потеряна - наведи заново");
                return;
            }

            int gen = sceneGeneration;
            anchorOpInFlight = true;
            try
            {
                ARAnchor anchor = anchorManager.AttachAnchor(plane, hit.Pose);
                if (anchor == null)
                {
                    var result = await anchorManager.TryAddAnchorAsync(hit.Pose);
                    if (this == null || !isActiveAndEnabled || gen != sceneGeneration)
                    {
                        if (result.status.IsSuccess() && result.value != null)
                        {
                            SafeRemoveAnchor(result.value);
                        }

                        return;
                    }

                    if (result.status.IsSuccess())
                    {
                        anchor = result.value;
                    }
                }

                if (anchor == null)
                {
                    ShowToast("Не удалось зафиксировать поверхность");
                    return;
                }

                lockedAnchor = anchor;
                lockedPlane = plane;
                lockedIsVertical = IsPlaneVertical(plane);
                isSurfaceLocked = true;
                orbsPaused = false;
                EnsureTerrariumRoot();
                terrariumRoot.SetPositionAndRotation(anchor.transform.position, anchor.transform.rotation);

                if (planeManager != null)
                {
                    planeManager.requestedDetectionMode = TargetDetectionMode;
                    ConfigureExistingPlanes();
                }

                if (fallbackFloorCollider != null)
                {
                    fallbackFloorCollider.enabled = false;
                }

                if (pointCloudParticles != null && cloudBuffer != null)
                {
                    pointCloudParticles.SetParticles(cloudBuffer, 0);
                }

                if (pointCloudRenderer != null)
                {
                    pointCloudRenderer.forceRenderingOff = true;
                }

                reticleHasTargetPose = false;
                hasReticleHit = false;
                BuildLockedSurfaceVisual();
                GameManager.Instance?.Audio?.PlayLanternLure();
                GameManager.Instance?.Settings?.Vibrate(HapticPattern.Success);
                ShowToast(lockedIsVertical ? "Стена зафиксирована - ставь духов!" : "Пол зафиксирован - ставь духов!");
                ForceTelemetryRefresh();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ARTerrariumController] Ошибка фиксации поверхности: {e.Message}");
                if (this != null && isActiveAndEnabled)
                {
                    ShowToast("Не удалось зафиксировать поверхность");
                }
            }
            finally
            {
                anchorOpInFlight = false;
            }
        }

        private void UnlockSurface(bool showToast = true)
        {
            ClearAll(quiet: true);

            if (lockedSurfaceVisual != null)
            {
                Destroy(lockedSurfaceVisual);
                lockedSurfaceVisual = null;
                lockedSurfaceRenderer = null;
                lockedSurfaceCollider = null;
            }

            if (lockedSurfaceMesh != null)
            {
                Destroy(lockedSurfaceMesh);
                lockedSurfaceMesh = null;
            }

            if (terrariumRoot != null)
            {
                Destroy(terrariumRoot.gameObject);
                terrariumRoot = null;
            }

            if (lockedAnchor != null)
            {
                SafeRemoveAnchor(lockedAnchor);
                lockedAnchor = null;
            }

            lockedPlane = null;
            orbsPaused = false;
            isSurfaceLocked = false;
            hasReticleHit = false;
            lastReticleHit = default;
            reticleHasTargetPose = false;
            reticleWasVertical = false;
            Shader.SetGlobalVector(GridFocusId, Vector4.zero);

            if (reticleObject != null)
            {
                reticleObject.SetActive(false);
            }

            if (planeManager != null)
            {
                planeManager.requestedDetectionMode = TargetDetectionMode;
                ConfigureExistingPlanes();
            }

            if (pointCloudRenderer != null)
            {
                pointCloudRenderer.forceRenderingOff = !showPlanes;
            }

            if (showToast)
            {
                ShowToast("Выбери новую поверхность");
            }

            ForceTelemetryRefresh();
        }

        private void EnsureTerrariumRoot()
        {
            if (terrariumRoot != null)
            {
                return;
            }

            GameObject rootGo = new GameObject(TerrariumRootName);
            terrariumRoot = rootGo.transform;
        }

        private void SetOrbsPaused(bool value)
        {
            if (orbsPaused == value)
            {
                return;
            }

            orbsPaused = value;
            for (int i = 0; i < spawnedOrbs.Count; i++)
            {
                ARTerrariumPhysicsOrb orb = spawnedOrbs[i];
                if (orb != null)
                {
                    orb.SetPaused(value);
                }
            }
        }

        private void TryReacquireAnchor()
        {
            if (!isSurfaceLocked || lockedAnchor != null || !IsTrackingHealthy() || !IsAnchorManagerReady())
            {
                return;
            }

            ARPlane plane = ResolveLockedPlaneRoot();
            if (plane == null || plane.trackingState != TrackingState.Tracking)
            {
                return;
            }

            Vector3 pos = terrariumRoot != null ? terrariumRoot.position : plane.center;
            Quaternion rot = plane.transform.rotation;
            try
            {
                ARAnchor anchor = anchorManager.AttachAnchor(plane, new Pose(pos, rot));
                if (anchor == null)
                {
                    anchor = anchorManager.AttachAnchor(plane, new Pose(plane.center, rot));
                }

                if (anchor != null)
                {
                    lockedAnchor = anchor;
                    nextReacquireTime = 0f;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ARTerrariumController] TryReacquireAnchor: {e.Message}");
            }
        }

        private static void BuildRectanglePlaneMesh(ARPlane plane, Mesh mesh)
        {
            if (plane == null || mesh == null)
            {
                return;
            }

            Vector2 center = plane.centerInPlaneSpace;
            Vector2 half = plane.size * 0.5f;
            float x0 = center.x - Mathf.Max(0.05f, half.x);
            float x1 = center.x + Mathf.Max(0.05f, half.x);
            float z0 = center.y - Mathf.Max(0.05f, half.y);
            float z1 = center.y + Mathf.Max(0.05f, half.y);

            mesh.Clear();
            mesh.vertices = new[]
            {
                new Vector3(x0, 0f, z0),
                new Vector3(x1, 0f, z0),
                new Vector3(x1, 0f, z1),
                new Vector3(x0, 0f, z1)
            };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[]
            {
                new Vector2(x0, z0),
                new Vector2(x1, z0),
                new Vector2(x1, z1),
                new Vector2(x0, z1)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
        }

        private void BuildLockedSurfaceVisual()
        {
            if (terrariumRoot == null)
            {
                return;
            }

            ARPlane plane = ResolveLockedPlaneRoot();
            if (plane == null)
            {
                return;
            }

            if (lockedSurfaceVisual == null)
            {
                lockedSurfaceVisual = new GameObject("LockedSurface");
            }

            // Surface lives under the anchored terrarium root (same space as creatures and orbs),
            // so live ARPlane pose/boundary refinements can never move or jitter the locked grid.
            Transform surfaceTf = lockedSurfaceVisual.transform;
            surfaceTf.SetParent(terrariumRoot, false);
            Matrix4x4 planeToRoot = terrariumRoot.worldToLocalMatrix * plane.transform.localToWorldMatrix;
            Vector3 planeLocalPos = planeToRoot.GetColumn(3);
            Vector3 planeLocalUp = planeToRoot.GetColumn(1);
            Vector3 planeLocalForward = planeToRoot.GetColumn(2);
            surfaceTf.localPosition = planeLocalPos;
            surfaceTf.localRotation = planeLocalUp.sqrMagnitude > 0.0001f && planeLocalForward.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(planeLocalForward.normalized, planeLocalUp.normalized)
                : Quaternion.identity;
            surfaceTf.localScale = Vector3.one;

            if (lockedSurfaceCollider == null)
            {
                lockedSurfaceCollider = lockedSurfaceVisual.GetComponent<MeshCollider>();
                if (lockedSurfaceCollider == null)
                {
                    lockedSurfaceCollider = lockedSurfaceVisual.AddComponent<MeshCollider>();
                }
            }

            if (lockedSurfaceMesh == null)
            {
                lockedSurfaceMesh = new Mesh { name = "LockedSurfaceMesh" };
            }

            MeshFilter mf = lockedSurfaceVisual.GetComponent<MeshFilter>();
            if (mf == null)
            {
                mf = lockedSurfaceVisual.AddComponent<MeshFilter>();
            }

            if (lockedSurfaceRenderer == null)
            {
                lockedSurfaceRenderer = lockedSurfaceVisual.GetComponent<MeshRenderer>();
                if (lockedSurfaceRenderer == null)
                {
                    lockedSurfaceRenderer = lockedSurfaceVisual.AddComponent<MeshRenderer>();
                }
            }

            lockedSurfaceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lockedSurfaceRenderer.receiveShadows = false;
            lockedSurfaceRenderer.forceRenderingOff = !showPlanes;
            if (planeGridMaterial != null)
            {
                lockedSurfaceRenderer.sharedMaterial = planeGridMaterial;
            }

            Color tint = lockedIsVertical ? VerticalGridColor : HorizontalGridColor;
            lockedSurfaceRenderer.GetPropertyBlock(planeColorBlock);
            planeColorBlock.SetColor(BaseColorId, tint);
            lockedSurfaceRenderer.SetPropertyBlock(planeColorBlock);

            bool generated = false;
            NativeArray<Vector2> boundary = plane.boundary;
            try
            {
                if (boundary.IsCreated && boundary.Length >= 3)
                {
                    generated = ARPlaneMeshGenerator.TryGenerateMesh(lockedSurfaceMesh, boundary);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ARTerrariumController] TryGenerateMesh: {e.Message}");
            }

            if (!generated || lockedSurfaceMesh.vertexCount < 3)
            {
                BuildRectanglePlaneMesh(plane, lockedSurfaceMesh);
            }

            lockedSurfaceMesh.name = "LockedSurfaceMesh";
            lockedSurfaceMesh.RecalculateBounds();
            mf.sharedMesh = lockedSurfaceMesh;

            if (lockedSurfaceCollider != null)
            {
                lockedSurfaceCollider.sharedMesh = null;
                lockedSurfaceCollider.sharedMesh = lockedSurfaceMesh;
                lockedSurfaceCollider.enabled = true;
            }
        }

        private void PlaceCreatureOnLockedSurface(SurfaceHit hit)
        {
            if (!isSurfaceLocked || lockedAnchor == null || terrariumRoot == null)
            {
                ShowToast("Сначала зафиксируй поверхность");
                return;
            }

            if (!IsTrackingHealthy() || lockedAnchor.trackingState != TrackingState.Tracking)
            {
                ShowToast("Трекинг потерян - подожди восстановления");
                return;
            }

            CreatureData data = catalog.Count > 0 ? catalog[selectedSpeciesIndex] : null;
            GameObject prefab = data != null && data.ModelPrefab != null ? data.ModelPrefab : fallbackCreaturePrefab;
            if (prefab == null)
            {
                ShowToast("Нет модели духа");
                return;
            }

            Vector3 localPos = terrariumRoot.InverseTransformPoint(hit.Pose.position);
            localPos.y = 0f;

            GameObject instance = Instantiate(prefab);
            ARTerrariumCreature creature = instance.AddComponent<ARTerrariumCreature>();
            Transform camTf = arCamera != null ? arCamera.transform : null;
            creature.Initialize(data, terrariumRoot, camTf, lockedIsVertical, reticleSprite, localPos);
            spawnedCreatures.Add(creature);
            SelectCreature(creature);

            SpawnBurst(hit.Pose.position + hit.Pose.up * 0.25f, new Color(0.75f, 0.85f, 1f));
            GameManager.Instance?.Audio?.PlayLanternLure();
            GameManager.Instance?.Settings?.Vibrate(HapticPattern.Success);

            string name = data != null ? data.DisplayName : "Дух";
            ShowToast(lockedIsVertical ? $"Поставлен на стену: {name}" : $"Поставлен на пол: {name}");
            ForceTelemetryRefresh();
        }

        private void MoveCreatureOnLockedSurface(ARTerrariumCreature creature, SurfaceHit hit)
        {
            if (!isSurfaceLocked || lockedAnchor == null || terrariumRoot == null || creature == null)
            {
                return;
            }

            Vector3 localPos = terrariumRoot.InverseTransformPoint(hit.Pose.position);
            localPos.y = 0f;
            creature.MoveOnLockedSurface(localPos, lockedIsVertical);

            SpawnBurst(hit.Pose.position + hit.Pose.up * 0.2f, new Color(1f, 0.84f, 0.4f));
            GameManager.Instance?.Audio?.PlayChainStep(1);
            GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
            ShowToast(lockedIsVertical ? "Перемещён на стену" : "Перемещён по полу");
            ForceTelemetryRefresh();
        }

        private void DropPhysicsOrb()
        {
            if (!isSurfaceLocked || lockedAnchor == null || terrariumRoot == null)
            {
                ShowToast("Сначала зафиксируй поверхность");
                return;
            }

            if (!IsTrackingHealthy() || lockedAnchor.trackingState != TrackingState.Tracking)
            {
                ShowToast("Трекинг потерян - подожди восстановления");
                return;
            }

            if (!hasReticleHit)
            {
                ShowToast("Наведи прицел на поверхность");
                return;
            }

            Vector3 spawnPos;
            Vector3 initialVel;
            if (lastReticleHit.IsVertical)
            {
                spawnPos = lastReticleHit.Pose.position + lastReticleHit.Pose.up * 0.34f + Vector3.up * 0.16f;
                initialVel = -lastReticleHit.Pose.up * 0.95f + Vector3.up * 0.28f;
            }
            else
            {
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * 0.035f;
                spawnPos = lastReticleHit.Pose.position + new Vector3(jitter.x, 0.42f, jitter.y);
                initialVel = Vector3.down * 0.35f;
            }

            while (spawnedOrbs.Count >= MaxOrbs)
            {
                ARTerrariumPhysicsOrb oldest = spawnedOrbs[0];
                spawnedOrbs.RemoveAt(0);
                if (oldest != null)
                {
                    Destroy(oldest.gameObject);
                }
            }

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "TerrariumOrb";
            sphere.transform.position = spawnPos;
            sphere.transform.SetParent(terrariumRoot, true);
            sphere.transform.localScale = Vector3.one * 0.09f;

            Renderer rend = sphere.GetComponent<Renderer>();
            if (rend != null && orbMaterial != null)
            {
                if (sharedOrbMaterial == null)
                {
                    sharedOrbMaterial = new Material(orbMaterial) { name = "TerrariumOrbMat" };
                    if (sharedOrbMaterial.HasProperty(BaseColorId))
                    {
                        sharedOrbMaterial.SetColor(BaseColorId, new Color(0.95f, 0.62f, 0.18f, 1f));
                    }

                    if (sharedOrbMaterial.HasProperty(EmissionColorId))
                    {
                        sharedOrbMaterial.SetColor(EmissionColorId, new Color(0.18f, 0.09f, 0.02f, 1f));
                    }

                    if (sharedOrbMaterial.HasProperty(AmbientStrengthId))
                    {
                        sharedOrbMaterial.SetFloat(AmbientStrengthId, 0.25f);
                    }

                    if (sharedOrbMaterial.HasProperty(RimStrengthId))
                    {
                        sharedOrbMaterial.SetFloat(RimStrengthId, 0.45f);
                    }

                    if (sharedOrbMaterial.HasProperty(ShadeStepsId))
                    {
                        sharedOrbMaterial.SetFloat(ShadeStepsId, 4f);
                    }
                }

                rend.sharedMaterial = sharedOrbMaterial;
            }

            if (sharedOrbPhysicsMaterial == null)
            {
                sharedOrbPhysicsMaterial = new PhysicsMaterial("TerrariumOrbPhysics")
                {
                    bounciness = 0.46f,
                    dynamicFriction = 0.6f,
                    staticFriction = 0.7f,
                    bounceCombine = PhysicsMaterialCombine.Maximum
                };
            }

            ARTerrariumPhysicsOrb orb = sphere.AddComponent<ARTerrariumPhysicsOrb>();
            orb.Initialize(initialVel, sharedOrbPhysicsMaterial);
            if (orbsPaused)
            {
                orb.SetPaused(true);
            }

            orb.Bounced += pos => SpawnBurst(pos, new Color(1f, 0.85f, 0.45f), 6, 0.16f, 0.26f);
            spawnedOrbs.Add(orb);

            GameManager.Instance?.Audio?.PlayRuneStart();
            ShowToast("Физический шар сброшен");
        }

        private void RemoveSelectedCreature()
        {
            PruneCreatures();
            if (selectedCreature == null)
            {
                return;
            }

            ARTerrariumCreature target = selectedCreature;
            spawnedCreatures.Remove(target);
            Vector3 pos = target.transform.position + Vector3.up * 0.2f;

            Destroy(target.gameObject);
            SpawnBurst(pos, new Color(1f, 0.55f, 0.35f));
            PruneCreatures();
            selectedCreature = spawnedCreatures.Count > 0 ? spawnedCreatures[spawnedCreatures.Count - 1] : null;
            if (selectedCreature != null)
            {
                selectedCreature.SetSelected(true);
            }

            GameManager.Instance?.Audio?.PlayCatchMiss();
            ShowToast("Дух удалён");
            ForceTelemetryRefresh();
        }

        private void ClearAll(bool quiet = false)
        {
            sceneGeneration++;
            for (int i = 0; i < spawnedCreatures.Count; i++)
            {
                ARTerrariumCreature c = spawnedCreatures[i];
                if (c == null)
                {
                    continue;
                }

                Destroy(c.gameObject);
            }

            spawnedCreatures.Clear();
            selectedCreature = null;

            for (int i = 0; i < spawnedOrbs.Count; i++)
            {
                if (spawnedOrbs[i] != null)
                {
                    Destroy(spawnedOrbs[i].gameObject);
                }
            }

            spawnedOrbs.Clear();
            if (!quiet)
            {
                ShowToast("Сцена очищена");
                ForceTelemetryRefresh();
            }
        }

        private void ResetARTracking()
        {
            UnlockSurface(showToast: false);
            planeCaches.Clear();

            ARSession session = FindAnyObjectByType<ARSession>();
            if (session != null)
            {
                session.Reset();
            }

            ShowToast("AR-трекинг сброшен, просканируй заново");
            ForceTelemetryRefresh();
        }

        private void TogglePlaneGrid()
        {
            showPlanes = !showPlanes;
            if (lockedSurfaceRenderer != null)
            {
                lockedSurfaceRenderer.forceRenderingOff = !showPlanes;
            }

            ConfigureExistingPlanes();
            if (gridButtonText != null)
            {
                gridButtonText.text = showPlanes ? "Сетка: ВКЛ" : "Сетка: ВЫКЛ";
            }

            ShowToast(showPlanes ? "Сетка поверхностей включена" : "Сетка поверхностей скрыта");
        }

        private void CycleSpecies(int delta)
        {
            if (catalog.Count == 0)
            {
                return;
            }

            selectedSpeciesIndex = (selectedSpeciesIndex + delta + catalog.Count) % catalog.Count;
            UpdateSpeciesLabel();
        }

        private void SelectCreature(ARTerrariumCreature target)
        {
            if (selectedCreature != null && selectedCreature != target)
            {
                selectedCreature.SetSelected(false);
            }

            selectedCreature = target;
            if (selectedCreature != null)
            {
                selectedCreature.SetSelected(true);
            }
        }

        private void PruneCreatures()
        {
            for (int i = spawnedCreatures.Count - 1; i >= 0; i--)
            {
                if (spawnedCreatures[i] == null)
                {
                    spawnedCreatures.RemoveAt(i);
                }
            }

            if (selectedCreature == null)
            {
                selectedCreature = spawnedCreatures.Count > 0 ? spawnedCreatures[spawnedCreatures.Count - 1] : null;
                if (selectedCreature != null)
                {
                    selectedCreature.SetSelected(true);
                }
            }
        }

        private void PruneOrbs()
        {
            for (int i = spawnedOrbs.Count - 1; i >= 0; i--)
            {
                if (spawnedOrbs[i] == null)
                {
                    spawnedOrbs.RemoveAt(i);
                }
            }
        }

        private void SpawnBurst(Vector3 pos, Color color, int particleCount = 12, float sizeScale = 0.24f, float speedScale = 0.32f)
        {
            if (burstPrefab == null)
            {
                return;
            }

            ParticleSystem ps = Instantiate(burstPrefab, pos, Quaternion.identity);
            ParticleSystem.MainModule main = ps.main;
            main.startColor = color;
            main.startSizeMultiplier *= sizeScale;
            main.startSpeedMultiplier *= speedScale;
            main.startLifetimeMultiplier *= 0.45f;

            ParticleSystem.EmissionModule emission = ps.emission;
            if (emission.burstCount > 0)
            {
                emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)particleCount));
            }

            ps.Play();
            Destroy(ps.gameObject, 1.2f);
        }

        private void ShowToast(string message)
        {
            toastMessage = message;
            toastUntil = Time.unscaledTime + 2.2f;
            ForceTelemetryRefresh();
        }

        private void ForceTelemetryRefresh()
        {
            nextTelemetryTime = 0f;
            lastTelemetryMain = null;
            lastTelemetrySub = null;
            UpdateTelemetry();
        }

        private bool IsOverUI(Vector2 screenPos)
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                return false;
            }

            pointerData ??= new PointerEventData(es);
            pointerData.position = screenPos;
            uiHits.Clear();
            es.RaycastAll(pointerData, uiHits);
            return uiHits.Count > 0;
        }

        private void UpdateTelemetry()
        {
            if (telemetryMainText == null || telemetrySubText == null)
            {
                return;
            }

            string mainText;
            Color mainColor;

            if (Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toastMessage))
            {
                mainText = toastMessage;
                mainColor = new Color(1f, 0.88f, 0.45f, 1f);
            }
            else if (ARSession.notTrackingReason != NotTrackingReason.None)
            {
                mainText = TrackingHintForReason(ARSession.notTrackingReason);
                mainColor = new Color(1f, 0.82f, 0.48f, 1f);
            }
            else if (isSurfaceLocked)
            {
                bool anchorHealthy = lockedAnchor != null && lockedAnchor.trackingState == TrackingState.Tracking;
                if (!anchorHealthy)
                {
                    mainText = "Восстановление привязки поверхности...";
                    mainColor = new Color(1f, 0.82f, 0.48f, 1f);
                }
                else if (spawnedCreatures.Count > 0)
                {
                    mainText = "Поверхность зафиксирована - тап: перенести | 2 пальца: масштаб и поворот";
                    mainColor = new Color(0.88f, 0.92f, 1f, 1f);
                }
                else
                {
                    mainText = "Поверхность зафиксирована - ставь духов или тапай по сетке";
                    mainColor = new Color(0.75f, 0.96f, 1f, 1f);
                }
            }
            else if (hasReticleHit)
            {
                mainText = "Наведи на пол или стену и нажми [Зафиксировать]";
                mainColor = Color.white;
            }
            else
            {
                mainText = "Медленно поводи телефоном для поиска пола или стены";
                mainColor = Color.white;
            }

            if (mainText != lastTelemetryMain)
            {
                lastTelemetryMain = mainText;
                telemetryMainText.text = mainText;
            }

            telemetryMainText.color = mainColor;

            float tiltDeg = 0f;
            bool anyClose = false;
            if (selectedCreature != null)
            {
                tiltDeg = selectedCreature.LastTiltDegrees;
                anyClose = selectedCreature.IsCameraClose;
            }
            else if (arCamera != null)
            {
                float dot = Mathf.Clamp(Vector3.Dot(arCamera.transform.right, Vector3.up), -1f, 1f);
                tiltDeg = Mathf.Asin(dot) * Mathf.Rad2Deg;
            }

            string closeTag = anyClose ? "  [близко]" : string.Empty;
            string lightTag = AREnvironmentLight.Active != null
                ? (AREnvironmentLight.Active.IsDark ? "  [сумрак]" : (AREnvironmentLight.Active.IsBright ? "  [свет]" : string.Empty))
                : string.Empty;

            string subText;
            if (isSurfaceLocked)
            {
                string surfType = lockedIsVertical ? "Стена (зафикс.)" : "Пол (зафикс.)";
                subText = $"Режим: {surfType}  Духи: {spawnedCreatures.Count}  Наклон: {Mathf.RoundToInt(tiltDeg)} град{closeTag}{lightTag}";
            }
            else
            {
                int hCount = 0;
                int vCount = 0;
                if (planeManager != null)
                {
                    foreach (ARPlane plane in planeManager.trackables)
                    {
                        if (plane == null || plane.subsumedBy != null || plane.trackingState == TrackingState.None)
                        {
                            continue;
                        }

                        if (IsPlaneVertical(plane))
                        {
                            vCount++;
                        }
                        else
                        {
                            hCount++;
                        }
                    }
                }

                subText = $"Поиск: Пол {hCount}  Стены {vCount}  Точки {lastFeaturePointCount}  Наклон: {Mathf.RoundToInt(tiltDeg)} град{lightTag}";
            }

            if (subText != lastTelemetrySub)
            {
                lastTelemetrySub = subText;
                telemetrySubText.text = subText;
            }
        }

        private static string TrackingHintForReason(NotTrackingReason reason)
        {
            switch (reason)
            {
                case NotTrackingReason.Initializing:
                    return "Инициализация AR-трекинга...";
                case NotTrackingReason.InsufficientLight:
                    return "Слишком темно для сканирования стен и пола";
                case NotTrackingReason.InsufficientFeatures:
                    return "Мало деталей - наведи на край стены, пол или предмет";
                case NotTrackingReason.ExcessiveMotion:
                    return "Двигай телефон плавнее вбок";
                case NotTrackingReason.Relocalizing:
                    return "Восстановление трекинга, верни камеру чуть назад";
                case NotTrackingReason.CameraUnavailable:
                    return "Камера занята другим приложением";
                default:
                    return "Поводи телефоном для поиска поверхностей";
            }
        }

        private void UpdateSpeciesLabel()
        {
            if (speciesText == null)
            {
                return;
            }

            if (catalog.Count == 0)
            {
                speciesText.text = "Дух (резерв)";
                return;
            }

            CreatureData data = catalog[selectedSpeciesIndex];
            speciesText.text = $"{data.DisplayName} ({selectedSpeciesIndex + 1}/{catalog.Count})";
        }

        private void UpdateButtonsState()
        {
            if (primaryActionButton != null)
            {
                primaryActionButton.interactable = isSurfaceLocked
                    ? hasReticleHit && lockedAnchor != null
                    : hasReticleHit && !anchorOpInFlight;
            }

            if (primaryActionText != null)
            {
                string desired = isSurfaceLocked ? "+ Поставить" : "Зафиксировать";
                if (primaryActionText.text != desired)
                {
                    primaryActionText.text = desired;
                }
            }

            if (dropOrbButton != null)
            {
                dropOrbButton.interactable = isSurfaceLocked && lockedAnchor != null && hasReticleHit;
            }

            if (removeButton != null)
            {
                removeButton.interactable = isSurfaceLocked && selectedCreature != null;
            }

            if (surfaceToggleText != null)
            {
                string desired = isSurfaceLocked ? "Сменить" : "Сброс AR";
                if (surfaceToggleText.text != desired)
                {
                    surfaceToggleText.text = desired;
                }
            }

            if (clearButton != null)
            {
                clearButton.interactable = spawnedCreatures.Count > 0 || spawnedOrbs.Count > 0;
            }
        }

        private void BuildHud()
        {
            if (hudParent == null)
            {
                SafeAreaFitter fitter = FindAnyObjectByType<SafeAreaFitter>();
                hudParent = fitter != null ? fitter.transform as RectTransform : null;
            }

            if (hudParent == null)
            {
                return;
            }

            hudRoot = new GameObject("TerrariumHUD", typeof(RectTransform));
            hudRoot.transform.SetParent(hudParent, false);
            var rootRect = (RectTransform)hudRoot.transform;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            BuildTelemetryBanner(rootRect);
            BuildBottomDock(rootRect);
            UpdateSpeciesLabel();
            UpdateButtonsState();
        }

        private void BuildTelemetryBanner(RectTransform parent)
        {
            var banner = new GameObject("TelemetryBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            banner.transform.SetParent(parent, false);
            var rect = (RectTransform)banner.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(24f, -278f);
            rect.offsetMax = new Vector2(-24f, -156f);

            Image bg = banner.GetComponent<Image>();
            bg.sprite = badgeSprite;
            bg.type = badgeSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color(0.06f, 0.05f, 0.14f, 0.84f);
            bg.raycastTarget = false;

            telemetryMainText = CreateText("MainHint", rect, 28f, TextAlignmentOptions.Midline, Color.white);
            telemetryMainText.enableAutoSizing = true;
            telemetryMainText.fontSizeMin = 20f;
            telemetryMainText.fontSizeMax = 28f;
            RectTransform mainRect = telemetryMainText.rectTransform;
            mainRect.anchorMin = new Vector2(0f, 0.48f);
            mainRect.anchorMax = new Vector2(1f, 1f);
            mainRect.offsetMin = new Vector2(18f, 0f);
            mainRect.offsetMax = new Vector2(-18f, -6f);

            telemetrySubText = CreateText("SubTelemetry", rect, 25f, TextAlignmentOptions.Midline, new Color(0.76f, 0.80f, 0.95f, 1f));
            telemetrySubText.enableAutoSizing = true;
            telemetrySubText.fontSizeMin = 18f;
            telemetrySubText.fontSizeMax = 25f;
            RectTransform subRect = telemetrySubText.rectTransform;
            subRect.anchorMin = new Vector2(0f, 0f);
            subRect.anchorMax = new Vector2(1f, 0.5f);
            subRect.offsetMin = new Vector2(18f, 6f);
            subRect.offsetMax = new Vector2(-18f, 0f);
        }

        private void BuildBottomDock(RectTransform parent)
        {
            var dock = new GameObject("BottomDock", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dock.transform.SetParent(parent, false);
            var dockRect = (RectTransform)dock.transform;
            dockRect.anchorMin = new Vector2(0f, 0f);
            dockRect.anchorMax = new Vector2(1f, 0f);
            dockRect.pivot = new Vector2(0.5f, 0f);
            dockRect.offsetMin = new Vector2(20f, 20f);
            dockRect.offsetMax = new Vector2(-20f, 272f);

            Image dockBg = dock.GetComponent<Image>();
            dockBg.sprite = panelSprite;
            dockBg.type = panelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            dockBg.color = new Color(0.08f, 0.06f, 0.16f, 0.90f);
            dockBg.raycastTarget = true;

            RectTransform row1 = CreateRow("RowSpecies", dockRect, 174f, 238f);
            CreateDockButton("PrevSpecies", row1, 0f, 0f, 0.18f, 1f, "<", false, () => CycleSpecies(-1));
            speciesText = CreateText("SpeciesLabel", row1, 28f, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.50f, 1f));
            RectTransform spRect = speciesText.rectTransform;
            spRect.anchorMin = new Vector2(0.19f, 0f);
            spRect.anchorMax = new Vector2(0.81f, 1f);
            spRect.offsetMin = new Vector2(6f, 0f);
            spRect.offsetMax = new Vector2(-6f, 0f);
            CreateDockButton("NextSpecies", row1, 0.82f, 0f, 1f, 1f, ">", false, () => CycleSpecies(1));

            RectTransform row2 = CreateRow("RowActions", dockRect, 94f, 162f);
            primaryActionButton = CreateDockButton("PlaceButton", row2, 0f, 0f, 0.35f, 1f, "Зафиксировать", true, OnPrimaryActionClicked);
            primaryActionText = primaryActionButton.GetComponentInChildren<TMP_Text>();
            dropOrbButton = CreateDockButton("DropOrbButton", row2, 0.37f, 0f, 0.72f, 1f, "Бросить шар", false, DropPhysicsOrb);
            removeButton = CreateDockButton("RemoveButton", row2, 0.74f, 0f, 1f, 1f, "Удалить", false, RemoveSelectedCreature);

            RectTransform row3 = CreateRow("RowScene", dockRect, 16f, 82f);
            Button gridBtn = CreateDockButton("GridButton", row3, 0f, 0f, 0.36f, 1f, "Сетка: ВКЛ", false, TogglePlaneGrid);
            gridButtonText = gridBtn.GetComponentInChildren<TMP_Text>();
            surfaceToggleButton = CreateDockButton("ResetARButton", row3, 0.38f, 0f, 0.68f, 1f, "Сброс AR", false, OnSurfaceToggleClicked);
            surfaceToggleText = surfaceToggleButton.GetComponentInChildren<TMP_Text>();
            clearButton = CreateDockButton("ClearButton", row3, 0.70f, 0f, 1f, 1f, "Очистить", false, () => ClearAll());
        }

        private static RectTransform CreateRow(string name, RectTransform parent, float bottom, float top)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.offsetMin = new Vector2(16f, bottom);
            rect.offsetMax = new Vector2(-16f, top);
            return rect;
        }

        private Button CreateDockButton(
            string name,
            RectTransform parent,
            float minX,
            float minY,
            float maxX,
            float maxY,
            string title,
            bool primary,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(ButtonPressAnimator));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(minX, minY);
            rect.anchorMax = new Vector2(maxX, maxY);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Sprite sprite = primary ? primaryButtonSprite : secondaryButtonSprite;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = Color.white;
            img.raycastTarget = true;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            TMP_Text label = CreateText("Label", rect, 24f, TextAlignmentOptions.Center, Color.white);
            label.enableAutoSizing = true;
            label.fontSizeMin = 16f;
            label.fontSizeMax = 26f;
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(10f, 4f);
            labelRect.offsetMax = new Vector2(-10f, -4f);
            label.text = title;

            return btn;
        }

        private static TMP_Text CreateText(string name, RectTransform parent, float size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.alignment = align;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }
    }
}
