using UnityEngine;
using UnityEngine.InputSystem;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Reads and normalizes player input from Unity Input System actions or fallback keyboard inputs.
    /// </summary>
    public class DieInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionReference _moveActionReference;

        public Vector2 MoveInput => _inputBlocked ? Vector2.zero : _moveInput;
        public bool HasMoveInput => !_inputBlocked && _moveInput.sqrMagnitude > 0.001f;
        public bool InputBlocked
        {
            get => _inputBlocked;
            set
            {
                _inputBlocked = value;
                if (_inputBlocked) _moveInput = Vector2.zero;
            }
        }

        private bool _inputBlocked;
        private InputAction _fallbackMoveAction;
        private Vector2 _moveInput;

        private void Awake()
        {
            if (_moveActionReference == null)
            {
                _fallbackMoveAction = new InputAction("Move", InputActionType.Value);
                _fallbackMoveAction.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/w")
                    .With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a")
                    .With("Right", "<Keyboard>/d");
            }
        }

        private void OnEnable()
        {
            if (_moveActionReference != null && _moveActionReference.action != null)
            {
                _moveActionReference.action.Enable();
            }

            _fallbackMoveAction?.Enable();
        }

        private void OnDisable()
        {
            if (_moveActionReference != null && _moveActionReference.action != null)
            {
                _moveActionReference.action.Disable();
            }

            _fallbackMoveAction?.Disable();
        }

        private void OnDestroy()
        {
            _fallbackMoveAction?.Dispose();
        }

        private void Update()
        {
            ReadInput();
        }

        private void ReadInput()
        {
            if (_inputBlocked)
            {
                _moveInput = Vector2.zero;
                return;
            }

            if (_moveActionReference != null && _moveActionReference.action != null)
            {
                _moveInput = _moveActionReference.action.ReadValue<Vector2>();
            }
            else if (_fallbackMoveAction != null)
            {
                _moveInput = _fallbackMoveAction.ReadValue<Vector2>();
            }
            else
            {
                Keyboard kb = Keyboard.current;
                Vector2 kbInput = Vector2.zero;
                if (kb != null)
                {
                    if (kb.wKey.isPressed) kbInput.y += 1f;
                    if (kb.sKey.isPressed) kbInput.y -= 1f;
                    if (kb.aKey.isPressed) kbInput.x -= 1f;
                    if (kb.dKey.isPressed) kbInput.x += 1f;
                }
                _moveInput = kbInput;
            }

            _moveInput = Vector2.ClampMagnitude(_moveInput, 1.0f);
            if (_moveInput.sqrMagnitude < 0.0025f)
            {
                _moveInput = Vector2.zero;
            }
        }

        /// <summary>
        /// Projects 2D move input onto the horizontal plane defined by camera orientation.
        /// </summary>
        public Vector3 GetCameraRelativeDirection(Transform cameraTransform)
        {
            if (!HasMoveInput) return Vector3.zero;

            Vector3 camForward = Vector3.forward;
            Vector3 camRight = Vector3.right;

            if (cameraTransform != null)
            {
                camForward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                camRight = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            }

            return (camForward * _moveInput.y + camRight * _moveInput.x).normalized;
        }
    }
}
