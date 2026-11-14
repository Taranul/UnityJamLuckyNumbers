using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// HUD panel displaying which face is currently on top of the die.
    /// When rolling, displays yellow background with 'Rolling...'.
    /// When resting flat, displays only the top face number.
    /// </summary>
    public class DieHUD : MonoBehaviour
    {
        [Header("Target Controller")]
        [SerializeField] private IcosahedronController _controller;

        [Header("UI Elements")]
        [SerializeField] private Image _panelImage;
        [SerializeField] private Text _statusText;

        [Header("Appearance Colors")]
        [SerializeField] private Color _stoppedPanelColor = new Color(0.08f, 0.10f, 0.16f, 0.85f);
        [SerializeField] private Color _stoppedTextColor = Color.white;
        [SerializeField] private Color _rollingPanelColor = new Color(0.96f, 0.76f, 0.12f, 0.95f);
        [SerializeField] private Color _rollingTextColor = new Color(0.12f, 0.12f, 0.15f, 1.0f);

        [Inject]
        public void Construct(IcosahedronController controller)
        {
            _controller = controller;
        }

        private void Awake()
        {
            if (_controller == null)
            {
                _controller = FindFirstObjectByType<IcosahedronController>();
            }

            if (_panelImage == null)
            {
                _panelImage = GetComponent<Image>();
            }

            if (_statusText == null)
            {
                _statusText = GetComponentInChildren<Text>();
            }
        }

        private void Update()
        {
            UpdateDisplay();
        }

        public void UpdateDisplay()
        {
            if (_controller == null || _statusText == null) return;

            bool isActivelyRolling = (_controller.RollMotor != null && _controller.RollMotor.IsActivelyRolling);
            bool isMovingFast = (_controller.CurrentRollSpeed > 0.15f) || (_controller.CurrentTravelVelocity.sqrMagnitude > 0.08f);
            bool isRolling = !_controller.IsRestingFlat || isActivelyRolling || isMovingFast;

            if (isRolling)
            {
                if (_panelImage != null)
                {
                    _panelImage.color = _rollingPanelColor;
                }
                _statusText.color = _rollingTextColor;
                _statusText.text = "<b>Rolling...</b>";
            }
            else
            {
                if (_panelImage != null)
                {
                    _panelImage.color = _stoppedPanelColor;
                }
                _statusText.color = _stoppedTextColor;
                _statusText.text = $"<b>Top Face: {_controller.CurrentTopFaceNumber}</b>";
            }
        }
    }
}
