using System.Collections.Generic;
using UnityEngine;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Manages the physical movement, ground adhesion, corner deflection, and soap sliding
    /// of the player capsule inside the hollow icosahedron die.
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
        [SerializeField] private float _groundStickStrength = 25.0f;
        [SerializeField] private float _minWalkableNormalY = 0.60f;
        [SerializeField] private float _maxClimbHeight = -1.8f;

        [Header("Interior Wall Interaction")]
        [SerializeField] private float _minImpactSpeedForKick = 2.0f;
        [SerializeField] private float _wallImpactKickStrength = 1.4f;

        public bool IsContacting => (Time.time - _lastIcoContactTime) < (Time.fixedDeltaTime * 3.0f);
        public bool IsGrounded => (Time.time - _lastGroundedTime) < (Time.fixedDeltaTime * 3.0f);
        public bool IsWalkableSlope => IsGrounded && (_floorNormal.y >= _minWalkableNormalY);
        public Vector3 FloorNormal => _floorNormal;
        public bool IsPushingWall => _isPushingWall;
        public float WallPushDot => _wallPushDot;
        public float MoveSpeed => _moveSpeed;

        private Rigidbody _rigidbody;
        private CapsuleCollider _capsuleCollider;
        private Rigidbody _icosahedronRigidbody;
        private IcosahedronController _icoController;

        private float _lastIcoContactTime = -100f;
        private float _lastGroundedTime = -100f;
        private Vector3 _floorNormal = Vector3.up;
        private bool _hasFloorContact;
        private readonly List<Vector3> _wallNormals = new List<Vector3>();
        private bool _isPushingWall;
        private float _wallPushDot;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _capsuleCollider = GetComponent<CapsuleCollider>();
            ConfigurePhysics();
        }

        public void BindIcosahedron(IcosahedronController icoController, Rigidbody icoRigidbody)
        {
            _icoController = icoController;
            _icosahedronRigidbody = icoRigidbody;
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
            _rigidbody.maxDepenetrationVelocity = 4.0f;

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

            bool isContacting = IsContacting;
            bool isGrounded = IsGrounded;
            bool isWalkableSlope = isGrounded && (_floorNormal.y >= _minWalkableNormalY);

            Vector3 currentVelocity = _rigidbody.linearVelocity;
            Vector3 currentHorizontalVel = new Vector3(currentVelocity.x, 0f, currentVelocity.z);

            Vector3 icoCenter = (_icosahedronRigidbody != null) ? _icosahedronRigidbody.worldCenterOfMass : Vector3.zero;
            float relativeY = transform.position.y - icoCenter.y;

            // Extra downforce to ensure solid grounding inside the shell
            if (_gravityMultiplier > 1.0f)
            {
                _rigidbody.AddForce(Physics.gravity * (_gravityMultiplier - 1.0f), ForceMode.Acceleration);
            }

            // Downward adhesion to the floor plane when contacting walkable interior surface
            if (isContacting && isWalkableSlope)
            {
                _rigidbody.AddForce(-_floorNormal * _groundStickStrength, ForceMode.Acceleration);

                float liftOffSpeed = Vector3.Dot(_rigidbody.linearVelocity, _floorNormal);
                if (liftOffSpeed > 0.01f && _floorNormal.y >= 0.50f)
                {
                    Vector3 upwardLift = _floorNormal * liftOffSpeed;
                    if (upwardLift.y > 0.01f)
                    {
                        _rigidbody.linearVelocity -= upwardLift;
                    }
                }
            }

            Vector3 surfaceVel = (_icosahedronRigidbody != null)
                ? _icosahedronRigidbody.GetPointVelocity(transform.position)
                : Vector3.zero;

            Vector3 icoHorizVel = (_icosahedronRigidbody != null)
                ? new Vector3(_icosahedronRigidbody.linearVelocity.x, 0f, _icosahedronRigidbody.linearVelocity.z)
                : Vector3.zero;

            if (moveInput.sqrMagnitude < 0.001f)
            {
                ApplyBraking(isContacting, isWalkableSlope, currentVelocity, currentHorizontalVel, surfaceVel, icoHorizVel, dt);
            }
            else
            {
                ApplyAcceleration(moveInput, desiredDirection, isWalkableSlope, currentVelocity, currentHorizontalVel, surfaceVel, icoHorizVel, dt);
            }

            // Ceiling soft barrier to prevent clipping into the top vertices
            ApplyCeilingSoftBarrier(relativeY, dt);

            _isPushingWall = false;
            _wallPushDot = 0f;
        }

        private void ApplyBraking(bool isContacting, bool isWalkableSlope, Vector3 currentVelocity, Vector3 currentHorizontalVel, Vector3 surfaceVel, Vector3 icoHorizVel, float dt)
        {
            if (isContacting)
            {
                Vector3 relativeVel = currentVelocity - surfaceVel;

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

                    _rigidbody.linearVelocity = surfaceVel + newRelativeVel;
                }
                else
                {
                    Vector3 relHoriz = new Vector3(relativeVel.x, 0f, relativeVel.z);
                    Vector3 newRelHoriz = Vector3.MoveTowards(relHoriz, Vector3.zero, _acceleration * 3.0f * dt);
                    _rigidbody.linearVelocity = new Vector3(surfaceVel.x + newRelHoriz.x, currentVelocity.y, surfaceVel.z + newRelHoriz.z);
                }
            }
            else
            {
                Vector3 relAirHoriz = currentHorizontalVel - icoHorizVel;
                Vector3 dampedAir = Vector3.MoveTowards(relAirHoriz, Vector3.zero, 15.0f * dt);
                _rigidbody.linearVelocity = new Vector3(icoHorizVel.x + dampedAir.x, currentVelocity.y, icoHorizVel.z + dampedAir.z);
            }
        }

        private void ApplyAcceleration(Vector2 moveInput, Vector3 desiredDirection, bool isWalkableSlope, Vector3 currentVelocity, Vector3 currentHorizontalVel, Vector3 surfaceVel, Vector3 icoHorizVel, float dt)
        {
            Vector3 effectiveMoveDir = desiredDirection;

            // Seam deflection
            if (_isPushingWall && _wallNormals.Count > 0)
            {
                effectiveMoveDir = DeflectAlongWalls(effectiveMoveDir);
            }

            if (isWalkableSlope)
            {
                Vector3 moveOnSlope = Vector3.ProjectOnPlane(effectiveMoveDir, _floorNormal).normalized;
                Vector3 targetHorizontalVel = icoHorizVel + moveOnSlope * (moveInput.magnitude * _moveSpeed);
                Vector3 horizDifference = targetHorizontalVel - currentHorizontalVel;
                Vector3 moveForce = horizDifference * _acceleration;

                _rigidbody.AddForce(new Vector3(moveForce.x, moveOnSlope.y * _acceleration * 0.5f, moveForce.z), ForceMode.Acceleration);
            }
            else
            {
                Vector3 targetHorizontalVel = icoHorizVel + effectiveMoveDir * (moveInput.magnitude * _moveSpeed);
                Vector3 relCurrent = currentHorizontalVel - icoHorizVel;
                Vector3 relTarget = effectiveMoveDir * (moveInput.magnitude * _moveSpeed);

                float airAccel = _acceleration * Mathf.Max(1.0f, _airControl);
                if (Vector3.Dot(relCurrent, relTarget) < 0f)
                {
                    airAccel *= 1.5f;
                }

                Vector3 newHorizVel = Vector3.MoveTowards(currentHorizontalVel, targetHorizontalVel, airAccel * dt);
                _rigidbody.linearVelocity = new Vector3(newHorizVel.x, currentVelocity.y, newHorizVel.z);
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
            float ceilingSoftZone = 0.5f;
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

        public void ProcessCollision(Collision collision)
        {
            Rigidbody otherRb = collision.rigidbody ?? collision.gameObject.GetComponentInParent<Rigidbody>();
            if (otherRb == null) return;

            if (_icosahedronRigidbody == null && otherRb.GetComponent<IcosahedronController>() != null)
            {
                _icosahedronRigidbody = otherRb;
                _icoController = otherRb.GetComponent<IcosahedronController>();
            }

            if (otherRb != _icosahedronRigidbody) return;

            _lastIcoContactTime = Time.time;
            _hasFloorContact = false;
            _wallNormals.Clear();

            int contactCount = collision.contactCount;
            float bestFloorY = -1f;
            Vector3 bestFloorNormal = Vector3.up;

            for (int i = 0; i < contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);

                if (contact.normal.y >= 0.50f)
                {
                    _lastGroundedTime = Time.time;
                    if (contact.normal.y > bestFloorY)
                    {
                        bestFloorY = contact.normal.y;
                        bestFloorNormal = contact.normal;
                        _hasFloorContact = true;
                    }
                }

                if (contact.normal.y < 0.85f)
                {
                    bool isDuplicate = false;
                    for (int w = 0; w < _wallNormals.Count; w++)
                    {
                        if (Vector3.Dot(_wallNormals[w], contact.normal) > 0.92f)
                        {
                            isDuplicate = true;
                            break;
                        }
                    }

                    if (!isDuplicate && _wallNormals.Count < 4)
                    {
                        _wallNormals.Add(contact.normal);
                    }
                }
            }

            if (_hasFloorContact)
            {
                _floorNormal = bestFloorNormal.normalized;
            }
        }

        public void CheckWallImpactKick(Collision collision, Vector3 desiredDirection, Vector2 moveInput)
        {
            if (_icoController == null) return;
            if (moveInput.sqrMagnitude < 0.05f || desiredDirection.sqrMagnitude < 0.01f) return;

            Rigidbody otherRb = collision.rigidbody ?? collision.gameObject.GetComponentInParent<Rigidbody>();
            if (otherRb != _icosahedronRigidbody) return;

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < _minImpactSpeedForKick) return;

            int count = collision.contactCount;
            for (int i = 0; i < count; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                if (contact.normal.y < 0.65f)
                {
                    Vector3 hitDirection = -contact.normal;
                    if (Vector3.Dot(desiredDirection, hitDirection) > 0.25f)
                    {
                        Vector3 horizHit = new Vector3(hitDirection.x, 0f, hitDirection.z);
                        if (horizHit.sqrMagnitude > 0.01f)
                        {
                            Vector3 rollAxis = Vector3.Cross(Vector3.up, horizHit.normalized);
                            float kickImpulse = (impactSpeed - _minImpactSpeedForKick) * _wallImpactKickStrength;
                            _icoController.ApplyWallImpactKick(rollAxis, kickImpulse);
                            break;
                        }
                    }
                }
            }
        }

        public void RegisterWallPush(Vector3 desiredDirection, float pushDot)
        {
            _isPushingWall = true;
            _wallPushDot = Mathf.Clamp01(_wallPushDot + pushDot);
        }
    }
}
