using System;
using System.Collections.Generic;
using Mothlight.Data;
using Mothlight.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Mothlight.AR
{
    public class CreatureSpawner : MonoBehaviour
    {
        [Header("AR")]
        [SerializeField] private ARRaycastManager raycastManager;
        [SerializeField] private ARPlaneManager planeManager;
        [SerializeField] private ARAnchorManager anchorManager;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Camera arCamera;

        [Header("Существо")]
        [SerializeField] private EncounterProvider encounter;
        [SerializeField] private GameObject fallbackPrefab;

        [Header("Эффекты")]
        [Tooltip("Вспышка частиц при поимке и взрыве.")]
        [SerializeField] private ParticleSystem burstPrefab;
        [SerializeField] private Color catchBurstColor = new(1f, 0.82f, 0.35f);
        [SerializeField] private Color explodeBurstColor = new(1f, 0.4f, 0.1f);
        [Tooltip("На какой высоте над полом вспыхивают частицы, метры.")]
        [SerializeField] private float burstHeight = 0.4f;
        [SerializeField] private float burstLifetime = 3f;

        [Header("Размещение")]
        [SerializeField] private float minDistance = 0.75f;
        [SerializeField] private float maxDistance = 2.4f;
        [SerializeField] private float searchHalfAngle = 35f;
        [SerializeField] private int angleSamples = 5;
        [SerializeField] private int distanceSamples = 3;
        [SerializeField] private float retryInterval = 0.25f;
        [SerializeField] private Transform floorReticle;

        [Header("Проверка пола")]
        [SerializeField] private float minPlaneSide = 0.35f;
        [SerializeField] private float planeStableSeconds = 0.35f;
        [SerializeField] private float minCameraHeight = 0.40f;
        [SerializeField] private float maxCameraHeight = 2.2f;
        [SerializeField] private float floorTolerance = 0.16f;
        [Range(0.5f, 1f)]
        [SerializeField] private float minUpDot = 0.85f;
        [SerializeField] private Vector2 viewportMargin = new(0.08f, 0.12f);

        [Header("Ручная постановка и фолбэк")]
        [SerializeField] private float tapPlacementDelay = 3.5f;
        [SerializeField] private float fallbackDelay = 5f;
        [SerializeField] private float lowLightFallbackDelay = 2f;
        [SerializeField] private float fallbackDistance = 1.45f;
        [SerializeField] private float fallbackDrop = 0.25f;
        [SerializeField] private float maxTapDistance = 3.5f;
        [Range(0.5f, 1f)]
        [SerializeField] private float minUpDotForPoints = 0.75f;

        private readonly List<ARRaycastHit> hits = new();
        private readonly Dictionary<TrackableId, float> planeFirstSeen = new();
        private float nextAttemptTime;
        private float goodTrackingTime;
        private float scanElapsed;
        private float lowLightElapsed;
        private bool hasSpawned;
        private bool hasFloor;
        private float floorY;

        public event Action<GameObject> CreatureSpawned;

        public event Action<string> TapRejected;

        public GameObject SpawnedCreature { get; private set; }

        public Transform CameraTransform => cameraTransform;

        public bool TapPlacementEnabled { get; private set; }

        public bool FallbackAvailable { get; private set; }

        public void Despawn(bool flyAway, bool explode = false)
        {
            if (SpawnedCreature == null)
            {
                return;
            }

            GameObject creature = SpawnedCreature;
            SpawnedCreature = null;

            Transform parent = creature.transform.parent;
            GameObject root = parent != null && parent.TryGetComponent(out ARAnchor _) ? parent.gameObject : creature;

            if (burstPrefab != null && (explode || !flyAway))
            {
                PlayBurst(creature.transform.position + Vector3.up * burstHeight, explode ? explodeBurstColor : catchBurstColor);
            }

            if (creature.TryGetComponent(out CreatureView view))
            {
                if (explode)
                {
                    view.Explode(() => Destroy(root));
                }
                else
                {
                    view.Vanish(flyAway, () => Destroy(root));
                }
            }
            else
            {
                Destroy(root);
            }
        }

        private void PlayBurst(Vector3 position, Color color)
        {
            ParticleSystem burst = Instantiate(burstPrefab, position, Quaternion.identity);
            ParticleSystem.MainModule main = burst.main;
            main.startColor = color;
            burst.Play();
            Destroy(burst.gameObject, burstLifetime);
        }

        private void OnEnable()
        {
            planeManager.trackablesChanged.AddListener(OnPlanesChanged);
        }

        private void OnDisable()
        {
            planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
        }

        private static void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            foreach (ARPlane plane in args.added)
            {
                foreach (Renderer planeRenderer in plane.GetComponentsInChildren<Renderer>(true))
                {
                    planeRenderer.enabled = false;
                }
            }
        }

        private void Update()
        {
            if (hasSpawned)
            {
                return;
            }

            scanElapsed += Time.unscaledDeltaTime;
            bool lowLightOrBlank = ARSession.notTrackingReason == NotTrackingReason.InsufficientLight
                                   || ARSession.notTrackingReason == NotTrackingReason.InsufficientFeatures;
            lowLightElapsed = lowLightOrBlank ? lowLightElapsed + Time.unscaledDeltaTime : 0f;
            FallbackAvailable = scanElapsed >= fallbackDelay || lowLightElapsed >= lowLightFallbackDelay;

            bool tracking = ARSession.state == ARSessionState.SessionTracking
                            && ARSession.notTrackingReason == NotTrackingReason.None;
            goodTrackingTime = tracking ? goodTrackingTime + Time.unscaledDeltaTime : 0f;
            TapPlacementEnabled = goodTrackingTime >= tapPlacementDelay;

            if (!tracking)
            {
                if (floorReticle != null && floorReticle.gameObject.activeSelf)
                {
                    floorReticle.gameObject.SetActive(false);
                }
                return;
            }

            UpdateFloorReticle();

            if (TapPlacementEnabled)
            {
                HandleTap();
                if (hasSpawned)
                {
                    return;
                }
            }

            if (planeManager.trackables.count == 0 || Time.time < nextAttemptTime)
            {
                return;
            }

            nextAttemptTime = Time.time + retryInterval;
            UpdateFloor();

            if (hasFloor && TryFindSpawnPose(out Pose pose, out ARPlane plane))
            {
                Spawn(pose, plane);
            }
        }

        public void SpawnInFrontOfCamera()
        {
            if (hasSpawned || cameraTransform == null)
            {
                return;
            }

            Vector3 forward = cameraTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < Mathf.Epsilon)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            Vector3 pos = cameraTransform.position + forward * fallbackDistance;
            pos.y = hasFloor ? floorY : cameraTransform.position.y - fallbackDrop;
            Spawn(new Pose(pos, FacingCamera(pos)), null);
        }

        private void UpdateFloorReticle()
        {
            if (floorReticle == null)
            {
                return;
            }

            Vector2 center = new(Screen.width * 0.5f, Screen.height * 0.5f);
            const TrackableType types = TrackableType.PlaneWithinPolygon | TrackableType.PlaneEstimated;
            if (raycastManager.Raycast(center, hits, types))
            {
                foreach (ARRaycastHit hit in hits)
                {
                    if (Vector3.Dot(hit.pose.up, Vector3.up) >= minUpDot)
                    {
                        floorReticle.position = hit.pose.position + Vector3.up * 0.006f;
                        floorReticle.rotation = Quaternion.Euler(90f, cameraTransform != null ? cameraTransform.eulerAngles.y : 0f, 0f);
                        if (!floorReticle.gameObject.activeSelf)
                        {
                            floorReticle.gameObject.SetActive(true);
                        }
                        return;
                    }
                }
            }

            if (floorReticle.gameObject.activeSelf)
            {
                floorReticle.gameObject.SetActive(false);
            }
        }

        private void UpdateFloor()
        {
            hasFloor = false;
            floorY = float.MaxValue;
            float now = Time.time;
            foreach (ARPlane plane in planeManager.trackables)
            {
                if (!planeFirstSeen.TryGetValue(plane.trackableId, out float seen))
                {
                    planeFirstSeen[plane.trackableId] = now;
                    continue;
                }

                if (!IsReliablePlane(plane) || now - seen < planeStableSeconds)
                {
                    continue;
                }

                float height = cameraTransform.position.y - plane.center.y;
                if (height < minCameraHeight || height > maxCameraHeight)
                {
                    continue;
                }

                floorY = Mathf.Min(floorY, plane.center.y);
                hasFloor = true;
            }
        }

        private bool IsReliablePlane(ARPlane plane)
        {
            if (plane.trackingState != TrackingState.Tracking || plane.alignment != PlaneAlignment.HorizontalUp)
            {
                return false;
            }

            Vector2 size = plane.size;
            return Mathf.Min(size.x, size.y) >= minPlaneSide;
        }

        private bool TryFindSpawnPose(out Pose pose, out ARPlane plane)
        {
            Vector3 forward = cameraTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < Mathf.Epsilon)
            {
                forward = cameraTransform.up;
                forward.y = 0f;
            }

            forward.Normalize();

            for (int a = 0; a < angleSamples; a++)
            {
                float angle = GetFanAngle(a);
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * forward;

                for (int d = 0; d < distanceSamples; d++)
                {
                    float distance = Mathf.Lerp(minDistance, maxDistance, SampleFraction(d, distanceSamples));
                    Vector3 origin = cameraTransform.position + direction * distance;

                    if (TryHitFloor(new Ray(origin, Vector3.down), out pose, out plane))
                    {
                        return true;
                    }
                }
            }

            pose = default;
            plane = null;
            return false;
        }

        private bool TryHitFloor(Ray ray, out Pose pose, out ARPlane plane)
        {
            if (raycastManager.Raycast(ray, hits, TrackableType.PlaneWithinPolygon))
            {
                foreach (ARRaycastHit hit in hits)
                {
                    if (hit.trackable is ARPlane hitPlane && IsReliablePlane(hitPlane) && IsFloorPoint(hit.pose, true, minUpDot))
                    {
                        pose = new Pose(hit.pose.position, FacingCamera(hit.pose.position));
                        plane = hitPlane;
                        return true;
                    }
                }
            }

            pose = default;
            plane = null;
            return false;
        }

        private bool IsFloorPoint(Pose point, bool requireOnScreen, float minUp)
        {
            if (Vector3.Dot(point.up, Vector3.up) < minUp)
            {
                return false;
            }

            float height = cameraTransform.position.y - point.position.y;
            if (height < minCameraHeight || height > maxCameraHeight)
            {
                return false;
            }

            if (hasFloor && point.position.y > floorY + floorTolerance)
            {
                return false;
            }

            if (!requireOnScreen || arCamera == null)
            {
                return true;
            }

            Vector3 viewport = arCamera.WorldToViewportPoint(point.position);
            return viewport.z > 0.3f
                   && viewport.x > viewportMargin.x && viewport.x < 1f - viewportMargin.x
                   && viewport.y > viewportMargin.y && viewport.y < 1f - viewportMargin.y;
        }

        private void HandleTap()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame)
            {
                return;
            }

            Vector2 screenPoint = pointer.position.ReadValue();
            if (PointerOverUi.IsOverUi(screenPoint))
            {
                return;
            }

            const TrackableType types = TrackableType.PlaneWithinPolygon | TrackableType.PlaneEstimated | TrackableType.FeaturePoint;
            bool hitAnything = raycastManager.Raycast(screenPoint, hits, types);
            Debug.Log($"[AR] касание {screenPoint}: попаданий {hits.Count}");
            if (!hitAnything)
            {
                TapRejected?.Invoke("Здесь ничего не видно. Коснитесь пола, на котором видны детали");
                return;
            }

            foreach (ARRaycastHit hit in hits)
            {
                Vector3 flat = hit.pose.position - cameraTransform.position;
                flat.y = 0f;
                if (flat.magnitude > maxTapDistance)
                {
                    continue;
                }

                float minUp = hit.trackable is ARPlane ? minUpDot : minUpDotForPoints;
                if (!IsFloorPoint(hit.pose, false, minUp))
                {
                    continue;
                }

                Spawn(new Pose(hit.pose.position, FacingCamera(hit.pose.position)), hit.trackable as ARPlane);
                return;
            }

            TapRejected?.Invoke("Это не пол. Коснитесь горизонтальной поверхности внизу, не дальше трёх метров");
        }

        private float GetFanAngle(int index)
        {
            if (angleSamples <= 1 || index == 0)
            {
                return 0f;
            }

            int pairs = angleSamples / 2;
            int ring = (index + 1) / 2;
            float sign = index % 2 == 1 ? 1f : -1f;
            return sign * searchHalfAngle * ring / Mathf.Max(1, pairs);
        }

        private static float SampleFraction(int index, int count)
        {
            return count <= 1 ? 0.5f : (float)index / (count - 1);
        }

        private Quaternion FacingCamera(Vector3 position)
        {
            Vector3 toCamera = cameraTransform.position - position;
            toCamera.y = 0f;
            return toCamera.sqrMagnitude < Mathf.Epsilon
                ? Quaternion.identity
                : Quaternion.LookRotation(toCamera, Vector3.up);
        }

        private void Spawn(Pose pose, ARPlane plane)
        {
            GameObject prefab = ResolvePrefab();
            if (prefab == null)
            {
                Debug.LogError("[CreatureSpawner] Нет префаба существа: ни в CreatureData, ни fallbackPrefab.");
                enabled = false;
                return;
            }

            ARAnchor anchor = plane != null ? anchorManager.AttachAnchor(plane, pose) : null;
            if (anchor != null)
            {
                SpawnedCreature = Instantiate(prefab, anchor.transform);
                SpawnedCreature.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            else
            {
                SpawnedCreature = Instantiate(prefab, pose.position, pose.rotation);
                _ = AttachAnchorLater(SpawnedCreature, pose);
            }

            hasSpawned = true;
            TapPlacementEnabled = false;
            FallbackAvailable = false;
            if (floorReticle != null)
            {
                floorReticle.gameObject.SetActive(false);
            }
            if (planeManager != null)
            {
                planeManager.requestedDetectionMode = PlaneDetectionMode.None;
            }

            if (SpawnedCreature.TryGetComponent(out CreatureView view))
            {
                view.SetLookTarget(cameraTransform);
            }

            CreatureSpawned?.Invoke(SpawnedCreature);
        }

        private async Awaitable AttachAnchorLater(GameObject creature, Pose pose)
        {
            Result<ARAnchor> result = await anchorManager.TryAddAnchorAsync(pose);
            if (!result.status.IsSuccess() || creature == null)
            {
                return;
            }

            creature.transform.SetParent(result.value.transform, true);
        }

        private GameObject ResolvePrefab()
        {
            CreatureData creature = encounter != null ? encounter.Creature : null;
            return creature != null && creature.ModelPrefab != null ? creature.ModelPrefab : fallbackPrefab;
        }
    }
}
