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

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color HorizontalGridColor = new(0.28f, 0.88f, 1.0f, 0.82f);
        private static readonly Color VerticalGridColor = new(1.0f, 0.76f, 0.20f, 0.84f);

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

        private readonly List<ARRaycastHit> rayHits = new();
        private readonly List<RaycastResult> uiHits = new();
        private readonly List<CreatureData> catalog = new();
        private readonly List<ARTerrariumCreature> spawnedCreatures = new();
        private readonly List<ARTerrariumPhysicsOrb> spawnedOrbs = new();

        private PointerEventData pointerData;
        private MaterialPropertyBlock planeColorBlock;

        private GameObject pointCloudObject;
        private ParticleSystem pointCloudParticles;
        private ParticleSystemRenderer pointCloudRenderer;
        private ParticleSystem.Particle[] cloudBuffer;
        private float nextCloudUpdateTime;
        private int lastFeaturePointCount;

        private GameObject reticleObject;
        private SpriteRenderer reticleRenderer;
        private bool hasReticleHit;
        private Pose lastReticlePose;
        private ARPlane lastReticlePlane;

        private TMP_Text telemetryMainText;
        private TMP_Text telemetrySubText;
        private TMP_Text speciesText;
        private TMP_Text gridButtonText;
        private Button removeButton;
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
            if (planeManager != null)
            {
                planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
            }

            EnhancedTouchSupport.Disable();
        }

        private void OnDestroy()
        {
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
        }

        private void Update()
        {
            EnsurePlaneDetectionMode();
            PruneOrbs();
            UpdatePointCloudVisual();
            UpdateReticle();
            HandleInput();
            UpdateTelemetry();
            UpdateButtonsState();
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
                scanUi.gameObject.SetActive(false);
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
        }

        private void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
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
        }

        private void ConfigurePlane(ARPlane plane)
        {
            bool inactive = plane.subsumedBy != null || plane.trackingState == TrackingState.None;

            MeshCollider meshCollider = plane.GetComponent<MeshCollider>();
            MeshRenderer meshRenderer = plane.GetComponent<MeshRenderer>();
            LineRenderer lineRenderer = plane.GetComponent<LineRenderer>();

            if (inactive)
            {
                if (meshRenderer != null)
                {
                    meshRenderer.forceRenderingOff = true;
                    meshRenderer.enabled = false;
                }

                if (lineRenderer != null)
                {
                    lineRenderer.forceRenderingOff = true;
                    lineRenderer.enabled = false;
                }

                if (meshCollider != null)
                {
                    meshCollider.enabled = false;
                }

                Transform oldSlab = plane.transform.Find(SlabChildName);
                if (oldSlab != null && oldSlab.TryGetComponent(out BoxCollider oldBox))
                {
                    oldBox.enabled = false;
                }

                return;
            }

            bool vertical = plane.alignment == PlaneAlignment.Vertical;
            Color tint = vertical ? VerticalGridColor : HorizontalGridColor;

            ARPlaneMeshVisualizer meshViz = plane.GetComponent<ARPlaneMeshVisualizer>();
            if (meshViz != null && !meshViz.enabled)
            {
                meshViz.enabled = true;
            }

            if (meshCollider != null)
            {
                meshCollider.enabled = true;
            }

            if (meshRenderer != null)
            {
                meshRenderer.enabled = true;
                meshRenderer.forceRenderingOff = !showPlanes;
                if (planeGridMaterial != null && meshRenderer.sharedMaterial != planeGridMaterial)
                {
                    meshRenderer.sharedMaterial = planeGridMaterial;
                }

                meshRenderer.GetPropertyBlock(planeColorBlock);
                planeColorBlock.SetColor(BaseColorId, tint);
                meshRenderer.SetPropertyBlock(planeColorBlock);
            }

            if (lineRenderer != null)
            {
                lineRenderer.enabled = true;
                lineRenderer.forceRenderingOff = !showPlanes;
                if (lineMaterial != null && lineRenderer.sharedMaterial != lineMaterial)
                {
                    lineRenderer.sharedMaterial = lineMaterial;
                }

                lineRenderer.widthMultiplier = 0.014f;
                Color edgeColor = new(tint.r, tint.g, tint.b, 0.95f);
                lineRenderer.startColor = edgeColor;
                lineRenderer.endColor = edgeColor;
            }

            UpdatePlanePhysicsSlab(plane);
        }

        private static void UpdatePlanePhysicsSlab(ARPlane plane)
        {
            Transform slab = plane.transform.Find(SlabChildName);
            BoxCollider box;
            if (slab == null)
            {
                var go = new GameObject(SlabChildName);
                go.transform.SetParent(plane.transform, false);
                box = go.AddComponent<BoxCollider>();
            }
            else
            {
                box = slab.GetComponent<BoxCollider>();
                if (box == null)
                {
                    box = slab.gameObject.AddComponent<BoxCollider>();
                }
            }

            box.enabled = true;
            Vector2 size = plane.size;
            Vector2 center = plane.centerInPlaneSpace;
            box.center = new Vector3(center.x, -0.04f, center.y);
            box.size = new Vector3(Mathf.Max(0.15f, size.x), 0.08f, Mathf.Max(0.15f, size.y));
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
            main.startSize = 0.022f;
            main.startColor = new Color(0.70f, 0.92f, 1f, 0.85f);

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

            if (pointCloudRenderer != null)
            {
                pointCloudRenderer.forceRenderingOff = !showPlanes;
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
                    cloudBuffer[written].startColor = new Color(0.65f, 0.90f, 1f, 0.85f);
                    cloudBuffer[written].startSize = 0.024f;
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
            reticleObject.transform.localScale = Vector3.one * 0.24f;
            reticleRenderer = reticleObject.AddComponent<SpriteRenderer>();
            reticleRenderer.sprite = reticleSprite;
            reticleRenderer.color = new Color(0.76f, 0.86f, 1f, 0.92f);
            reticleObject.SetActive(false);
        }

        private bool TryRaycastSurface(Vector2 screenPos, out Pose pose, out ARPlane plane)
        {
            pose = default;
            plane = null;

            if (raycastManager == null || !raycastManager.enabled || planeManager == null)
            {
                return false;
            }

            rayHits.Clear();
            bool hitAny = raycastManager.Raycast(screenPos, rayHits, TrackableType.PlaneWithinPolygon) && rayHits.Count > 0;
            if (!hitAny)
            {
                rayHits.Clear();
                hitAny = raycastManager.Raycast(screenPos, rayHits, TrackableType.PlaneWithinBounds) && rayHits.Count > 0;
            }

            if (!hitAny)
            {
                return false;
            }

            for (int i = 0; i < rayHits.Count; i++)
            {
                ARPlane candidate = planeManager.GetPlane(rayHits[i].trackableId);
                if (candidate == null || candidate.subsumedBy != null || candidate.trackingState == TrackingState.None)
                {
                    continue;
                }

                pose = rayHits[i].pose;
                plane = candidate;
                return true;
            }

            return false;
        }

        private void UpdateReticle()
        {
            Vector2 center = new(Screen.width * 0.5f, Screen.height * 0.5f);
            if (TryRaycastSurface(center, out Pose hitPose, out ARPlane hitPlane))
            {
                hasReticleHit = true;
                lastReticlePose = hitPose;
                lastReticlePlane = hitPlane;

                if (reticleObject != null)
                {
                    if (!reticleObject.activeSelf)
                    {
                        reticleObject.SetActive(true);
                    }

                    reticleObject.transform.SetPositionAndRotation(
                        lastReticlePose.position + lastReticlePose.up * 0.008f,
                        lastReticlePose.rotation * Quaternion.Euler(90f, 0f, 0f));

                    bool vertical = lastReticlePlane.alignment == PlaneAlignment.Vertical;
                    reticleRenderer.color = vertical
                        ? new Color(1f, 0.82f, 0.36f, 0.92f)
                        : new Color(0.68f, 0.88f, 1f, 0.92f);
                }
            }
            else
            {
                hasReticleHit = false;
                lastReticlePlane = null;
                if (reticleObject != null && reticleObject.activeSelf)
                {
                    reticleObject.SetActive(false);
                }
            }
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
                    selectedCreature.ApplyYawDelta(-deltaAng * 1.25f);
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

            if (!TryRaycastSurface(screenPos, out Pose hitPose, out ARPlane hitPlane))
            {
                return;
            }

            if (selectedCreature != null)
            {
                MoveCreatureToPlane(selectedCreature, hitPlane, hitPose);
            }
            else
            {
                PlaceCreatureOnPlane(hitPlane, hitPose);
            }
        }

        private void PlaceCurrentSpeciesAtReticle()
        {
            if (!hasReticleHit || lastReticlePlane == null)
            {
                ShowToast("Наведи прицел на сетку пола или стены");
                return;
            }

            PlaceCreatureOnPlane(lastReticlePlane, lastReticlePose);
        }

        private void PlaceCreatureOnPlane(ARPlane plane, Pose pose)
        {
            if (anchorManager == null || plane == null)
            {
                ShowToast("Анкор пока недоступен");
                return;
            }

            ARAnchor anchor = anchorManager.AttachAnchor(plane, pose);
            if (anchor == null)
            {
                ShowToast("Не удалось закрепить анкор");
                return;
            }

            CreatureData data = catalog.Count > 0 ? catalog[selectedSpeciesIndex] : null;
            GameObject prefab = data != null && data.ModelPrefab != null ? data.ModelPrefab : fallbackCreaturePrefab;
            if (prefab == null)
            {
                anchorManager.TryRemoveAnchor(anchor);
                ShowToast("Нет модели духа");
                return;
            }

            bool onVertical = plane.alignment == PlaneAlignment.Vertical;
            GameObject instance = Instantiate(prefab);
            ARTerrariumCreature creature = instance.AddComponent<ARTerrariumCreature>();
            Transform camTf = arCamera != null ? arCamera.transform : null;
            creature.Initialize(data, anchor, camTf, onVertical, reticleSprite);
            spawnedCreatures.Add(creature);
            SelectCreature(creature);

            SpawnBurst(pose.position + pose.up * 0.25f, new Color(0.75f, 0.85f, 1f));
            GameManager.Instance?.Audio?.PlayLanternLure();
            GameManager.Instance?.Settings?.Vibrate(HapticPattern.Success);

            string name = data != null ? data.DisplayName : "Дух";
            ShowToast(onVertical ? $"Закреплён на стене: {name}" : $"Закреплён на полу: {name}");
        }

        private void MoveCreatureToPlane(ARTerrariumCreature creature, ARPlane targetPlane, Pose pose)
        {
            if (creature == null || anchorManager == null || targetPlane == null)
            {
                return;
            }

            ARAnchor newAnchor = anchorManager.AttachAnchor(targetPlane, pose);
            if (newAnchor == null)
            {
                ShowToast("Не удалось перенести анкор");
                return;
            }

            ARAnchor oldAnchor = creature.Anchor;
            bool onVertical = targetPlane.alignment == PlaneAlignment.Vertical;
            creature.ReattachAnchor(newAnchor, onVertical);
            if (oldAnchor != null)
            {
                anchorManager.TryRemoveAnchor(oldAnchor);
            }

            SpawnBurst(pose.position + pose.up * 0.2f, new Color(1f, 0.84f, 0.4f));
            GameManager.Instance?.Audio?.PlayChainStep(1);
            GameManager.Instance?.Settings?.Vibrate(HapticPattern.Tick);
            ShowToast(onVertical ? "Перемещён на стену" : "Перемещён на пол");
        }

        private void DropPhysicsOrb()
        {
            Vector3 spawnPos;
            Vector3 initialVel;

            if (hasReticleHit)
            {
                spawnPos = lastReticlePose.position + Vector3.up * 0.72f;
                initialVel = Vector3.down * 0.4f;
            }
            else if (arCamera != null)
            {
                Transform camTf = arCamera.transform;
                spawnPos = camTf.position + camTf.forward * 0.85f + Vector3.up * 0.15f;
                initialVel = camTf.forward * 0.8f;
            }
            else
            {
                return;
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
            sphere.transform.localScale = Vector3.one * 0.09f;

            Renderer rend = sphere.GetComponent<Renderer>();
            if (rend != null && orbMaterial != null)
            {
                rend.sharedMaterial = orbMaterial;
            }

            ARTerrariumPhysicsOrb orb = sphere.AddComponent<ARTerrariumPhysicsOrb>();
            orb.Initialize(initialVel);
            orb.Bounced += pos => SpawnBurst(pos, new Color(1f, 0.85f, 0.45f));
            spawnedOrbs.Add(orb);

            GameManager.Instance?.Audio?.PlayRuneStart();
            ShowToast("Физический шар сброшен");
        }

        private void RemoveSelectedCreature()
        {
            if (selectedCreature == null)
            {
                return;
            }

            ARTerrariumCreature target = selectedCreature;
            spawnedCreatures.Remove(target);
            ARAnchor anchor = target.Anchor;
            Vector3 pos = target.transform.position + Vector3.up * 0.2f;

            Destroy(target.gameObject);
            if (anchor != null && anchorManager != null)
            {
                anchorManager.TryRemoveAnchor(anchor);
            }

            SpawnBurst(pos, new Color(1f, 0.55f, 0.35f));
            selectedCreature = spawnedCreatures.Count > 0 ? spawnedCreatures[spawnedCreatures.Count - 1] : null;
            if (selectedCreature != null)
            {
                selectedCreature.SetSelected(true);
            }

            GameManager.Instance?.Audio?.PlayCatchMiss();
            ShowToast("Дух удалён");
        }

        private void ClearAll()
        {
            for (int i = 0; i < spawnedCreatures.Count; i++)
            {
                ARTerrariumCreature c = spawnedCreatures[i];
                if (c == null)
                {
                    continue;
                }

                ARAnchor anchor = c.Anchor;
                Destroy(c.gameObject);
                if (anchor != null && anchorManager != null)
                {
                    anchorManager.TryRemoveAnchor(anchor);
                }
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
            ShowToast("Сцена очищена");
        }

        private void TogglePlaneGrid()
        {
            showPlanes = !showPlanes;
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

        private void SpawnBurst(Vector3 pos, Color color)
        {
            if (burstPrefab == null)
            {
                return;
            }

            ParticleSystem ps = Instantiate(burstPrefab, pos, Quaternion.identity);
            ParticleSystem.MainModule main = ps.main;
            main.startColor = color;
            ps.Play();
            Destroy(ps.gameObject, 2.5f);
        }

        private void ShowToast(string message)
        {
            toastMessage = message;
            toastUntil = Time.unscaledTime + 2.2f;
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

                    if (plane.alignment == PlaneAlignment.Vertical)
                    {
                        vCount++;
                    }
                    else
                    {
                        hCount++;
                    }
                }
            }

            if (Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toastMessage))
            {
                telemetryMainText.text = toastMessage;
                telemetryMainText.color = new Color(1f, 0.88f, 0.45f, 1f);
            }
            else if (ARSession.notTrackingReason != NotTrackingReason.None)
            {
                telemetryMainText.text = TrackingHintForReason(ARSession.notTrackingReason);
                telemetryMainText.color = new Color(1f, 0.82f, 0.48f, 1f);
            }
            else if (hCount + vCount == 0)
            {
                telemetryMainText.text = "Медленно проведи телефоном вбок по полу или стене";
                telemetryMainText.color = Color.white;
            }
            else if (spawnedCreatures.Count == 0)
            {
                telemetryMainText.text = "Нажми на сетку или [+ Поставить]";
                telemetryMainText.color = Color.white;
            }
            else
            {
                telemetryMainText.text = "Тап по сетке: перенести | 2 пальца: масштаб и поворот";
                telemetryMainText.color = new Color(0.88f, 0.92f, 1f, 1f);
            }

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

            telemetrySubText.text =
                $"Пол: {hCount}  Стены: {vCount}  Точки: {lastFeaturePointCount}  Анкоры: {spawnedCreatures.Count}  Наклон: {Mathf.RoundToInt(tiltDeg)} град{closeTag}{lightTag}";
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
            if (removeButton != null)
            {
                removeButton.interactable = selectedCreature != null;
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
            rect.offsetMin = new Vector2(24f, -264f);
            rect.offsetMax = new Vector2(-24f, -156f);

            Image bg = banner.GetComponent<Image>();
            bg.sprite = badgeSprite;
            bg.type = badgeSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color(0.06f, 0.05f, 0.14f, 0.84f);
            bg.raycastTarget = false;

            telemetryMainText = CreateText("MainHint", rect, 28f, TextAlignmentOptions.Midline, Color.white);
            RectTransform mainRect = telemetryMainText.rectTransform;
            mainRect.anchorMin = new Vector2(0f, 0.48f);
            mainRect.anchorMax = new Vector2(1f, 1f);
            mainRect.offsetMin = new Vector2(18f, 0f);
            mainRect.offsetMax = new Vector2(-18f, -6f);

            telemetrySubText = CreateText("SubTelemetry", rect, 22f, TextAlignmentOptions.Midline, new Color(0.76f, 0.80f, 0.95f, 1f));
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
            CreateDockButton("PlaceButton", row2, 0f, 0f, 0.35f, 1f, "+ Поставить", true, PlaceCurrentSpeciesAtReticle);
            CreateDockButton("DropOrbButton", row2, 0.37f, 0f, 0.72f, 1f, "Бросить шар", false, DropPhysicsOrb);
            removeButton = CreateDockButton("RemoveButton", row2, 0.74f, 0f, 1f, 1f, "Удалить", false, RemoveSelectedCreature);

            RectTransform row3 = CreateRow("RowScene", dockRect, 16f, 82f);
            Button gridBtn = CreateDockButton("GridButton", row3, 0f, 0f, 0.56f, 1f, "Сетка: ВКЛ", false, TogglePlaneGrid);
            gridButtonText = gridBtn.GetComponentInChildren<TMP_Text>();
            CreateDockButton("ClearButton", row3, 0.58f, 0f, 1f, 1f, "Очистить", false, ClearAll);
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
