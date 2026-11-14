using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using VContainer;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// High-level facade for the interior character controller. Orchestrates DieInputReader,
    /// InteriorPlayerMotor, and DiePlayerCoordinator to bridge player actions with die dynamics.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(InteriorPlayerMotor))]
    [RequireComponent(typeof(DieInputReader))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Locomotion & Camera")]
        [SerializeField] private Transform _cameraTransform;

        [Header("Die Interaction Settings")]
        [SerializeField] private float _minRollSlopeAngle = 12.0f;
        [SerializeField] private float _maxRollSlopeAngle = 38.0f;
        [SerializeField] private float _heightTorqueMultiplier = 0.45f;
        [SerializeField] private float _rollResponsiveness = 1.2f;
        [SerializeField] private float _wallPushBoost = 0.8f;
        [SerializeField] private Rigidbody _icosahedronRigidbody;

        [Header("Sub-Components")]
        [SerializeField] private InteriorPlayerMotor _motor;
        [SerializeField] private DieInputReader _inputReader;

        public InteriorPlayerMotor Motor => _motor;
        public DieInputReader InputReader => _inputReader;
        public Rigidbody IcosahedronRigidbody => _icosahedronRigidbody;

        private IcosahedronController _icoController;
        private DiePlayerCoordinator _coordinator;
        private Vector3 _desiredDirection = Vector3.zero;

        [Inject]
        public void Construct(IcosahedronController icosahedronController)
        {
            _icoController = icosahedronController;
            if (_icosahedronRigidbody == null && _icoController != null)
            {
                _icosahedronRigidbody = _icoController.TargetRigidbody ?? _icoController.GetComponent<Rigidbody>();
            }

            if (_motor != null && _icoController != null)
            {
                _motor.BindIcosahedron(_icoController, _icosahedronRigidbody);
            }
        }

        private void Awake()
        {
            EnsureComponents();

            if (_icoController == null)
            {
                if (_icosahedronRigidbody != null)
                {
                    _icoController = _icosahedronRigidbody.GetComponent<IcosahedronController>();
                }
                else
                {
                    _icoController = FindFirstObjectByType<IcosahedronController>();
                    if (_icoController != null)
                    {
                        _icosahedronRigidbody = _icoController.TargetRigidbody ?? _icoController.GetComponent<Rigidbody>();
                    }
                }
            }

            if (_motor != null && _icoController != null)
            {
                _motor.BindIcosahedron(_icoController, _icosahedronRigidbody);
            }

            if (_cameraTransform == null && Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            _coordinator = new DiePlayerCoordinator(
                _minRollSlopeAngle,
                _maxRollSlopeAngle,
                _heightTorqueMultiplier,
                _rollResponsiveness,
                _wallPushBoost
            );
        }

        private void OnValidate()
        {
            EnsureComponents();
        }

        private void EnsureComponents()
        {
            if (_motor == null) _motor = GetComponent<InteriorPlayerMotor>() ?? gameObject.AddComponent<InteriorPlayerMotor>();
            if (_inputReader == null) _inputReader = GetComponent<DieInputReader>() ?? gameObject.AddComponent<DieInputReader>();
        }

        private void FixedUpdate()
        {
            if (_motor == null || _inputReader == null) return;

            float dt = Time.fixedDeltaTime;
            Vector2 moveInput = _inputReader.MoveInput;
            _desiredDirection = _inputReader.GetCameraRelativeDirection(_cameraTransform);

            _motor.StepLocomotion(moveInput, _desiredDirection, dt);

            if (_coordinator != null && _icoController != null)
            {
                _coordinator.UpdateDieDrive(_icoController, _motor, moveInput, _desiredDirection, transform);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_motor != null)
            {
                _motor.ProcessCollision(collision);
                _motor.CheckWallImpactKick(collision, _desiredDirection, _inputReader != null ? _inputReader.MoveInput : Vector2.zero);
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            if (_motor != null)
            {
                _motor.ProcessCollision(collision);

                if (_inputReader != null && _inputReader.HasMoveInput && _desiredDirection.sqrMagnitude > 0.01f)
                {
                    int contactCount = collision.contactCount;
                    for (int i = 0; i < contactCount; i++)
                    {
                        ContactPoint contact = collision.GetContact(i);
                        // Only register wall push for steep surfaces (steeper than walkable slopes)
                        if (contact.normal.y < 0.50f)
                        {
                            float pushDot = Vector3.Dot(_desiredDirection, -contact.normal);
                            if (pushDot > 0.10f)
                            {
                                _motor.RegisterWallPush(_desiredDirection, pushDot);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Resets the player to initial spawn position and zeroes velocity.
        /// </summary>
        public void ResetToSpawn(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            if (TryGetComponent<Rigidbody>(out var rb))
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            if (_motor != null)
            {
                _motor.ResetState();
            }
        }
    }
}
