using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// High-level facade for the icosahedron die. Orchestrates DieRollMotor, DieFaceTracker,
    /// and DieGroundDetector to provide smooth arcade rolling and Newtonian torque accumulation.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(DieFaceTracker))]
    [RequireComponent(typeof(DieGroundDetector))]
    [RequireComponent(typeof(DieRollMotor))]
    public class IcosahedronController : MonoBehaviour
    {
        [Header("Sub-Components")]
        [SerializeField] private Rigidbody _targetRigidbody;
        [SerializeField] private DieRollMotor _rollMotor;
        [SerializeField] private DieFaceTracker _faceTracker;
        [SerializeField] private DieGroundDetector _groundDetector;
        [SerializeField] private DieFaceHighlighter _faceHighlighter;

        [Header("Parabolic Toss Key Binding")]
        [SerializeField] private bool _enableKeyToss = true;
        [SerializeField] private Key _tossKey = Key.Space;
        [SerializeField] private Rigidbody _playerRigidbody;

        // Public properties delegating to components
        public Rigidbody TargetRigidbody => _targetRigidbody != null ? _targetRigidbody : (_rollMotor != null ? _rollMotor.TargetRigidbody : GetComponent<Rigidbody>());
        public DieRollMotor RollMotor => _rollMotor;
        public DieFaceTracker FaceTracker => _faceTracker;
        public DieGroundDetector GroundDetector => _groundDetector;

        public float LowestInteriorFloorY
        {
            get
            {
                float radius = _groundDetector != null ? _groundDetector.OuterFaceRadius : 6.424f;
                return transform.position.y - (radius - 0.5f);
            }
        }

        public Vector3 CurrentTravelVelocity => _rollMotor != null ? _rollMotor.CurrentTravelVelocity : Vector3.zero;
        public Vector3 CurrentRollAngularVelocity => _rollMotor != null ? _rollMotor.CurrentRollAngularVelocity : Vector3.zero;
        public float CurrentRollSpeed => _rollMotor != null ? _rollMotor.CurrentRollSpeed : 0f;
        public float CurrentRollEffort => _rollMotor != null ? _rollMotor.CurrentRollEffort : 0f;
        public float MaxTorqueRotationSpeed => _rollMotor != null ? _rollMotor.MaxTorqueRotationSpeed : 25.0f;

        public int CurrentBottomFaceNumber => _faceTracker != null ? _faceTracker.CurrentBottomFaceNumber : 1;
        public int CurrentTopFaceNumber => _faceTracker != null ? _faceTracker.CurrentTopFaceNumber : 20;
        public int TargetTopFaceNumber => _faceTracker != null ? _faceTracker.TargetTopFaceNumber : 20;
        public int TargetBottomFaceNumber => _faceTracker != null ? _faceTracker.TargetBottomFaceNumber : 1;
        public float CurrentTiltAngle => _faceTracker != null ? _faceTracker.CurrentTiltAngle : 0f;
        public bool IsRestingFlat => _faceTracker != null && _faceTracker.IsRestingFlat;
        public bool IsGroundedOnTable => _groundDetector != null && _groundDetector.IsGrounded;
        public bool IsActivelyRolling => _rollMotor != null && _rollMotor.IsActivelyRolling;
        public bool IsRolling => !IsRestingFlat || IsActivelyRolling || (CurrentRollSpeed > 0.15f) || (CurrentTravelVelocity.sqrMagnitude > 0.08f);
        public bool TossBlocked { get; set; }
        public DieFaceHighlighter FaceHighlighter => _faceHighlighter;
        public int CurrentOppositeFaceNumber => _faceHighlighter != null ? _faceHighlighter.CurrentOppositeFaceNumber : CurrentTopFaceNumber;

        /// <summary>
        /// Fired when the die settles flat onto a new face.
        /// </summary>
        public event Action<int> OnFaceLanded
        {
            add
            {
                if (_faceTracker == null) _faceTracker = GetComponent<DieFaceTracker>();
                if (_faceTracker != null) _faceTracker.OnFaceLanded += value;
            }
            remove
            {
                if (_faceTracker != null) _faceTracker.OnFaceLanded -= value;
            }
        }

        private void Awake()
        {
            EnsureSubComponents();

            if (_playerRigidbody == null)
            {
                PlayerController pc = FindFirstObjectByType<PlayerController>();
                if (pc != null)
                {
                    _playerRigidbody = pc.GetComponent<Rigidbody>();
                }
            }
        }

        private void OnValidate()
        {
            EnsureSubComponents();
        }

        private void EnsureSubComponents()
        {
            if (_targetRigidbody == null) _targetRigidbody = GetComponent<Rigidbody>();
            if (_faceTracker == null) _faceTracker = GetComponent<DieFaceTracker>() ?? gameObject.AddComponent<DieFaceTracker>();
            if (_groundDetector == null) _groundDetector = GetComponent<DieGroundDetector>() ?? gameObject.AddComponent<DieGroundDetector>();
            if (_rollMotor == null) _rollMotor = GetComponent<DieRollMotor>() ?? gameObject.AddComponent<DieRollMotor>();
            if (_faceHighlighter == null) _faceHighlighter = GetComponent<DieFaceHighlighter>() ?? gameObject.AddComponent<DieFaceHighlighter>();
        }

        private void Update()
        {
            HandleTossInput();
        }

        private void FixedUpdate()
        {
            if (_rollMotor != null)
            {
                _rollMotor.StepPhysics(Time.fixedDeltaTime);
            }
        }

        private void HandleTossInput()
        {
            if (!_enableKeyToss || TossBlocked || Time.timeScale <= 0f) return;

            bool pressed = false;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb[_tossKey].wasPressedThisFrame)
                {
                    pressed = true;
                }
            }
            else
            {
                try
                {
                    if (Input.GetKeyDown(KeyCode.Space))
                    {
                        pressed = true;
                    }
                }
                catch
                {
                    // Fallback in environments where legacy input is disabled
                }
            }

            if (pressed)
            {
                TossDie();
            }
        }

        /// <summary>
        /// Launches the die into a parabolic trajectory with initial torque (Power 1).
        /// </summary>
        [ContextMenu("Toss Die")]
        public void TossDie()
        {
            if (_rollMotor != null)
            {
                _rollMotor.Toss(_playerRigidbody);
            }
        }

        /// <summary>
        /// Launches the die with customized launch parameters.
        /// </summary>
        public void TossDie(Vector3 customDirection, float upwardSpeed, float forwardSpeed)
        {
            if (_rollMotor != null)
            {
                _rollMotor.Toss(_playerRigidbody, customDirection, upwardSpeed, forwardSpeed);
            }
        }

        /// <summary>
        /// Applies player continuous torque to the die (Power 2), accelerating or compensating existing spin.
        /// </summary>
        public void ApplyPlayerTorque(Vector3 worldRollAxis, float angularAcceleration, float effort, Vector3 movementDir)
        {
            if (_rollMotor != null)
            {
                _rollMotor.ApplyPlayerTorque(worldRollAxis, angularAcceleration, effort, movementDir);
            }
        }

        /// <summary>
        /// Backward-compatible alias for driving roll from player.
        /// </summary>
        public void DriveRollFromPlayer(Vector3 worldRollAxis, float targetAngularSpeed, float effort, Vector3 movementDir)
        {
            if (_rollMotor != null)
            {
                _rollMotor.ApplyPlayerTorque(worldRollAxis, targetAngularSpeed, effort, movementDir);
            }
        }

        /// <summary>
        /// Stops active player rolling drive, allowing tabletop settling to align the nearest face flat.
        /// </summary>
        public void StopRollFromPlayer()
        {
            if (_rollMotor != null)
            {
                _rollMotor.StopRoll();
            }
        }

        /// <summary>
        /// Resets the die to its spawn position and rotation, zeroing all motion.
        /// </summary>
        public void ResetToSpawn(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            if (_rollMotor != null)
            {
                _rollMotor.ResetMotor();
            }
            if (_faceTracker != null)
            {
                _faceTracker.InitializeFaceData();
                _faceTracker.SetRestingFlat(true);
            }
            if (TargetRigidbody != null)
            {
                TargetRigidbody.linearVelocity = Vector3.zero;
                TargetRigidbody.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// Applies an angular impulse kick when the player impacts an interior wall.
        /// </summary>
        public void ApplyWallImpactKick(Vector3 rollAxis, float angularImpulse)
        {
            if (_rollMotor != null)
            {
                _rollMotor.ApplyWallImpactKick(rollAxis, angularImpulse);
            }
        }
    }
}
