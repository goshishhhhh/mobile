using Mothlight.Data;
using Mothlight.UI;
using UnityEngine;

namespace Mothlight.AR
{
    public class ARTerrariumCreature : MonoBehaviour
    {
        private const float FullCircle = Mathf.PI * 2f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Transform camTransform;
        private Transform visual;
        private GameObject shadow;
        private GameObject selectionRing;
        private MeshRenderer[] meshRenderers;
        private Color[] baseColors;
        private Color[] baseEmissions;
        private MaterialPropertyBlock propertyBlock;

        private Vector3 prefabBaseScale = Vector3.one;
        private Vector3 visualBaseLocalPos;
        private float spawnTime;
        private float tapPulseUntil;
        private float currentTiltRoll;
        private bool hasManualRotation;
        private float bobPhase;
        private float lastGlowBoost = -1f;
        private float lastTapProgress = -1f;
        private Vector3 anchorLocalOffset;
        private Transform surfaceRoot;

        public CreatureData Data { get; private set; }
        public bool IsOnVerticalSurface { get; private set; }
        public float UserScale { get; private set; } = 1f;
        public float UserYaw { get; private set; }
        public float LastTiltDegrees { get; private set; }
        public bool IsCameraClose { get; private set; }
        public bool IsSelected { get; private set; }

        public void Initialize(
            CreatureData data,
            Transform root,
            Transform cameraTransform,
            bool onVertical,
            Sprite ringSprite,
            Vector3 localOffset = default)
        {
            Data = data;
            surfaceRoot = root;
            camTransform = cameraTransform;
            IsOnVerticalSurface = onVertical;
            anchorLocalOffset = localOffset;
            prefabBaseScale = transform.localScale;
            spawnTime = Time.unscaledTime;
            bobPhase = Random.value * FullCircle;

            if (TryGetComponent(out CreatureView catchView))
            {
                catchView.enabled = false;
            }

            foreach (MonoBehaviour mb in GetComponents<MonoBehaviour>())
            {
                if (mb != this && mb.GetType().Namespace != null && mb.GetType().Namespace.Contains("Catch"))
                {
                    mb.enabled = false;
                }
            }

            meshRenderers = GetComponentsInChildren<MeshRenderer>();
            baseColors = new Color[meshRenderers.Length];
            baseEmissions = new Color[meshRenderers.Length];
            propertyBlock = new MaterialPropertyBlock();

            for (int i = 0; i < meshRenderers.Length; i++)
            {
                Material mat = meshRenderers[i].sharedMaterial;
                baseColors[i] = mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
                baseEmissions[i] = mat != null && mat.HasProperty(EmissionColorId) ? mat.GetColor(EmissionColorId) : Color.black;
            }

            Transform visualChild = transform.Find("Visual");
            visual = visualChild != null ? visualChild : transform;
            visualBaseLocalPos = visual.localPosition;

            Transform shadowChild = transform.Find("Shadow");
            shadow = shadowChild != null ? shadowChild.gameObject : null;
            if (shadow != null)
            {
                shadow.SetActive(!onVertical);
            }

            if (GetComponent<Collider>() == null)
            {
                SphereCollider col = gameObject.AddComponent<SphereCollider>();
                col.radius = 0.25f;
                col.center = new Vector3(0f, 0.22f, 0f);
            }

            BuildSelectionRing(ringSprite);
            AttachToAnchorTransform();
        }

        public void MoveOnLockedSurface(Vector3 localOffset, bool onVertical)
        {
            if (IsOnVerticalSurface != onVertical || onVertical)
            {
                UserYaw = 0f;
                hasManualRotation = false;
            }

            IsOnVerticalSurface = onVertical;
            anchorLocalOffset = localOffset;
            spawnTime = Time.unscaledTime;
            if (shadow != null)
            {
                shadow.SetActive(!onVertical);
            }

            transform.localPosition = anchorLocalOffset;
            UpdateFacingRotation(instant: true);
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            if (selectionRing != null)
            {
                selectionRing.SetActive(selected);
            }
        }

        public void ApplyScaleMultiplier(float multiplier)
        {
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier))
            {
                return;
            }

            UserScale = Mathf.Clamp(UserScale * multiplier, 0.45f, 2.4f);
        }

        public void ApplyYawDelta(float deltaDegrees)
        {
            if (float.IsNaN(deltaDegrees) || float.IsInfinity(deltaDegrees))
            {
                return;
            }

            if (!hasManualRotation && !IsOnVerticalSurface)
            {
                UserYaw = transform.localEulerAngles.y;
            }

            hasManualRotation = true;
            UserYaw += deltaDegrees;
        }

        public void TriggerTapReaction()
        {
            tapPulseUntil = Time.unscaledTime + 0.45f;
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float spawnProgress = Mathf.Clamp01((t - spawnTime) / 0.45f);
            float popScale = Ease.OutBack(spawnProgress, 1.8f);

            float tapProgress = Mathf.Clamp01((tapPulseUntil - t) / 0.45f);
            float tapBump = Mathf.Sin(tapProgress * Mathf.PI) * 0.22f;

            if (camTransform != null)
            {
                float dist = Vector3.Distance(camTransform.position, transform.position);
                IsCameraClose = dist < 0.72f;

                float tiltDot = Mathf.Clamp(Vector3.Dot(camTransform.right, Vector3.up), -1f, 1f);
                LastTiltDegrees = Mathf.Asin(tiltDot) * Mathf.Rad2Deg;
            }
            else
            {
                IsCameraClose = false;
                LastTiltDegrees = 0f;
            }

            float targetRoll = Mathf.Clamp(-LastTiltDegrees * 0.65f, -28f, 28f);
            currentTiltRoll = Mathf.Lerp(currentTiltRoll, targetRoll, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));

            transform.localScale = prefabBaseScale * (UserScale * popScale * (1f + tapBump));
            UpdateFacingRotation();

            if (visual != null && visual != transform)
            {
                float speed = IsCameraClose ? 3.8f : 2.2f;
                float bob = Mathf.Sin(t * speed + bobPhase) * (IsCameraClose ? 0.045f : 0.03f);
                float swayX = Mathf.Sin(currentTiltRoll * Mathf.Deg2Rad) * -0.04f;
                visual.localPosition = visualBaseLocalPos + new Vector3(swayX, bob, 0f);
                visual.localRotation = Quaternion.Euler(0f, 0f, currentTiltRoll);
            }

            UpdateVisualTint(tapProgress);

            if (selectionRing != null && IsSelected)
            {
                float ringPulse = 0.17f + 0.015f * Mathf.Sin(t * 3.8f);
                selectionRing.transform.localScale = new Vector3(ringPulse, ringPulse, ringPulse);
            }
        }

        private void AttachToAnchorTransform()
        {
            if (surfaceRoot != null)
            {
                transform.SetParent(surfaceRoot, false);
                transform.SetLocalPositionAndRotation(anchorLocalOffset, Quaternion.identity);
            }

            UpdateFacingRotation(instant: true);
        }

        private void UpdateFacingRotation(bool instant = false)
        {
            Quaternion desired;
            if (IsOnVerticalSurface && surfaceRoot != null)
            {
                Vector3 outward = surfaceRoot.up;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.0001f)
                {
                    outward = camTransform != null ? (camTransform.position - transform.position) : Vector3.forward;
                    outward.y = 0f;
                }

                desired = outward.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(outward.normalized, Vector3.up) * Quaternion.Euler(0f, UserYaw, 0f)
                    : Quaternion.Euler(0f, UserYaw, 0f);
            }
            else if (!hasManualRotation && camTransform != null)
            {
                Vector3 toCam = camTransform.position - transform.position;
                toCam.y = 0f;
                desired = toCam.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(toCam.normalized, Vector3.up)
                    : Quaternion.identity;
            }
            else
            {
                desired = Quaternion.Euler(0f, UserYaw, 0f);
            }

            if (instant)
            {
                transform.rotation = desired;
            }
            else
            {
                float sharp = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation, desired, sharp);
            }
        }

        private void UpdateVisualTint(float tapProgress)
        {
            if (meshRenderers == null || meshRenderers.Length == 0)
            {
                return;
            }

            bool isDark = AREnvironmentLight.Active != null && AREnvironmentLight.Active.IsDark;
            float envBoost = isDark ? 0.35f : 0f;
            float closeBoost = IsCameraClose ? 0.25f : 0f;
            float glowBoost = tapProgress * 0.85f + envBoost + closeBoost;

            if (Mathf.Abs(glowBoost - lastGlowBoost) < 0.01f && Mathf.Abs(tapProgress - lastTapProgress) < 0.01f)
            {
                return;
            }

            lastGlowBoost = glowBoost;
            lastTapProgress = tapProgress;

            if (glowBoost <= 0.001f)
            {
                for (int i = 0; i < meshRenderers.Length; i++)
                {
                    meshRenderers[i].SetPropertyBlock(null);
                }

                return;
            }

            Color highlight = tapProgress > 0.01f
                ? new Color(1f, 0.88f, 0.45f, 1f)
                : new Color(0.75f, 0.82f, 1f, 1f);

            for (int i = 0; i < meshRenderers.Length; i++)
            {
                meshRenderers[i].GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, Color.Lerp(baseColors[i], highlight, Mathf.Clamp01(tapProgress * 0.45f)));
                propertyBlock.SetColor(EmissionColorId, baseEmissions[i] + highlight * glowBoost);
                meshRenderers[i].SetPropertyBlock(propertyBlock);
            }
        }

        private void BuildSelectionRing(Sprite ringSprite)
        {
            if (ringSprite == null)
            {
                return;
            }

            selectionRing = new GameObject("SelectionRing");
            selectionRing.transform.SetParent(transform, false);
            selectionRing.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            selectionRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            selectionRing.transform.localScale = Vector3.one * 0.18f;

            SpriteRenderer sr = selectionRing.AddComponent<SpriteRenderer>();
            sr.sprite = ringSprite;
            sr.color = new Color(1f, 0.88f, 0.45f, 0.50f);
            selectionRing.SetActive(false);
        }
    }
}
