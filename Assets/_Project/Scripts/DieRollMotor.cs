using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Executes physical locomotion for the icosahedron die on both ground (rolling & settling)
    /// and mid-air using true Newtonian torque accumulation (two competing powers).
    /// Clamps maximum torque rotation speed strictly between 0 and an inspector-configured value.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DieRollMotor : MonoBehaviour
    {
        [Header("Torque Clamping Limits")]
        [Tooltip("Maximum allowed torque rotation speed (rad/s), clamped between 0 and this inspector value.")]
        [FormerlySerializedAs("_maxAbsoluteAngularVelocity")]
        [Min(0f)]
        [SerializeField] private float _maxTorqueRotationSpeed = 8.0f;

        [Header("Ground Roll Dynamics")]
        [SerializeField] private float _groundRollAcceleration = 22.0f;
        [SerializeField] private float _reverseBrakeDeceleration = 32.0f;
        [SerializeField] private float _steeringTurnRate = 220.0f;
        [SerializeField] private float _coastFriction = 3.5f;
        [SerializeField] private float _maxGroundRollSpeed = 4.0f;
        [SerializeField] private float _travelSpeedMultiplier = 1.0f;

        [Header("Two Powers Dynamics (Toss vs Player Torque)")]
        [Tooltip("Continuous angular acceleration (rad/s²) exerted by player climbing/pushing.")]
        [SerializeField] private float _playerTorquePower = 4.5f;

        [Tooltip("Natural air angular drag when tumbling mid-air (rad/s per second).")]
        [SerializeField] private float _airAngularDamping = 0.65f;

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

        [Tooltip("Minimum random toss angular velocity impulse (rad/s).")]
        [SerializeField] private float _minTossTorqueSpeed = 3.5f;

        [Tooltip("Maximum random toss angular velocity impulse (rad/s).")]
        [SerializeField] private float _maxTossTorqueSpeed = 5.5f;

        public Rigidbody TargetRigidbody => _rigidbody;
        public Vector3 CurrentTravelVelocity { get; private set; } = Vector3.zero;
        public Vector3 CurrentRollAngularVelocity => _currentRollAngularVel;
        public float CurrentRollSpeed => _currentRollAngularVel.magnitude;
        public bool IsActivelyRolling => _isPlayerApplyingTorque;
        public float CurrentRollEffort { get; private set; } = 0f;
        public float PlayerTorquePower => _playerTorquePower;
        public float MaxTorqueRotationSpeed => Mathf.Max(0f, _maxTorqueRotationSpeed);

        private Rigidbody _rigidbody;
        private DieGroundDetector _groundDetector;
        private DieFaceTracker _faceTracker;

        private Vector3 _currentRollAngularVel = Vector3.zero;
        private bool _isPlayerApplyingTorque;
        private Vector3 _playerTorqueAxis = Vector3.zero;
        private float _playerTorqueAccel;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _groundDetector = GetComponent<DieGroundDetector>();
            _faceTracker = GetComponent<DieFaceTracker>();

            // Fallback safety if serialized value was zeroed, uninitialized, or holding legacy extreme values
            if (_maxTorqueRotationSpeed <= 0.001f || _maxTorqueRotationSpeed > 20.0f)
            {
                _maxTorqueRotationSpeed = 8.0f;
            }
            if (_minTossTorqueSpeed <= 0.001f || _minTossTorqueSpeed > 10.0f)
            {
                _minTossTorqueSpeed = 3.5f;
            }
            if (_maxTossTorqueSpeed <= 0.001f || _maxTossTorqueSpeed > 10.0f)
            {
                _maxTossTorqueSpeed = 5.5f;
            }
            if (_playerTorquePower <= 0.001f)
            {
                _playerTorquePower = 4.5f;
            }

            ConfigureRigidbody();
        }

        private void OnValidate()
        {
            _maxTorqueRotationSpeed = Mathf.Max(0f, _maxTorqueRotationSpeed);
            if (_maxTorqueRotationSpeed > 0f)
            {
                _maxGroundRollSpeed = Mathf.Clamp(_maxGroundRollSpeed, 0f, _maxTorqueRotationSpeed);
                _minTossTorqueSpeed = Mathf.Clamp(_minTossTorqueSpeed, 0f, _maxTorqueRotationSpeed);
                _maxTossTorqueSpeed = Mathf.Clamp(_maxTossTorqueSpeed, _minTossTorqueSpeed, _maxTorqueRotationSpeed);
            }

            if (_rigidbody != null)
            {
                _rigidbody.maxAngularVelocity = Mathf.Max(0.1f, _maxTorqueRotationSpeed);
            }
        }

        private void ConfigureRigidbody()
        {
            if (_rigidbody == null) return;

            if (_rigidbody.mass < 1000f)
            {
                _rigidbody.mass = 50000f;
            }

            _rigidbody.centerOfMass = Vector3.zero;
            _rigidbody.maxAngularVelocity = Mathf.Max(0.1f, _maxTorqueRotationSpeed);
            _rigidbody.angularDamping = 0.05f;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rigidbody.solverIterations = 16;
            _rigidbody.solverVelocityIterations = 8;
            _rigidbody.maxDepenetrationVelocity = 8.0f;
        }

        /// <summary>
        /// Applies continuous player physical torque to the die.
        /// Rotation speed is clamped between 0 and _maxTorqueRotationSpeed.
        /// </summary>
        public void ApplyPlayerTorque(Vector3 worldRollAxis, float angularAcceleration, float effort, Vector3 movementDir)
        {
            if (worldRollAxis.sqrMagnitude < 0.001f || angularAcceleration <= 0f || _maxTorqueRotationSpeed <= 0f)
            {
                StopRoll();
                return;
            }

            _isPlayerApplyingTorque = true;
            _playerTorqueAxis = worldRollAxis.normalized;
            _playerTorqueAccel = angularAcceleration;
            CurrentRollEffort = Mathf.Clamp01(effort);

            if (_faceTracker != null)
            {
                _faceTracker.ComputeTargetAdjacentFace(movementDir);
            }
        }

        /// <summary>
        /// Stops active player torque.
        /// </summary>
        public void StopRoll()
        {
            _isPlayerApplyingTorque = false;
            _playerTorqueAxis = Vector3.zero;
            _playerTorqueAccel = 0f;
            CurrentRollEffort = 0f;
        }

        /// <summary>
        /// Fully resets the motor motion and states.
        /// </summary>
        public void ResetMotor()
        {
            StopRoll();
            _currentRollAngularVel = Vector3.zero;
            CurrentTravelVelocity = Vector3.zero;
            if (_rigidbody != null)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// Applies an angular impulse kick from an interior wall bounce, clamped by max torque rotation speed.
        /// </summary>
        public void ApplyWallImpactKick(Vector3 rollAxis, float angularImpulse)
        {
            float maxSpeed = Mathf.Max(0f, _maxTorqueRotationSpeed);
            float clampedImpulse = Mathf.Clamp(angularImpulse, 0f, 1.5f);
            if (rollAxis.sqrMagnitude > 0.001f && angularImpulse > 0.01f && maxSpeed > 0f)
            {
                _currentRollAngularVel += rollAxis.normalized * clampedImpulse;
                _currentRollAngularVel = Vector3.ClampMagnitude(_currentRollAngularVel, maxSpeed);
                if (_rigidbody != null)
                {
                    _rigidbody.angularVelocity = _currentRollAngularVel;
                }
            }
        }

        /// <summary>
        /// Launches the die into a parabolic ballistic arc with initial toss torque (Power 1), clamped between 0 and _maxTorqueRotationSpeed.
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

            _isPlayerApplyingTorque = false;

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

            // Power 1: Launch torque clamped between 0 and _maxTorqueRotationSpeed
            float maxSpeed = _maxTorqueRotationSpeed > 0.001f ? _maxTorqueRotationSpeed : 8.0f;
            float minToss = _minTossTorqueSpeed > 0.001f ? _minTossTorqueSpeed : 3.5f;
            float maxToss = _maxTossTorqueSpeed > 0.001f ? _maxTossTorqueSpeed : 5.5f;
            minToss = Mathf.Clamp(minToss, 0f, maxSpeed);
            maxToss = Mathf.Clamp(maxToss, minToss, maxSpeed);

            Vector3 randomTorqueAxis = UnityEngine.Random.onUnitSphere;
            float randomTorqueSpeed = UnityEngine.Random.Range(minToss, maxToss);
            Vector3 launchAngularVel = Vector3.ClampMagnitude(randomTorqueAxis * randomTorqueSpeed, maxSpeed);

            _rigidbody.angularVelocity = launchAngularVel;
            _currentRollAngularVel = launchAngularVel;
        }

        public void StepPhysics(float dt)
        {
            if (_rigidbody == null) return;

            bool isGrounded = (_groundDetector != null) && _groundDetector.EvaluateGroundedState();
            bool isRestingFlat = (_faceTracker != null) && _faceTracker.IsRestingFlat;

            if (isGrounded)
            {
                StepGroundPhysics(dt, isRestingFlat);
            }
            else
            {
                StepAirPhysics(dt);
            }

            if (_faceTracker != null)
            {
                _faceTracker.UpdateFaces(isGrounded, _isPlayerApplyingTorque, _currentRollAngularVel.magnitude);
            }
        }

        private void StepGroundPhysics(float dt, bool isRestingFlat)
        {
            float maxTorqueSpeed = Mathf.Max(0f, _maxTorqueRotationSpeed);
            float groundTargetSpeed = Mathf.Clamp(_maxGroundRollSpeed, 0f, maxTorqueSpeed);

            if (_isPlayerApplyingTorque && maxTorqueSpeed > 0f)
            {
                if (_rigidbody.isKinematic)
                {
                    _rigidbody.isKinematic = false;
                }

                if (_faceTracker != null)
                {
                    _faceTracker.SetRestingFlat(false);
                }

                Vector3 targetRollVel = _playerTorqueAxis * groundTargetSpeed;
                float dot = (_currentRollAngularVel.sqrMagnitude > 0.001f)
                    ? Vector3.Dot(_currentRollAngularVel.normalized, _playerTorqueAxis)
                    : 1f;

                if (dot >= 0.05f && _currentRollAngularVel.sqrMagnitude > 0.01f)
                {
                    Vector3 currentAxis = _currentRollAngularVel.normalized;
                    Vector3 steeredAxis = Vector3.RotateTowards(currentAxis, _playerTorqueAxis, _steeringTurnRate * Mathf.Deg2Rad * dt, 0f).normalized;
                    targetRollVel = steeredAxis * targetRollVel.magnitude;
                }

                float currentAccel = (dot < -0.05f) ? _reverseBrakeDeceleration : _groundRollAcceleration;
                _currentRollAngularVel = Vector3.MoveTowards(_currentRollAngularVel, targetRollVel, currentAccel * dt);
                _currentRollAngularVel = Vector3.ClampMagnitude(_currentRollAngularVel, groundTargetSpeed);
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

            if (isRestingFlat && !_isPlayerApplyingTorque)
            {
                _currentRollAngularVel = Vector3.zero;
            }

            _currentRollAngularVel = Vector3.ClampMagnitude(_currentRollAngularVel, maxTorqueSpeed);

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
            else if (_isPlayerApplyingTorque)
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

        private void StepAirPhysics(float dt)
        {
            if (_rigidbody != null && _rigidbody.isKinematic)
            {
                _rigidbody.isKinematic = false;
            }

            if (_faceTracker != null)
            {
                _faceTracker.SetRestingFlat(false);
            }

            float maxTorqueSpeed = Mathf.Max(0f, _maxTorqueRotationSpeed);


            if (_isPlayerApplyingTorque && maxTorqueSpeed > 0f)
            {
                // TWO POWERS INTERACTION:
                // Power 2 (Player physical torque) directly accumulates against existing angular velocity (Power 1).
                Vector3 playerTorqueDelta = _playerTorqueAxis * (_playerTorqueAccel * dt);
                _currentRollAngularVel += playerTorqueDelta;
            }

            // Continuous air drag damping
            _currentRollAngularVel = Vector3.MoveTowards(_currentRollAngularVel, Vector3.zero, _airAngularDamping * dt);

            // Strict clamp between 0 and _maxTorqueRotationSpeed
            _currentRollAngularVel = Vector3.ClampMagnitude(_currentRollAngularVel, maxTorqueSpeed);
            _rigidbody.angularVelocity = _currentRollAngularVel;

            // Parabolic linear trajectory is governed by PhysX ballistic flight
            CurrentTravelVelocity = _rigidbody.linearVelocity;
        }

        private void ApplyTableRestingStability(float dt)
        {
            if (_faceTracker == null) return;

            // Safety check: Die must actually be at the tabletop ground level to settle
            if (_groundDetector != null)
            {
                if (!_groundDetector.IsGrounded || transform.position.y > (_groundDetector.TargetCenterY + 0.35f))
                {
                    return;
                }
            }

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
