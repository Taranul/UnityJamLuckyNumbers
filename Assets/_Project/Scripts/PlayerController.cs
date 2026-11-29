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

        [Header("Visual Model")]
        [SerializeField] private GameObject _characterModel;
        [SerializeField] private Material _characterMaterial;
        [SerializeField] private float _characterScale = 2.0f;
        [SerializeField] private RuntimeAnimatorController _animatorController;
        [SerializeField] private float _animationDampTime = 0.1f;

        public InteriorPlayerMotor Motor => _motor;
        public DieInputReader InputReader => _inputReader;
        public Rigidbody IcosahedronRigidbody => _icosahedronRigidbody;
        public GameObject CharacterModel => _characterModel;
        public Animator CharacterAnimator => _characterAnimator;

        private static readonly int SpeedParamHash = Animator.StringToHash("Speed");

        private IcosahedronController _icoController;
        private DiePlayerCoordinator _coordinator;
        private Rigidbody _rigidbody;
        private Animator _characterAnimator;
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
            EnsureVisualModel();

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

        private void EnsureVisualModel()
        {
            // Hide primitive capsule mesh so only the 3D character model is visible
            if (TryGetComponent<MeshRenderer>(out var capsuleRenderer))
            {
                capsuleRenderer.enabled = false;
            }

            float scale = Mathf.Max(0.1f, _characterScale);
            float capsuleHalfHeight = TryGetComponent<CapsuleCollider>(out var capsuleCollider)
                ? capsuleCollider.height * 0.5f
                : scale;

            if (_characterModel == null)
            {
                Transform childModel = transform.Find("CharacterModel") ?? transform.Find("GJ_Character_Humanoid_Merged") ?? transform.Find("GJ_Character_Humanoid");
                if (childModel != null)
                {
                    _characterModel = childModel.gameObject;
                }
                else
                {
                    GameObject prefab = Resources.Load<GameObject>("CharacterModel");
                    if (prefab != null)
                    {
                        _characterModel = Instantiate(prefab, transform);
                        _characterModel.name = "CharacterModel";
                        _characterModel.transform.localRotation = Quaternion.identity;
                    }
                }
            }

            if (_characterMaterial == null)
            {
                _characterMaterial = Resources.Load<Material>("GJ_Character_Lit");
            }

            if (_animatorController == null)
            {
                _animatorController = Resources.Load<RuntimeAnimatorController>("CharacterAnimatorController");
            }

            if (_characterModel != null)
            {
                _characterModel.transform.localPosition = new Vector3(0f, -capsuleHalfHeight, 0f);
                _characterModel.transform.localScale = Vector3.one * scale;

                _characterAnimator = _characterModel.GetComponent<Animator>()
                    ?? _characterModel.GetComponentInChildren<Animator>(true);
                if (_characterAnimator != null)
                {
                    _characterAnimator.enabled = true;
                    _characterAnimator.applyRootMotion = false;
                    if (_animatorController != null)
                    {
                        _characterAnimator.runtimeAnimatorController = _animatorController;
                    }
                }

                if (_characterMaterial != null)
                {
                    Renderer[] renderers = _characterModel.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        renderers[i].sharedMaterial = _characterMaterial;
                    }
                }
            }
        }

        private void OnValidate()
        {
            EnsureComponents();
        }

        private void EnsureComponents()
        {
            if (_rigidbody == null) _rigidbody = GetComponent<Rigidbody>();
            if (_motor == null) _motor = GetComponent<InteriorPlayerMotor>() ?? gameObject.AddComponent<InteriorPlayerMotor>();
            if (_inputReader == null) _inputReader = GetComponent<DieInputReader>() ?? gameObject.AddComponent<DieInputReader>();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            UpdateAnimation(Time.deltaTime);
        }

        private void UpdateAnimation(float dt)
        {
            if (_characterAnimator == null || !_characterAnimator.enabled || _characterAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            float targetAnimSpeed = 0f;
            if (_motor != null && _inputReader != null)
            {
                Vector2 moveInput = _inputReader.MoveInput;
                float inputMag = moveInput.magnitude;

                if (_rigidbody != null)
                {
                    Vector3 refVel = Vector3.zero;
                    if (_icosahedronRigidbody != null)
                    {
                        refVel = _motor.IsContacting
                            ? _icosahedronRigidbody.GetPointVelocity(transform.position)
                            : _icosahedronRigidbody.linearVelocity;
                    }

                    Vector3 relVel = _rigidbody.linearVelocity - refVel;
                    Vector3 horizRelVel = new Vector3(relVel.x, 0f, relVel.z);
                    float maxSpeed = Mathf.Max(0.1f, _motor.MoveSpeed);
                    float normalizedVel = Mathf.Clamp01(horizRelVel.magnitude / maxSpeed);

                    if (inputMag > 0.01f)
                    {
                        float minEffortSpeed = _motor.IsPushingWall ? 0.55f * inputMag : 0.35f * inputMag;
                        targetAnimSpeed = Mathf.Max(normalizedVel, minEffortSpeed);
                    }
                    else
                    {
                        targetAnimSpeed = normalizedVel > 0.08f ? normalizedVel : 0f;
                    }
                }
                else
                {
                    targetAnimSpeed = inputMag;
                }
            }

            _characterAnimator.SetFloat(SpeedParamHash, targetAnimSpeed, _animationDampTime, dt);
        }

        private void FixedUpdate()
        {
            if (_motor == null || _inputReader == null) return;

            float dt = Time.fixedDeltaTime;
            Vector2 moveInput = _inputReader.MoveInput;
            _desiredDirection = _inputReader.GetCameraRelativeDirection(_cameraTransform);

            _motor.StepLocomotion(moveInput, _desiredDirection, dt);

            if (_characterModel != null && _desiredDirection.sqrMagnitude > 0.01f)
            {
                Vector3 flatDir = new Vector3(_desiredDirection.x, 0f, _desiredDirection.z).normalized;
                if (flatDir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(flatDir, Vector3.up);
                    _characterModel.transform.rotation = Quaternion.Slerp(_characterModel.transform.rotation, targetRot, 14f * dt);
                }
            }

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
            if (_characterModel != null)
            {
                _characterModel.transform.localRotation = Quaternion.identity;
            }
            if (_characterAnimator != null)
            {
                _characterAnimator.SetFloat(SpeedParamHash, 0f);
            }
        }
    }
}
