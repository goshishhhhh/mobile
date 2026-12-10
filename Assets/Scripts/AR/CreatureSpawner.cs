using System;
using Mothlight.Core;
using Mothlight.Data;
using Mothlight.UI;
using UnityEngine;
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
        [SerializeField] private ParticleSystem burstPrefab;
        [SerializeField] private Color catchBurstColor = new(1f, 0.82f, 0.35f);
        [SerializeField] private Color explodeBurstColor = new(1f, 0.4f, 0.1f);
        [SerializeField] private float burstHeight = 0.4f;
        [SerializeField] private float burstLifetime = 3f;

        [Header("Размещение перед камерой")]
        [SerializeField] private ARSummonRift summonRift;
        [SerializeField] private Transform floorReticle;
        [SerializeField] private float spawnDistance = 1.15f;
        [SerializeField] private float spawnVerticalOffset = -0.08f;
        [SerializeField] private float spawnDelay = 0.25f;

        private float scanElapsed;
        private bool hasSpawned;

        public event Action<GameObject> CreatureSpawned;

#pragma warning disable CS0067
        public event Action<string> TapRejected;
#pragma warning restore CS0067

        public GameObject SpawnedCreature { get; private set; }

        public Transform CameraTransform => cameraTransform;

        public ARSummonRift SummonRift => summonRift;

        public bool TapPlacementEnabled => false;

        public bool FallbackAvailable => false;

        private void Awake()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsTerrariumMode)
            {
                enabled = false;
                return;
            }

            if (planeManager != null)
            {
                planeManager.requestedDetectionMode = PlaneDetectionMode.None;
                planeManager.enabled = false;
            }

            if (raycastManager != null)
            {
                raycastManager.enabled = false;
            }

            if (anchorManager != null)
            {
                anchorManager.enabled = false;
            }

            if (floorReticle != null)
            {
                floorReticle.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            if (summonRift == null)
            {
                summonRift = FindAnyObjectByType<ARSummonRift>(FindObjectsInactive.Include);
            }

            if (summonRift != null)
            {
                summonRift.gameObject.SetActive(true);
                summonRift.Show(ResolveRiftCount(), ResolveLightRequirement(), SpawnInFrontOfCamera);
            }
        }

        public void Despawn(bool flyAway, bool explode = false)
        {
            if (SpawnedCreature == null)
            {
                return;
            }

            GameObject creature = SpawnedCreature;
            SpawnedCreature = null;

            if (burstPrefab != null && (explode || !flyAway))
            {
                PlayBurst(creature.transform.position + Vector3.up * burstHeight, explode ? explodeBurstColor : catchBurstColor);
            }

            if (creature.TryGetComponent(out CreatureView view))
            {
                if (explode)
                {
                    view.Explode(() => Destroy(creature));
                }
                else
                {
                    view.Vanish(flyAway, () => Destroy(creature));
                }
            }
            else
            {
                Destroy(creature);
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

        private void Update()
        {
            if (hasSpawned || summonRift != null)
            {
                return;
            }

            scanElapsed += Time.unscaledDeltaTime;
            if (scanElapsed >= spawnDelay)
            {
                SpawnInFrontOfCamera();
            }
        }

        public void SpawnInFrontOfCamera()
        {
            if (hasSpawned || cameraTransform == null)
            {
                return;
            }

            GameObject prefab = ResolvePrefab();
            if (prefab == null)
            {
                Debug.LogError("[CreatureSpawner] Нет префаба существа: ни в CreatureData, ни fallbackPrefab.");
                enabled = false;
                return;
            }

            Vector3 localPos = new Vector3(0f, spawnVerticalOffset, spawnDistance);
            SpawnedCreature = Instantiate(prefab, cameraTransform);
            SpawnedCreature.transform.SetLocalPositionAndRotation(localPos, Quaternion.Euler(0f, 180f, 0f));
            hasSpawned = true;

            if (floorReticle != null)
            {
                floorReticle.gameObject.SetActive(false);
            }

            if (SpawnedCreature.TryGetComponent(out CreatureView view))
            {
                view.SetLookTarget(cameraTransform);
            }

            CreatureSpawned?.Invoke(SpawnedCreature);
        }

        private GameObject ResolvePrefab()
        {
            CreatureData creature = encounter != null ? encounter.Creature : null;
            return creature != null && creature.ModelPrefab != null ? creature.ModelPrefab : fallbackPrefab;
        }

        private int ResolveRiftCount()
        {
            CreatureData creature = encounter != null ? encounter.Creature : null;
            if (creature == null)
            {
                return 1;
            }

            switch (creature.Rarity)
            {
                case Rarity.Uncommon:
                    return 2;
                case Rarity.Rare:
                case Rarity.Legendary:
                    return 3;
                default:
                    return 1;
            }
        }

        private RiftLightRequirement ResolveLightRequirement()
        {
            CreatureData creature = encounter != null ? encounter.Creature : null;
            if (creature == null)
            {
                return RiftLightRequirement.Dark;
            }

            bool hasDay = (creature.ActiveTimes & ActiveTime.Day) != 0;
            bool hasNight = (creature.ActiveTimes & (ActiveTime.Night | ActiveTime.DeepNight)) != 0;
            return hasDay && !hasNight ? RiftLightRequirement.Bright : RiftLightRequirement.Dark;
        }
    }
}
