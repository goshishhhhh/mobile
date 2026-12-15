using System;
using Mothlight.Core;
using UnityEngine;

namespace Mothlight.AR
{
    public class ARTerrariumPhysicsOrb : MonoBehaviour
    {
        private const float MaxLifetime = 12f;

        private Rigidbody rb;
        private PhysicsMaterial ownedMaterial;
        private Vector3 initialScale;
        private float spawnTime;
        private float nextBounceFxTime;
        private float fallKillY = -8f;
        private int bounceCount;
        private bool paused;
        private float pausedAt;

        public event Action<Vector3> Bounced;

        public bool HasLanded { get; private set; }

        public void Initialize(Vector3 initialVelocity, PhysicsMaterial sharedMaterial = null)
        {
            spawnTime = Time.unscaledTime;
            initialScale = transform.localScale;
            fallKillY = transform.position.y - 8f;

            SphereCollider col = GetComponent<SphereCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<SphereCollider>();
            }

            if (sharedMaterial != null)
            {
                col.material = sharedMaterial;
            }
            else
            {
                ownedMaterial = new PhysicsMaterial("TerrariumOrbPhysics")
                {
                    bounciness = 0.46f,
                    dynamicFriction = 0.6f,
                    staticFriction = 0.7f,
                    bounceCombine = PhysicsMaterialCombine.Maximum
                };
                col.material = ownedMaterial;
            }

            rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }

            rb.mass = 0.45f;
            rb.linearDamping = 0.25f;
            rb.angularDamping = 0.5f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = initialVelocity;
        }

        public void SetPaused(bool value)
        {
            if (rb == null || paused == value)
            {
                return;
            }

            paused = value;
            if (paused)
            {
                pausedAt = Time.unscaledTime;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
            else
            {
                spawnTime += Time.unscaledTime - pausedAt;
                rb.isKinematic = false;
            }
        }

        private void OnDestroy()
        {
            if (ownedMaterial != null)
            {
                Destroy(ownedMaterial);
                ownedMaterial = null;
            }
        }

        private void Update()
        {
            if (paused)
            {
                return;
            }

            if (transform.position.y < fallKillY)
            {
                Destroy(gameObject);
                return;
            }

            float age = Time.unscaledTime - spawnTime;
            if (age >= MaxLifetime)
            {
                Destroy(gameObject);
            }
            else if (age > MaxLifetime - 0.4f)
            {
                float t = Mathf.Clamp01((MaxLifetime - age) / 0.4f);
                transform.localScale = initialScale * t;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            HasLanded = true;
            if (collision.relativeVelocity.magnitude < 0.65f || bounceCount >= 2)
            {
                return;
            }

            if (Time.unscaledTime < nextBounceFxTime)
            {
                return;
            }

            nextBounceFxTime = Time.unscaledTime + 0.18f;
            bounceCount++;

            GameManager game = GameManager.Instance;
            game?.Audio?.PlayRiftTap(Mathf.Min(bounceCount, 3), 3);
            game?.Settings?.Vibrate(HapticPattern.Tick);
            Bounced?.Invoke(transform.position);
        }
    }
}
