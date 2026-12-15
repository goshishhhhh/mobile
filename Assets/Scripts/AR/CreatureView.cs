using System;
using System.Collections;
using Mothlight.UI;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mothlight.AR
{
    public class CreatureView : MonoBehaviour
    {
        private const float FullCircle = Mathf.PI * 2f;
        private const string VisualName = "Visual";
        private const string ShadowName = "Shadow";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Появление")]
        [SerializeField] private float spawnDuration = 0.75f;
        [Tooltip("С какой глубины (под полом) дух всплывает, метры.")]
        [SerializeField] private float spawnRise = 0.3f;

        [Header("Поворот к игроку")]
        [SerializeField] private Transform lookTarget;
        [Tooltip("Чем больше, тем быстрее существо доворачивается к камере.")]
        [SerializeField] private float turnSharpness = 6f;
        [SerializeField] private float cameraTiltPitch = 12f;

        [Header("Покачивание")]
        [SerializeField] private float bobAmplitude = 0.04f;
        [Tooltip("Колебаний в секунду.")]
        [SerializeField] private float bobFrequency = 0.6f;
        [Tooltip("Амплитуда наклона вбок, градусы.")]
        [SerializeField] private float swayDegrees = 4f;
        [SerializeField] private float swayFrequency = 0.45f;

        [Header("Прятки")]
        [SerializeField] private float hideSpeed = 4f;
        [Tooltip("Масштаб в спрятанном состоянии.")]
        [SerializeField] private float hiddenScale = 0.15f;
        [Tooltip("Насколько дух уходит вниз, когда прячется, метры.")]
        [SerializeField] private float hiddenDepth = 0.3f;

        [Header("Перемещение и исчезновение")]
        [SerializeField] private float glideDuration = 0.6f;
        [SerializeField] private float vanishDuration = 0.6f;
        [Tooltip("Скорость подъёма при побеге, м/с.")]
        [SerializeField] private float flyAwaySpeed = 1.5f;
        [Tooltip("Во сколько раз дух раздувается перед взрывом.")]
        [SerializeField] private float explodeSwell = 1.8f;
        [Tooltip("Сила свечения подсветки относительно базового цвета.")]
        [SerializeField] private float tintEmission = 2f;

        private Renderer[] renderers;
        private Color[] baseColors;
        private Color[] baseEmissions;
        private MaterialPropertyBlock propertyBlock;
        private Transform visual;
        private GameObject shadow;

        private Vector3 baseLocalPosition;
        private Vector3 visualBasePosition;
        private Vector3 baseScale;
        private Quaternion faceRotation;
        private Vector3 smoothedWorldAnchor;
        private bool hasSmoothedWorld;
        private float bobPhase;
        private float swayPhase;
        private float spawnTime;
        private float hiddenAmount;
        private float hiddenTarget;
        private float effectScale = 1f;
        private bool isVanishing;
        private bool started;
        private Coroutine glideRoutine;

        public bool IsHidden => hiddenTarget > 0.5f;

        public Vector3 BaseLocalPosition => started ? baseLocalPosition : transform.localPosition;

        private void Awake()
        {
            renderers = GetComponentsInChildren<MeshRenderer>();
            baseColors = new Color[renderers.Length];
            baseEmissions = new Color[renderers.Length];
            propertyBlock = new MaterialPropertyBlock();

            for (int i = 0; i < renderers.Length; i++)
            {
                Material material = renderers[i].sharedMaterial;
                baseColors[i] = material != null && material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
                baseEmissions[i] = material != null && material.HasProperty(EmissionColorId) ? material.GetColor(EmissionColorId) : Color.black;
            }

            Transform visualChild = transform.Find(VisualName);
            visual = visualChild != null ? visualChild : transform;
            Transform shadowChild = transform.Find(ShadowName);
            shadow = shadowChild != null ? shadowChild.gameObject : null;
            if (shadow != null)
            {
                shadow.SetActive(false);
            }
        }

        private void Start()
        {
            baseLocalPosition = transform.localPosition;
            baseScale = transform.localScale;
            visualBasePosition = visual.localPosition;
            faceRotation = transform.rotation;
            bobPhase = Random.value * FullCircle;
            swayPhase = Random.value * FullCircle;
            spawnTime = Time.time;
            started = true;

            if (lookTarget == null && Camera.main != null)
            {
                lookTarget = Camera.main.transform;
            }

            transform.localScale = Vector3.zero;
        }

        public void SetLookTarget(Transform target)
        {
            lookTarget = target;
        }

        public void SetHidden(bool hidden)
        {
            hiddenTarget = hidden ? 1f : 0f;
        }

        public void SetTint(Color color, float strength)
        {
            strength = Mathf.Clamp01(strength);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, Color.Lerp(baseColors[i], color, strength));
                propertyBlock.SetColor(EmissionColorId, Color.Lerp(baseEmissions[i], color * tintEmission, strength));
                renderers[i].SetPropertyBlock(propertyBlock);
            }
        }

        public void ClearTint()
        {
            foreach (Renderer target in renderers)
            {
                target.SetPropertyBlock(null);
            }
        }

        public void GlideTo(Vector3 localPosition)
        {
            if (glideRoutine != null)
            {
                StopCoroutine(glideRoutine);
            }

            glideRoutine = StartCoroutine(GlideRoutine(localPosition));
        }

        public void Vanish(bool flyAway, Action onComplete)
        {
            if (isVanishing)
            {
                return;
            }

            if (glideRoutine != null)
            {
                StopCoroutine(glideRoutine);
                glideRoutine = null;
            }

            isVanishing = true;
            if (shadow != null)
            {
                shadow.SetActive(false);
            }

            StartCoroutine(VanishRoutine(flyAway, onComplete));
        }

        public void Explode(Action onComplete)
        {
            if (isVanishing)
            {
                return;
            }

            if (glideRoutine != null)
            {
                StopCoroutine(glideRoutine);
                glideRoutine = null;
            }

            isVanishing = true;
            if (shadow != null)
            {
                shadow.SetActive(false);
            }

            StartCoroutine(ExplodeRoutine(onComplete));
        }

        private void LateUpdate()
        {
            if (!started)
            {
                return;
            }

            float spawn = Mathf.Clamp01((Time.time - spawnTime) / spawnDuration);
            float spawnScale = Ease.OutBack(spawn, 1.9f);
            float spawnOffset = -(1f - Ease.OutCubic(spawn)) * spawnRise;

            hiddenAmount = Mathf.MoveTowards(hiddenAmount, hiddenTarget, hideSpeed * Time.deltaTime);

            float bob = Mathf.Sin(Time.time * bobFrequency * FullCircle + bobPhase) * bobAmplitude;
            bool attachedToCamera = lookTarget != null && transform.parent == lookTarget;

            visual.localPosition = visualBasePosition + Vector3.up * (bob - hiddenAmount * hiddenDepth + spawnOffset);
            transform.localScale = baseScale * (Mathf.Lerp(1f, hiddenScale, hiddenAmount) * effectScale * spawnScale);

            if (attachedToCamera)
            {
                float roll = Mathf.Sin(Time.time * swayFrequency * FullCircle + swayPhase) * swayDegrees;
                transform.localPosition = baseLocalPosition;
                transform.localRotation = Quaternion.Euler(cameraTiltPitch, 180f, roll);
                return;
            }

            Vector3 desiredWorld = transform.parent != null
                ? transform.parent.TransformPoint(baseLocalPosition)
                : baseLocalPosition;
            if (!hasSmoothedWorld)
            {
                smoothedWorldAnchor = desiredWorld;
                hasSmoothedWorld = true;
            }
            else
            {
                smoothedWorldAnchor = Vector3.Lerp(smoothedWorldAnchor, desiredWorld, 1f - Mathf.Exp(-14f * Time.deltaTime));
                Vector3 lag = desiredWorld - smoothedWorldAnchor;
                const float maxLagDistance = 0.20f;
                if (lag.sqrMagnitude > maxLagDistance * maxLagDistance)
                {
                    smoothedWorldAnchor = desiredWorld - lag.normalized * maxLagDistance;
                }
            }

            transform.position = smoothedWorldAnchor;
            FaceTarget();
        }

        private void FaceTarget()
        {
            if (lookTarget != null)
            {
                Vector3 toTarget = lookTarget.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > Mathf.Epsilon)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(toTarget, Vector3.up);
                    // Экспоненциальное сглаживание не зависит от FPS
                    float t = 1f - Mathf.Exp(-turnSharpness * Time.deltaTime);
                    faceRotation = Quaternion.Slerp(faceRotation, targetRotation, t);
                }
            }

            float roll = Mathf.Sin(Time.time * swayFrequency * FullCircle + swayPhase) * swayDegrees;
            transform.rotation = faceRotation * Quaternion.Euler(0f, 0f, roll);
        }

        private IEnumerator GlideRoutine(Vector3 target)
        {
            Vector3 start = baseLocalPosition;
            for (float elapsed = 0f; elapsed < glideDuration; elapsed += Time.deltaTime)
            {
                baseLocalPosition = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / glideDuration));
                yield return null;
            }

            baseLocalPosition = target;
            glideRoutine = null;
        }

        private IEnumerator VanishRoutine(bool flyAway, Action onComplete)
        {
            for (float elapsed = 0f; elapsed < vanishDuration; elapsed += Time.deltaTime)
            {
                effectScale = 1f - Ease.InCubic(elapsed / vanishDuration);
                if (flyAway)
                {
                    baseLocalPosition += Vector3.up * (flyAwaySpeed * Time.deltaTime);
                }

                yield return null;
            }

            effectScale = 0f;
            onComplete?.Invoke();
        }

        private IEnumerator ExplodeRoutine(Action onComplete)
        {
            float half = vanishDuration * 0.5f;
            for (float elapsed = 0f; elapsed < half; elapsed += Time.deltaTime)
            {
                effectScale = Mathf.Lerp(1f, explodeSwell, Ease.OutCubic(elapsed / half));
                yield return null;
            }

            for (float elapsed = 0f; elapsed < half; elapsed += Time.deltaTime)
            {
                effectScale = Mathf.Lerp(explodeSwell, 0f, Ease.InCubic(elapsed / half));
                yield return null;
            }

            effectScale = 0f;
            onComplete?.Invoke();
        }
    }
}
