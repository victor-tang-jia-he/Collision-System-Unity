using System.Collections.Generic;
using UnityEngine;

namespace KawaiiCollider
{
    public class KawaiiRigidbody : MonoBehaviour
    {
        [Header("Parameter")]
        public bool isKinematic = false;
        public bool UseGravity = true;

        public float Gravity = 9.81f;

        Vector3 Velocity;

        public List<ColliderBase> attachedCollider { get; private set; } = new();

        // Cache
        PhysicsManager physicsManager;

        private void Start()
        {
            if (physicsManager = CoreSystem.Instance.GetService<PhysicsManager>())
            {

            }
        }

        public void AddCollider(ColliderBase collider)
        {
            attachedCollider.Add(collider);
        }
    }
}
