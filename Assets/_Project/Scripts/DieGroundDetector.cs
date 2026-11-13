using UnityEngine;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Detects tabletop/ground contact, ground normal, and vertical elevation of the icosahedron die.
    /// </summary>
    public class DieGroundDetector : MonoBehaviour
    {
        [Header("Ground Configuration")]
        [SerializeField] private float _tableFloorY = -8.6f;
        [SerializeField] private float _outerFaceRadius = 6.424f;
        [SerializeField] private float _groundTolerance = 0.18f;
        [SerializeField] private LayerMask _groundLayerMask = ~0;

        public bool IsGrounded { get; private set; } = true;
        public Vector3 GroundNormal { get; private set; } = Vector3.up;
        public float TableFloorY => _tableFloorY;
        public float OuterFaceRadius => _outerFaceRadius;
        public float TargetCenterY => _tableFloorY + _outerFaceRadius;
        public float DistanceToGround => Mathf.Max(0f, transform.position.y - TargetCenterY);

        private Rigidbody _rigidbody;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            EvaluateGroundedState();
        }

        /// <summary>
        /// Evaluates grounded state based on elevation and vertical velocity.
        /// </summary>
        public bool EvaluateGroundedState()
        {
            float currentY = transform.position.y;
            float targetY = TargetCenterY;

            bool isFallingOrSettled = true;
            if (_rigidbody != null)
            {
                isFallingOrSettled = _rigidbody.linearVelocity.y <= 0.15f;
            }

            bool atGroundLevel = currentY <= (targetY + _groundTolerance);
            IsGrounded = atGroundLevel && isFallingOrSettled;
            GroundNormal = Vector3.up;

            return IsGrounded;
        }

        /// <summary>
        /// Manually sets grounded state, e.g. from external collision or toss initiation.
        /// </summary>
        public void SetGrounded(bool grounded)
        {
            IsGrounded = grounded;
        }

        /// <summary>
        /// Computes the upward vertical correction velocity to keep the die resting cleanly on the table surface.
        /// </summary>
        public float ComputeSurfaceCorrectionVelocity(float currentLinearVelocityY, float dt)
        {
            float targetY = TargetCenterY;
            float currentY = transform.position.y;
            float heightDiff = targetY - currentY;
            float surfaceYVel = heightDiff * 14.0f;

            float yVel = Mathf.MoveTowards(currentLinearVelocityY, surfaceYVel, 60.0f * dt);
            if (currentY < targetY)
            {
                yVel = Mathf.Max(yVel, surfaceYVel);
            }
            return yVel;
        }
    }
}
