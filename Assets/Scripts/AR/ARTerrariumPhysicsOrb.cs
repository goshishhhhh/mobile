using System;
using Mothlight.Core;
using UnityEngine;

namespace Mothlight.AR
{
    public class ARTerrariumPhysicsOrb : MonoBehaviour
    {
        private Rigidbody rb;
        private float nextBounceFxTime;
        private float fallKillY = -8f;
        private int bounceCount;

        public event Action<Vector3> Bounced;

        public bool HasLanded { get; private set; }

        public void Initialize(Vector3 initialVelocity)
        {
            fallKillY = transform.position.y - 8f;

            SphereCollider col = GetComponent<SphereCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<SphereCollider>();
            }

            col.material = new PhysicsMaterial("TerrariumOrbPhysics")
            {
                bounciness = 0.46f,
                dynamicFriction = 0.6f,
                staticFriction = 0.7f,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };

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

        private void Update()
        {
            if (transform.position.y < fallKillY)
            {
                Destroy(gameObject);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < 0.35f)
            {
                HasLanded = true;
                return;
            }

            HasLanded = true;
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
