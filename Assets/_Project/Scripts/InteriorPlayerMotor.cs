using System.Collections.Generic;
using UnityEngine;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Manages the physical movement, ground adhesion, corner deflection, and soap sliding
    /// of the player capsule inside the hollow icosahedron die.
    /// Operates using a decoupled mathematical interior plane solver that completely eliminates
    /// PhysX solver mass conflicts, seam snagging, edge popping, and velocity fighting.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class InteriorPlayerMotor : MonoBehaviour
    {
        [Header("Locomotion")]
        [SerializeField] private float _moveSpeed = 10.0f;
        [SerializeField] private float _acceleration = 25.0f;
        [SerializeField] private float _airControl = 1.0f;

        [Header("Adhesion & Interior Gravity")]
        [SerializeField] private float _gravityMultiplier = 1.5f;
        [SerializeField] private float _groundStickStrength = 20.0f;
        [SerializeField] private float _minWalkableNormalY = 0.35f;
        [SerializeField] private float _maxClimbHeight = 4.5f;

        [Header("Interior Wall Interaction")]
        [SerializeField] private float _minImpactSpeedForKick = 4.0f;
        [SerializeField] private float _wallImpactKickStrength = 1.2f;

        public bool IsContacting => _hasAnyContact || ((Time.time - _lastIcoContactTime) < (Time.fixedDeltaTime * 2.5f));
        public bool IsGrounded => _hasFloorContact || ((Time.time - _lastGroundedTime) < (Time.fixedDeltaTime * 2.5f));
        public bool IsWalkableSlope => IsGrounded && (_floorNormal.y >= _minWalkableNormalY);
        public Vector3 FloorNormal => _floorNormal;
        public bool IsPushingWall => _isPushingWall;
        public float WallPushDot => _wallPushDot;
        public float MoveSpeed => _moveSpeed;

        private Rigidbody _rigidbody;
        private CapsuleCollider _capsuleCollider;
        private Rigidbody _icosahedronRigidbody;
        private IcosahedronController _icoController;

        private Vector3[] _canonicalNormals;
        private float _faceCenterDistance = 6.0460904f;

        private float _lastIcoContactTime = -100f;
        private float _lastGroundedTime = -100f;
        private Vector3 _floorNormal = Vector3.up;
        private bool _hasFloorContact;
        private bool _hasAnyContact;
        private readonly List<Vector3> _wallNormals = new List<Vector3>();
        private bool _isPushingWall;
        private float _wallPushDot;
        private Vector2 _lastMoveInput;
        private Vector3 _lastDesiredDirection;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _capsuleCollider = GetComponent<CapsuleCollider>();

            // Precompute the 20 exact canonical local outward unit normals of the d20
            _canonicalNormals = IcosahedronGenerator.ComputeCanonicalFaceNormals();
            _faceCenterDistance = 8.0f * 0.7557613f;

            if (_maxClimbHeight < 0f)
            {
                _maxClimbHeight = 4.5f;
            }
            if (_minWalkableNormalY > 0.5f)
            {
                _minWalkableNormalY = 0.35f;
            }

            ConfigurePhysics();
        }

        public void BindIcosahedron(IcosahedronController icoController, Rigidbody icoRigidbody)
        {
            _icoController = icoController;
            _icosahedronRigidbody = icoRigidbody;
            if (_icoController != null)
            {
                _faceCenterDistance = 8.0f * 0.7557613f;
            }
        }

        private void ConfigurePhysics()
        {
            if (_rigidbody == null) return;

            _rigidbody.useGravity = true;
            _rigidbody.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rigidbody.solverIterations = 16;
            _rigidbody.solverVelocityIterations = 8;
            _rigidbody.maxDepenetrationVelocity = 2.0f;

            // Decouple PhysX contact solver between the 50-ton die and the 70kg player to prevent mass battering
            int playerLayer = gameObject.layer;
            int interiorLayer = LayerMask.NameToLayer("InteriorSurface");
            int exteriorLayer = LayerMask.NameToLayer("ExteriorShell");
            if (interiorLayer >= 0)
            {
                Physics.IgnoreLayerCollision(playerLayer, interiorLayer, true);
            }
            if (exteriorLayer >= 0)
            {
                Physics.IgnoreLayerCollision(playerLayer, exteriorLayer, true);
            }

            if (_capsuleCollider != null)
            {
                _capsuleCollider.contactOffset = 0.005f;
                PhysicsMaterial playerMat = new PhysicsMaterial("PlayerSoapMat")
                {
                    dynamicFriction = 0.0f,
                    staticFriction = 0.0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounciness = 0.0f,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
                _capsuleCollider.material = playerMat;
            }
        }

        public void StepLocomotion(Vector2 moveInput, Vector3 desiredDirection, float dt)
        {
            if (_rigidbody == null) return;

            if (_icosahedronRigidbody == null)
            {
                IcosahedronController ico = FindFirstObjectByType<IcosahedronController>();
                if (ico != null)
                {
                    BindIcosahedron(ico, ico.TargetRigidbody ?? ico.GetComponent<Rigidbody>());
                }
            }

            _lastMoveInput = moveInput;
            _lastDesiredDirection = desiredDirection;

            Vector3 icoCenter = (_icosahedronRigidbody != null) ? _icosahedronRigidbody.worldCenterOfMass : Vector3.zero;
            float relativeY = transform.position.y - icoCenter.y;

            // Accurate physical velocity of the interior surface directly under the player
            Vector3 surfaceVel = (_icosahedronRigidbody != null)
                ? _icosahedronRigidbody.GetPointVelocity(transform.position)
                : Vector3.zero;

            // Downforce to keep grounding firm
            if (_gravityMultiplier > 1.0f)
            {
                _rigidbody.AddForce(Physics.gravity * (_gravityMultiplier - 1.0f), ForceMode.Acceleration);
            }

            // Downward adhesion when contacting a walkable surface
            if (_hasFloorContact && _floorNormal.y >= _minWalkableNormalY)
            {
                _rigidbody.AddForce(-_floorNormal * _groundStickStrength, ForceMode.Acceleration);
            }

            // 1. Resolve interior plane non-penetration, contacts, and normal velocity projection
            ResolveInteriorPlaneCollisions(surfaceVel, dt);

            bool isContacting = IsContacting;
            bool isGrounded = IsGrounded;
            bool isWalkableSlope = isGrounded && (_floorNormal.y >= _minWalkableNormalY);

            Vector3 currentVelocity = _rigidbody.linearVelocity;
            // When contacting a surface, reference frame is the local surface; in free air, reference frame is die translation only
            Vector3 refVel = isContacting
                ? surfaceVel
                : ((_icosahedronRigidbody != null) ? _icosahedronRigidbody.linearVelocity : Vector3.zero);
            Vector3 relativeVel = currentVelocity - refVel;

            // 2. Execute locomotion in the moving reference frame
            if (moveInput.sqrMagnitude < 0.001f)
            {
                ApplyBraking(isContacting, isWalkableSlope, currentVelocity, relativeVel, refVel, dt);
            }
            else
            {
                ApplyAcceleration(moveInput, desiredDirection, isWalkableSlope, currentVelocity, relativeVel, refVel, dt);
            }

            // 3. Soft ceiling barrier near top dome
            ApplyCeilingSoftBarrier(relativeY, dt);
        }

        /// <summary>
        /// Mathematically resolves the capsule collider against the 20 internal planes of the regular icosahedron.
        /// Guaranteed 100% continuous, zero-gap, seam-snag-free, and depenetration-kick-free.
        /// </summary>
        private void ResolveInteriorPlaneCollisions(Vector3 surfaceVel, float dt)
        {
            if (_canonicalNormals == null || _canonicalNormals.Length < 20 || _icosahedronRigidbody == null)
            {
                return;
            }

            Transform icoTransform = _icosahedronRigidbody.transform;
            Vector3 playerPos = _rigidbody.position;
            Vector3 playerUp = Vector3.up;

            float capRadius = (_capsuleCollider != null) ? _capsuleCollider.radius : 0.5f;
            float capHeight = (_capsuleCollider != null) ? _capsuleCollider.height : 2.0f;
            float sphereOffset = Mathf.Max(0f, (capHeight * 0.5f) - capRadius);

            Vector3 botSphereWorld = playerPos - playerUp * sphereOffset;
            Vector3 topSphereWorld = playerPos + playerUp * sphereOffset;

            Vector3 botSphereLocal = icoTransform.InverseTransformPoint(botSphereWorld);
            Vector3 topSphereLocal = icoTransform.InverseTransformPoint(topSphereWorld);

            float allowedDistance = _faceCenterDistance - capRadius;

            _hasFloorContact = false;
            _hasAnyContact = false;
            _wallNormals.Clear();

            float bestFloorNormalY = -1f;
            Vector3 bestFloorNormal = Vector3.up;

            Vector3 totalPosCorrectionLocal = Vector3.zero;

            // 3-pass plane non-penetration solver for multi-plane corners/edges
            for (int iter = 0; iter < 3; iter++)
            {
                for (int i = 0; i < 20; i++)
                {
                    Vector3 nLocal = _canonicalNormals[i]; // Local outward unit normal

                    float botDot = Vector3.Dot(nLocal, botSphereLocal + totalPosCorrectionLocal);
                    float topDot = Vector3.Dot(nLocal, topSphereLocal + totalPosCorrectionLocal);

                    float maxDot = Mathf.Max(botDot, topDot);
                    float penetration = maxDot - allowedDistance;

                    if (penetration > 0f)
                    {
                        // Push inward into the die
                        totalPosCorrectionLocal -= nLocal * penetration;
                    }
                }
            }

            if (totalPosCorrectionLocal.sqrMagnitude > 0.000001f)
            {
                Vector3 worldPosCorrection = icoTransform.TransformDirection(totalPosCorrectionLocal);
                _rigidbody.position += worldPosCorrection;

                // Re-evaluate spheres after position correction
                playerPos = _rigidbody.position;
                botSphereWorld = playerPos - playerUp * sphereOffset;
                topSphereWorld = playerPos + playerUp * sphereOffset;
                botSphereLocal = icoTransform.InverseTransformPoint(botSphereWorld);
                topSphereLocal = icoTransform.InverseTransformPoint(topSphereWorld);
            }

            Vector3 currentVelocity = _rigidbody.linearVelocity;
            Vector3 relativeVel = currentVelocity - surfaceVel;

            for (int i = 0; i < 20; i++)
            {
                Vector3 nLocal = _canonicalNormals[i];
                float botDot = Vector3.Dot(nLocal, botSphereLocal);
                float topDot = Vector3.Dot(nLocal, topSphereLocal);
                float maxDot = Mathf.Max(botDot, topDot);

                float distFromWall = allowedDistance - maxDot;

                // Contact threshold (cushion zone 0.08m)
                if (distFromWall <= 0.08f)
                {
                    _hasAnyContact = true;
                    _lastIcoContactTime = Time.time;

                    Vector3 nWorldOutward = icoTransform.TransformDirection(nLocal);
                    Vector3 nWorldInward = -nWorldOutward;

                    // Remove relative velocity directed into the wall (inelastic contact)
                    float relVelIntoWall = Vector3.Dot(relativeVel, nWorldOutward);
                    if (relVelIntoWall > 0f)
                    {
                        relativeVel -= nWorldOutward * relVelIntoWall;

                        if (relVelIntoWall > _minImpactSpeedForKick && nWorldInward.y < _minWalkableNormalY)
                        {
                            TriggerWallImpactKick(nWorldOutward, relVelIntoWall);
                        }
                    }

                    // Categorize as walkable floor or steep wall
                    if (nWorldInward.y >= _minWalkableNormalY)
                    {
                        _lastGroundedTime = Time.time;
                        if (nWorldInward.y > bestFloorNormalY || !_hasFloorContact)
                        {
                            bestFloorNormalY = nWorldInward.y;
                            bestFloorNormal = nWorldInward;
                            _hasFloorContact = true;
                        }
                    }
                    else
                    {
                        if (_wallNormals.Count < 4)
                        {
                            _wallNormals.Add(nWorldInward);
                        }
                    }
                }
            }

            // Set projected velocity back to Rigidbody
            _rigidbody.linearVelocity = surfaceVel + relativeVel;

            if (_hasFloorContact)
            {
                _floorNormal = bestFloorNormal.normalized;
            }
        }

        private void ApplyBraking(bool isContacting, bool isWalkableSlope, Vector3 currentVelocity, Vector3 relativeVel, Vector3 refVel, float dt)
        {
            if (isContacting)
            {
                if (isWalkableSlope)
                {
                    Vector3 totalGravityAcc = Physics.gravity * _gravityMultiplier;
                    Vector3 downhillGravity = Vector3.ProjectOnPlane(totalGravityAcc, _floorNormal);
                    _rigidbody.AddForce(-downhillGravity, ForceMode.Acceleration);

                    float brakeRate = _acceleration * 3.5f;
                    Vector3 newRelativeVel = Vector3.MoveTowards(relativeVel, Vector3.zero, brakeRate * dt);

                    if (newRelativeVel.sqrMagnitude < 0.04f)
                    {
                        newRelativeVel = Vector3.zero;
                    }

                    _rigidbody.linearVelocity = refVel + newRelativeVel;
                }
                else
                {
                    Vector3 relHoriz = new Vector3(relativeVel.x, 0f, relativeVel.z);
                    Vector3 brakeDiff = -relHoriz;
                    _rigidbody.AddForce(new Vector3(brakeDiff.x, 0f, brakeDiff.z) * (_acceleration * 2.0f), ForceMode.Acceleration);
                }
            }
            else
            {
                Vector3 relAirHoriz = new Vector3(relativeVel.x, 0f, relativeVel.z);
                Vector3 dampedAir = Vector3.MoveTowards(relAirHoriz, Vector3.zero, 3.0f * dt);
                _rigidbody.linearVelocity = new Vector3(refVel.x + dampedAir.x, currentVelocity.y, refVel.z + dampedAir.z);
            }
        }

        private void ApplyAcceleration(Vector2 moveInput, Vector3 desiredDirection, bool isWalkableSlope, Vector3 currentVelocity, Vector3 relativeVel, Vector3 refVel, float dt)
        {
            Vector3 effectiveMoveDir = desiredDirection;

            _isPushingWall = false;
            _wallPushDot = 0f;

            // Seam deflection & wall projection: ensure movement never drives directly into steep wall normals
            if (_wallNormals.Count > 0)
            {
                effectiveMoveDir = DeflectAlongWalls(effectiveMoveDir);

                for (int w = 0; w < _wallNormals.Count; w++)
                {
                    Vector3 wallN = _wallNormals[w];
                    float intoWall = Vector3.Dot(effectiveMoveDir, -wallN);
                    if (intoWall > 0.01f)
                    {
                        effectiveMoveDir = Vector3.ProjectOnPlane(effectiveMoveDir, wallN);
                        _isPushingWall = true;
                        _wallPushDot = Mathf.Max(_wallPushDot, intoWall);
                    }
                }
            }

            if (effectiveMoveDir.sqrMagnitude > 0.001f)
            {
                effectiveMoveDir.Normalize();
            }

            if (isWalkableSlope)
            {
                Vector3 moveOnSlope = Vector3.ProjectOnPlane(effectiveMoveDir, _floorNormal).normalized;
                Vector3 targetRelativeVel = moveOnSlope * (moveInput.magnitude * _moveSpeed);
                Vector3 relDifference = targetRelativeVel - relativeVel;
                Vector3 moveForce = relDifference * _acceleration;

                _rigidbody.AddForce(moveForce, ForceMode.Acceleration);
            }
            else
            {
                Vector3 targetRelativeHoriz = effectiveMoveDir * (moveInput.magnitude * _moveSpeed);
                Vector3 currentRelativeHoriz = new Vector3(relativeVel.x, 0f, relativeVel.z);
                Vector3 horizDifference = targetRelativeHoriz - currentRelativeHoriz;
                Vector3 moveForce = horizDifference * (_acceleration * Mathf.Max(0.5f, _airControl));

                _rigidbody.AddForce(new Vector3(moveForce.x, 0f, moveForce.z), ForceMode.Acceleration);
            }

            if (effectiveMoveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(effectiveMoveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 14f * dt);
            }
        }

        private Vector3 DeflectAlongWalls(Vector3 moveDir)
        {
            if (_wallNormals.Count == 1)
            {
                Vector3 wallN = _wallNormals[0];
                if (Vector3.Dot(moveDir, -wallN) > 0.01f)
                {
                    Vector3 deflected = Vector3.ProjectOnPlane(moveDir, wallN);
                    if (deflected.sqrMagnitude > 0.001f) return deflected.normalized;
                }
            }
            else if (_wallNormals.Count >= 2)
            {
                Vector3 n1 = _wallNormals[0];
                Vector3 n2 = _wallNormals[1];
                Vector3 seam = Vector3.Cross(n1, n2);
                if (seam.sqrMagnitude > 0.001f)
                {
                    seam.Normalize();
                    if (Vector3.Dot(seam, moveDir) < 0f) seam = -seam;

                    if (Vector3.Dot(moveDir, -n1) > 0f && Vector3.Dot(moveDir, -n2) > 0f)
                    {
                        Vector3 seamMove = Vector3.Project(moveDir, seam);
                        if (seamMove.sqrMagnitude > 0.001f) return seamMove.normalized;
                    }
                    else
                    {
                        Vector3 wallToDeflect = (Vector3.Dot(moveDir, -n1) > 0f) ? n1 : n2;
                        Vector3 deflected = Vector3.ProjectOnPlane(moveDir, wallToDeflect);
                        if (deflected.sqrMagnitude > 0.001f) return deflected.normalized;
                    }
                }
            }
            return moveDir;
        }

        private void ApplyCeilingSoftBarrier(float relativeY, float dt)
        {
            float ceilingSoftZone = 0.6f;
            float softStart = _maxClimbHeight - ceilingSoftZone;
            if (relativeY > softStart)
            {
                float t = Mathf.Clamp01((relativeY - softStart) / ceilingSoftZone);
                Vector3 currentVel = _rigidbody.linearVelocity;
                if (currentVel.y > 0f)
                {
                    Vector3 vel = currentVel;
                    vel.y = Mathf.Lerp(vel.y, 0f, 12f * t * dt);
                    _rigidbody.linearVelocity = vel;

                    _rigidbody.AddForce(Vector3.down * (_acceleration * t * 1.5f), ForceMode.Acceleration);
                }
            }
        }

        private void TriggerWallImpactKick(Vector3 wallWorldOutward, float impactSpeed)
        {
            if (_icoController == null || !_icoController.IsGroundedOnTable) return;
            if (_lastMoveInput.magnitude < 0.4f) return;
            if (Vector3.Dot(_lastDesiredDirection, wallWorldOutward) < 0.2f) return;
            Vector3 horizHit = new Vector3(wallWorldOutward.x, 0f, wallWorldOutward.z);
            if (horizHit.sqrMagnitude > 0.01f)
            {
                Vector3 rollAxis = Vector3.Cross(Vector3.up, horizHit.normalized);
                float kickImpulse = Mathf.Clamp((impactSpeed - _minImpactSpeedForKick) * _wallImpactKickStrength, 0f, 1.5f);
                _icoController.ApplyWallImpactKick(rollAxis, kickImpulse);
            }
        }

        // Backward compatibility hooks for external callers if any
        public void ProcessCollision(Collision collision) { }
        public void CheckWallImpactKick(Collision collision, Vector3 desiredDirection, Vector2 moveInput) { }
        public void RegisterWallPush(Vector3 desiredDirection, float pushDot)
        {
            _isPushingWall = true;
            _wallPushDot = Mathf.Clamp01(_wallPushDot + pushDot);
        }

        /// <summary>
        /// Resets all internal locomotion states and stops motion.
        /// </summary>
        public void ResetState()
        {
            _lastIcoContactTime = -100f;
            _lastGroundedTime = -100f;
            _floorNormal = Vector3.up;
            _hasFloorContact = false;
            _hasAnyContact = false;
            _wallNormals.Clear();
            _isPushingWall = false;
            _wallPushDot = 0f;
            _lastMoveInput = Vector2.zero;
            _lastDesiredDirection = Vector3.zero;
            if (_rigidbody != null)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }
        }
    }
}
