using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// HUD displaying the value of the highlighted opposite face in large font,
    /// alongside a rolling status banner that turns yellow with 'Rolling...' while rolling,
    /// and displays no text when the die has stopped.
    /// </summary>
    public class DieHUD : MonoBehaviour
    {
        [Header("Target Controller & Game Flow")]
        [SerializeField] private IcosahedronController _controller;
        [SerializeField] private GameManager _gameManager;

        [Header("Rolling Status Banner")]
        [SerializeField] private Image _panelImage;
        [SerializeField] private Text _statusText;

        [Header("Target Goal Badge")]
        [SerializeField] private Image _targetBadge;
        [SerializeField] private Text _targetValueText;

        [Header("Opposite Face Value Badge (Large Font)")]
        [SerializeField] private Image _faceValueBadge;
        [SerializeField] private Text _faceValueText;
        [SerializeField] private Color _faceValueTextColor = new Color(1.0f, 0.90f, 0.30f, 1.0f);

        [Header("Appearance Colors")]
        [SerializeField] private Color _stoppedPanelColor = new Color(0.08f, 0.10f, 0.16f, 0.85f);
        [SerializeField] private Color _stoppedTextColor = Color.white;
        [SerializeField] private Color _rollingPanelColor = new Color(0.96f, 0.76f, 0.12f, 0.95f);
        [SerializeField] private Color _rollingTextColor = new Color(0.12f, 0.12f, 0.15f, 1.0f);

        [Inject]
        public void Construct(IcosahedronController controller, GameManager gameManager = null)
        {
            _controller = controller;
            _gameManager = gameManager;
        }

        private void Awake()
        {
            if (_controller == null)
            {
                _controller = FindFirstObjectByType<IcosahedronController>();
            }

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

            if (_panelImage == null)
            {
                _panelImage = GetComponent<Image>();
            }

            if (_statusText == null)
            {
                _statusText = GetComponentInChildren<Text>();
            }

            EnsureFaceBadge();
        }

        public void EnsureFaceBadge()
        {
            Transform parentTransform = transform.parent;
            if (parentTransform == null) return;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font == null)
            {
                try
                {
                    font = Font.CreateDynamicFontFromOSFont("Arial", 16);
                }
                catch
                {
                    // Fallback
                }
            }

            // 1. Target Number Goal Badge
            Transform existingTarget = parentTransform.Find("TargetBadge");
            GameObject targetObj = (existingTarget != null)
                ? existingTarget.gameObject
                : new GameObject("TargetBadge", typeof(RectTransform));
            targetObj.transform.SetParent(parentTransform, false);

            RectTransform targetRt = targetObj.GetComponent<RectTransform>();
            targetRt.anchorMin = new Vector2(0.5f, 1f);
            targetRt.anchorMax = new Vector2(0.5f, 1f);
            targetRt.pivot = new Vector2(0.5f, 1f);
            targetRt.anchoredPosition = new Vector2(-225f, -25f);
            targetRt.sizeDelta = new Vector2(115f, 65f);

            _targetBadge = targetObj.GetComponent<Image>() ?? targetObj.AddComponent<Image>();
            _targetBadge.color = new Color(0.08f, 0.10f, 0.18f, 0.92f);

            Transform targetLabelTrans = targetObj.transform.Find("Label");
            GameObject targetLabelObj = (targetLabelTrans != null) ? targetLabelTrans.gameObject : new GameObject("Label", typeof(RectTransform));
            targetLabelObj.transform.SetParent(targetObj.transform, false);
            RectTransform targetLabelRt = targetLabelObj.GetComponent<RectTransform>();
            targetLabelRt.anchorMin = new Vector2(0f, 0.5f);
            targetLabelRt.anchorMax = new Vector2(1f, 1f);
            targetLabelRt.anchoredPosition = new Vector2(0f, 4f);
            targetLabelRt.sizeDelta = new Vector2(0f, -8f);
            Text targetLabel = targetLabelObj.GetComponent<Text>() ?? targetLabelObj.AddComponent<Text>();
            if (font != null) targetLabel.font = font;
            targetLabel.fontSize = 11;
            targetLabel.fontStyle = FontStyle.Bold;
            targetLabel.alignment = TextAnchor.MiddleCenter;
            targetLabel.color = new Color(0.55f, 0.80f, 1.0f);
            targetLabel.text = "TARGET";
            targetLabel.raycastTarget = false;

            Transform targetValTrans = targetObj.transform.Find("Value");
            GameObject targetValObj = (targetValTrans != null) ? targetValTrans.gameObject : new GameObject("Value", typeof(RectTransform));
            targetValObj.transform.SetParent(targetObj.transform, false);
            RectTransform targetValRt = targetValObj.GetComponent<RectTransform>();
            targetValRt.anchorMin = new Vector2(0f, 0f);
            targetValRt.anchorMax = new Vector2(1f, 0.65f);
            targetValRt.anchoredPosition = new Vector2(0f, -2f);
            targetValRt.sizeDelta = new Vector2(0f, 0f);
            _targetValueText = targetValObj.GetComponent<Text>() ?? targetValObj.AddComponent<Text>();
            if (font != null) _targetValueText.font = font;
            _targetValueText.fontSize = 34;
            _targetValueText.fontStyle = FontStyle.Bold;
            _targetValueText.alignment = TextAnchor.MiddleCenter;
            _targetValueText.color = new Color(1.0f, 0.85f, 0.2f);
            _targetValueText.text = (_gameManager != null) ? _gameManager.TargetNumber.ToString() : "20";
            _targetValueText.raycastTarget = false;

            // 2. Opposite Face Value Badge
            Transform existingBadge = parentTransform.Find("FaceValueBadge");
            GameObject badgeObj = (existingBadge != null)
                ? existingBadge.gameObject
                : new GameObject("FaceValueBadge", typeof(RectTransform));
            badgeObj.transform.SetParent(parentTransform, false);

            RectTransform badgeRt = badgeObj.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.5f, 1f);
            badgeRt.anchorMax = new Vector2(0.5f, 1f);
            badgeRt.pivot = new Vector2(0.5f, 1f);
            badgeRt.anchoredPosition = new Vector2(-100f, -25f);
            badgeRt.sizeDelta = new Vector2(115f, 65f);

            _faceValueBadge = badgeObj.GetComponent<Image>() ?? badgeObj.AddComponent<Image>();
            _faceValueBadge.color = new Color(0.08f, 0.10f, 0.18f, 0.92f);

            Transform badgeLabelTrans = badgeObj.transform.Find("Label");
            GameObject badgeLabelObj = (badgeLabelTrans != null) ? badgeLabelTrans.gameObject : new GameObject("Label", typeof(RectTransform));
            badgeLabelObj.transform.SetParent(badgeObj.transform, false);
            RectTransform badgeLabelRt = badgeLabelObj.GetComponent<RectTransform>();
            badgeLabelRt.anchorMin = new Vector2(0f, 0.5f);
            badgeLabelRt.anchorMax = new Vector2(1f, 1f);
            badgeLabelRt.anchoredPosition = new Vector2(0f, 4f);
            badgeLabelRt.sizeDelta = new Vector2(0f, -8f);
            Text badgeLabel = badgeLabelObj.GetComponent<Text>() ?? badgeLabelObj.AddComponent<Text>();
            if (font != null) badgeLabel.font = font;
            badgeLabel.fontSize = 11;
            badgeLabel.fontStyle = FontStyle.Bold;
            badgeLabel.alignment = TextAnchor.MiddleCenter;
            badgeLabel.color = new Color(0.72f, 0.80f, 0.90f);
            badgeLabel.text = "TOP";
            badgeLabel.raycastTarget = false;

            Transform existingText = badgeObj.transform.Find("Text") ?? badgeObj.transform.Find("Value");
            GameObject textObj = (existingText != null) ? existingText.gameObject : new GameObject("Value", typeof(RectTransform));
            textObj.transform.SetParent(badgeObj.transform, false);

            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = new Vector2(0f, 0f);
            textRt.anchorMax = new Vector2(1f, 0.65f);
            textRt.anchoredPosition = new Vector2(0f, -2f);
            textRt.sizeDelta = new Vector2(0f, 0f);

            _faceValueText = textObj.GetComponent<Text>() ?? textObj.AddComponent<Text>();
            if (font != null) _faceValueText.font = font;
            _faceValueText.fontSize = 34;
            _faceValueText.fontStyle = FontStyle.Bold;
            _faceValueText.alignment = TextAnchor.MiddleCenter;
            _faceValueText.color = _faceValueTextColor;
            _faceValueText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _faceValueText.verticalOverflow = VerticalWrapMode.Overflow;
            _faceValueText.raycastTarget = false;

            // 3. Reposition the rolling banner adjacent to the badges
            RectTransform bannerRt = GetComponent<RectTransform>();
            if (bannerRt != null)
            {
                bannerRt.anchoredPosition = new Vector2(95f, -25f);
                bannerRt.sizeDelta = new Vector2(255f, 65f);
            }
        }

        private void Update()
        {
            UpdateDisplay();
        }

        public void UpdateDisplay()
        {
            if (_controller == null) return;

            if (_targetValueText != null && _gameManager != null)
            {
                _targetValueText.text = _gameManager.TargetNumber.ToString();
            }

            int faceVal = _controller.CurrentTopFaceNumber;
            if (_faceValueText != null)
            {
                _faceValueText.text = $"{faceVal}";
            }

            bool isRolling = _controller.IsRolling;

            if (isRolling)
            {
                if (_panelImage != null)
                {
                    _panelImage.color = _rollingPanelColor;
                }
                if (_statusText != null)
                {
                    _statusText.color = _rollingTextColor;
                    _statusText.text = "<b>Rolling...</b>";
                }
            }
            else
            {
                if (_panelImage != null)
                {
                    _panelImage.color = _stoppedPanelColor;
                }
                if (_statusText != null)
                {
                    _statusText.color = _stoppedTextColor;
                    _statusText.text = ""; // When stopped no text needed
                }
            }
        }
    }
}
