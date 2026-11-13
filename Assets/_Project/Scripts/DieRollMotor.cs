using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Executes physical locomotion for the icosahedron die on both ground (rolling & settling)
    /// and mid-air (aerial pitch, roll, and steering agility).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DieRollMotor : MonoBehaviour
    {
        [Header("Ground Roll Dynamics")]
        [SerializeField] private float _rollAcceleration = 20.0f;
        [SerializeField] private float _reverseBrakeDeceleration = 30.0f;
        [SerializeField] private float _steeringTurnRate = 200.0f;
        [SerializeField] private float _coastFriction = 3.5f;
        [SerializeField] private float _maxRollSpeed = 3.5f;
        [SerializeField] private float _travelSpeedMultiplier = 1.0f;

        [Header("Airborne Rotation Agility")]
        [Tooltip("Angular acceleration applied to steer the die's rotation mid-air.")]
        [SerializeField] private float _airAngularAcceleration = 18.0f;

        [Tooltip("Max angular speed reachable by player steering mid-air.")]
        [SerializeField] private float _maxAirRollSpeed = 5.0f;

        [Tooltip("Steering turn rate in degrees per second for airborne rotation.")]
        [SerializeField] private float _airSteeringTurnRate = 180.0f;

        [Tooltip("Air angular drag when player is not actively steering mid-air.")]
        [SerializeField] private float _airAngularDamping = 0.8f;

        [Header("Tabletop Settling")]
        [SerializeField] private bool _enableTableRestingStability = true;
        [SerializeField] private float _settleStiffness = 14.0f;
        [SerializeField] private float _settleDamping = 7.5f;

        [Header("Parabolic Toss / Launch")]
        [SerializeField] private float _tossUpwardSpeed = 18.0f;
        [SerializeField] private float _tossForwardSpeed = 8.0f;
        [SerializeField] private Vector3 _tossDirection = Vector3.forward;
        [SerializeField] private bool _useCurrentTravelDirection = true;
        [Range(0f, 180f)]
        [SerializeField] private float _tossHorizontalDeviationAngle = 30.0f;
        [Range(0f, 0.5f)]
        [SerializeField] private float _tossSpeedRandomVariation = 0.15f;
        [SerializeField] private float _minTossTorqueSpeed = 8.0f;
        [SerializeField] private float _maxTossTorqueSpeed = 18.0f;

        public Rigidbody TargetRigidbody => _rigidbody;
        public Vector3 CurrentTravelVelocity { get; private set; } = Vector3.zero;
        public Vector3 CurrentRollAngularVelocity => _currentRollAngularVel;
        public float CurrentRollSpeed => _currentRollAngularVel.magnitude;
        public bool IsActivelyRolling => _isPlayerRolling && _playerRollSpeed > 0.01f;
        public float CurrentRollEffort { get; private set; } = 0f;

        private Rigidbody _rigidbody;
        private DieGroundDetector _groundDetector;
        private DieFaceTracker _faceTracker;

        private Vector3 _currentRollAngularVel = Vector3.zero;
        private bool _isPlayerRolling;
        private Vector3 _playerRollAxis = Vector3.zero;
        private float _playerRollSpeed;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _groundDetector = GetComponent<DieGroundDetector>();
            _faceTracker = GetComponent<DieFaceTracker>();
            ConfigureRigidbody();
        }

        private void ConfigureRigidbody()
        {
            if (_rigidbody == null) return;

            if (_rigidbody.mass < 1000f)
            {
                _rigidbody.mass = 50000f;
            }

            _rigidbody.centerOfMass = Vector3.zero;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rigidbody.solverIterations = 16;
            _rigidbody.solverVelocityIterations = 8;
            _rigidbody.maxDepenetrationVelocity = 8.0f;
        }

        /// <summary>
        /// Commands the die to roll or steer along a given world roll axis.
        /// Works seamlessly both when grounded and when airborne!
        /// </summary>
        public void DriveRoll(Vector3 worldRollAxis, float targetAngularSpeed, float effort, Vector3 movementDir)
        {
            if (worldRollAxis.sqrMagnitude < 0.001f || targetAngularSpeed <= 0f)
            {
                StopRoll();
                return;
            }

            _isPlayerRolling = true;
            _playerRollAxis = worldRollAxis.normalized;
            _playerRollSpeed = targetAngularSpeed;
            CurrentRollEffort = Mathf.Clamp01(effort);

            if (_faceTracker != null)
            {
                _faceTracker.ComputeTargetAdjacentFace(movementDir);
            }
        }

        /// <summary>
        /// Stops active player roll or aerial steering drive.
        /// </summary>
        public void StopRoll()
        {
            _isPlayerRolling = false;
            _playerRollAxis = Vector3.zero;
            _playerRollSpeed = 0f;
            CurrentRollEffort = 0f;
        }

        /// <summary>
        /// Applies an angular impulse kick, e.g. from an interior wall bounce.
        /// </summary>
        public void ApplyWallImpactKick(Vector3 rollAxis, float angularImpulse)
        {
            if (!_isPlayerRolling) return;

            if (rollAxis.sqrMagnitude > 0.001f && angularImpulse > 0.01f)
            {
                _currentRollAngularVel += rollAxis.normalized * angularImpulse;
                _currentRollAngularVel = Vector3.ClampMagnitude(_currentRollAngularVel, _maxRollSpeed * 1.5f);
            }
        }

        /// <summary>
        /// Launches the die into a parabolic ballistic arc with optional torque and player velocity synchronization.
        /// </summary>
        public void Toss(Rigidbody interiorPlayerRb = null, Vector3? customDir = null, float? customUp = null, float? customForward = null)
        {
            if (_rigidbody == null) return;

            if (_rigidbody.isKinematic)
            {
                _rigidbody.isKinematic = false;
            }

            if (_faceTracker != null)
            {
                _faceTracker.SetRestingFlat(false);
            }

            if (_groundDetector != null)
            {
                _groundDetector.SetGrounded(false);
            }

            _isPlayerRolling = false;

            Vector3 baseDir;
            if (customDir.HasValue && customDir.Value.sqrMagnitude > 0.001f)
            {
                baseDir = customDir.Value.normalized;
            }
            else if (_useCurrentTravelDirection && CurrentTravelVelocity.sqrMagnitude > 0.1f)
            {
                baseDir = CurrentTravelVelocity.normalized;
            }
            else if (_tossDirection.sqrMagnitude > 0.001f)
            {
                baseDir = _tossDirection.normalized;
            }
            else
            {
                baseDir = transform.forward;
            }

            baseDir = Vector3.ProjectOnPlane(baseDir, Vector3.up).normalized;
            if (baseDir.sqrMagnitude < 0.001f) baseDir = Vector3.forward;

            float randomAngle = UnityEngine.Random.Range(-_tossHorizontalDeviationAngle, _tossHorizontalDeviationAngle);
            Vector3 launchHorizDir = Quaternion.AngleAxis(randomAngle, Vector3.up) * baseDir;

            float speedVariation = 1.0f + UnityEngine.Random.Range(-_tossSpeedRandomVariation, _tossSpeedRandomVariation);
            float upSpeed = (customUp ?? _tossUpwardSpeed) * speedVariation;
            float fwdSpeed = (customForward ?? _tossForwardSpeed) * speedVariation;

            Vector3 launchVelocity = (launchHorizDir * fwdSpeed) + (Vector3.up * upSpeed);
            _rigidbody.linearVelocity = launchVelocity;

            if (interiorPlayerRb != null)
            {
                interiorPlayerRb.linearVelocity = launchVelocity;
            }

            Vector3 randomTorqueAxis = UnityEngine.Random.onUnitSphere;
            float randomTorqueSpeed = UnityEngine.Random.Range(_minTossTorqueSpeed, _maxTossTorqueSpeed);
            Vector3 launchAngularVel = randomTorqueAxis * randomTorqueSpeed;

            _rigidbody.angularVelocity = launchAngularVel;
            _currentRollAngularVel = launchAngularVel;
        }

        public void StepPhysics(float dt)
        {
            if (_rigidbody == null) return;

            bool isGrounded = (_groundDetector != null) ? _groundDetector.EvaluateGroundedState() : true;
            bool isActivelyRolling = _isPlayerRolling && _playerRollSpeed > 0.01f;
            bool isRestingFlat = (_faceTracker != null) && _faceTracker.IsRestingFlat;

            if (isGrounded)
            {
                StepGroundPhysics(dt, isActivelyRolling, isRestingFlat);
            }
            else
            {
                StepAirPhysics(dt, isActivelyRolling);
            }

            if (_faceTracker != null)
            {
                _faceTracker.UpdateFaces(isGrounded, isActivelyRolling, _currentRollAngularVel.magnitude);
            }
        }

        private void StepGroundPhysics(float dt, bool isActivelyRolling, bool isRestingFlat)
        {
            float maxSpeed = _maxRollSpeed;

            if (isActivelyRolling)
            {
                if (_rigidbody.isKinematic)
                {
                    _rigidbody.isKinematic = false;
                }

                if (_faceTracker != null)
                {
                    _faceTracker.SetRestingFlat(false);
                }

                Vector3 targetRollVel = _playerRollAxis * Mathf.Clamp(_playerRollSpeed, 0f, maxSpeed);
                float dot = (_currentRollAngularVel.sqrMagnitude > 0.001f)
                    ? Vector3.Dot(_currentRollAngularVel.normalized, _playerRollAxis)
                    : 1f;

                if (dot >= 0.05f && _currentRollAngularVel.sqrMagnitude > 0.01f)
                {
                    Vector3 currentAxis = _currentRollAngularVel.normalized;
                    Vector3 steeredAxis = Vector3.RotateTowards(currentAxis, _playerRollAxis, _steeringTurnRate * Mathf.Deg2Rad * dt, 0f).normalized;
                    targetRollVel = steeredAxis * targetRollVel.magnitude;
                }

                float currentAccel = (dot < -0.05f) ? _reverseBrakeDeceleration : _rollAcceleration;
                _currentRollAngularVel = Vector3.MoveTowards(_currentRollAngularVel, targetRollVel, currentAccel * dt);
                _currentRollAngularVel = Vector3.ClampMagnitude(_currentRollAngularVel, maxSpeed);
            }
            else
            {
                float brakeSpeed = Mathf.Max(4f, _coastFriction * 1.5f);
                _currentRollAngularVel = Vector3.MoveTowards(_currentRollAngularVel, Vector3.zero, brakeSpeed * dt);

                if (_enableTableRestingStability && !isRestingFlat && _currentRollAngularVel.magnitude < 0.8f && _faceTracker != null)
                {
                    ApplyTableRestingStability(dt);
                }
            }

            if (isRestingFlat && !isActivelyRolling)
            {
                _currentRollAngularVel = Vector3.zero;
            }

            float faceRadius = (_groundDetector != null) ? _groundDetector.OuterFaceRadius : 6.424f;
            Vector3 rollLinearVel = Vector3.Cross(_currentRollAngularVel, Vector3.up) * (faceRadius * _travelSpeedMultiplier);

            float currentYVel = _rigidbody.linearVelocity.y;
            float surfaceYVel = (_groundDetector != null)
                ? _groundDetector.ComputeSurfaceCorrectionVelocity(currentYVel, dt)
                : currentYVel;

            if (_rigidbody.isKinematic)
            {
                CurrentTravelVelocity = Vector3.zero;
            }
            else if (isActivelyRolling)
            {
                _rigidbody.linearVelocity = new Vector3(rollLinearVel.x, surfaceYVel, rollLinearVel.z);
                _rigidbody.angularVelocity = _currentRollAngularVel;
                CurrentTravelVelocity = _rigidbody.linearVelocity;
            }
            else
            {
                Vector3 horizVel = new Vector3(_rigidbody.linearVelocity.x, 0f, _rigidbody.linearVelocity.z);
                Vector3 dampedHoriz = (isRestingFlat || horizVel.sqrMagnitude < 0.04f)
                    ? Vector3.zero
                    : Vector3.MoveTowards(horizVel, Vector3.zero, 60f * dt);

                _rigidbody.linearVelocity = new Vector3(dampedHoriz.x, surfaceYVel, dampedHoriz.z);
                _rigidbody.angularVelocity = _currentRollAngularVel;
                CurrentTravelVelocity = _rigidbody.linearVelocity;
            }
        }

        private void StepAirPhysics(float dt, bool isActivelyRolling)
        {
            if (_rigidbody.isKinematic)
            {
                _rigidbody.isKinematic = false;
            }

            if (_faceTracker != null)
            {
                _faceTracker.SetRestingFlat(false);
            }

            // Sync with current physical angular velocity if not rolling actively
            if (!isActivelyRolling && _currentRollAngularVel.sqrMagnitude < 0.01f)
            {
                _currentRollAngularVel = _rigidbody.angularVelocity;
            }

            if (isActivelyRolling)
            {
                // Player active aerial steering & orientation control
                float targetAirSpeed = Mathf.Clamp(_playerRollSpeed, 0f, _maxAirRollSpeed);
                Vector3 targetAirRollVel = _playerRollAxis * targetAirSpeed;

                float dot = (_currentRollAngularVel.sqrMagnitude > 0.001f)
                    ? Vector3.Dot(_currentRollAngularVel.normalized, _playerRollAxis)
                    : 1f;

                if (dot >= 0.05f && _currentRollAngularVel.sqrMagnitude > 0.01f)
                {
                    Vector3 currentAxis = _currentRollAngularVel.normalized;
                    Vector3 steeredAxis = Vector3.RotateTowards(currentAxis, _playerRollAxis, _airSteeringTurnRate * Mathf.Deg2Rad * dt, 0f).normalized;
                    targetAirRollVel = steeredAxis * targetAirRollVel.magnitude;
                }

                _currentRollAngularVel = Vector3.MoveTowards(_currentRollAngularVel, targetAirRollVel, _airAngularAcceleration * dt);
                _currentRollAngularVel = Vector3.ClampMagnitude(_currentRollAngularVel, _maxAirRollSpeed);

                _rigidbody.angularVelocity = _currentRollAngularVel;
            }
            else
            {
                // Conserve natural parabolic spin with subtle damping
                _currentRollAngularVel = Vector3.MoveTowards(_currentRollAngularVel, Vector3.zero, _airAngularDamping * dt);
                _rigidbody.angularVelocity = _currentRollAngularVel;
            }

            // Ballistic linear velocity is naturally governed by PhysX gravity in air
            CurrentTravelVelocity = _rigidbody.linearVelocity;
        }

        private void ApplyTableRestingStability(float dt)
        {
            if (_faceTracker == null) return;

            Quaternion targetRotation = _faceTracker.GetTargetFlatRotation();
            float currentTilt = _faceTracker.CurrentTiltAngle;
            float settleSpeed = Mathf.Clamp(_settleStiffness * 2.5f, 25f, 75f) + _settleDamping;

            if (currentTilt < _faceTracker.FlatAngleThreshold)
            {
                Quaternion nextRot = Quaternion.RotateTowards(transform.rotation, targetRotation, (settleSpeed + 15f) * dt);
                if (_rigidbody != null && !_rigidbody.isKinematic) _rigidbody.MoveRotation(nextRot);
                else transform.rotation = nextRot;
                _currentRollAngularVel = Vector3.zero;

                if (currentTilt < 0.8f)
                {
                    if (_rigidbody != null && !_rigidbody.isKinematic) _rigidbody.MoveRotation(targetRotation);
                    else transform.rotation = targetRotation;

                    _faceTracker.SetRestingFlat(true);

                    if (_rigidbody != null && !_rigidbody.isKinematic)
                    {
                        _rigidbody.linearVelocity = Vector3.zero;
                        _rigidbody.angularVelocity = Vector3.zero;
                        _rigidbody.isKinematic = true;
                    }
                }
            }
            else
            {
                Quaternion nextRot = Quaternion.RotateTowards(transform.rotation, targetRotation, settleSpeed * dt);
                if (_rigidbody != null && !_rigidbody.isKinematic) _rigidbody.MoveRotation(nextRot);
                else transform.rotation = nextRot;
                _currentRollAngularVel = Vector3.zero;
            }
        }
    }
}
