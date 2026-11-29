using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using VContainer;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Manages the semi-transparent overlay menu, sound loud bar (slider),
    /// Play and Start Again buttons, pause button, and countdown UI.
    /// Exposes events so managers can subscribe without circular dependencies.
    /// </summary>
    public class GameMenuUI : MonoBehaviour
    {
        public event Action PlayRequested;
        public event Action StartAgainRequested;
        public event Action PauseRequested;
        public event Action MenuRequested;

        [Header("Soundtrack Manager")]
        [SerializeField] private SoundtrackManager _soundtrackManager;

        [Header("Menu Overlay")]
        [SerializeField] private GameObject _menuPanel;
        [SerializeField] private Text _playButtonText;
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _startAgainButton;
        [SerializeField] private Slider _volumeSlider;
        [SerializeField] private Text _volumeText;

        [Header("Countdown UI")]
        [SerializeField] private GameObject _countdownPanel;
        [SerializeField] private Text _countdownText;
        [SerializeField] private Text _countdownTargetText;
        [SerializeField] private Text _countdownSubText;

        [Header("Game Over UI")]
        [SerializeField] private GameObject _gameOverPanel;
        [SerializeField] private Text _gameOverTitleText;
        [SerializeField] private Text _gameOverSubtitleText;
        [SerializeField] private Text _gameOverTargetBadgeText;
        [SerializeField] private Text _gameOverRolledBadgeText;
        [SerializeField] private Button _gameOverPlayAgainButton;
        [SerializeField] private Button _gameOverMenuButton;

        [Header("In-Game HUD Pause Button")]
        [SerializeField] private Button _hudPauseButton;

        [Inject]
        public void Construct(SoundtrackManager soundtrackManager)
        {
            _soundtrackManager = soundtrackManager;
        }

        private void Awake()
        {
            EnsureEventSystem();

            if (_soundtrackManager == null)
            {
                _soundtrackManager = FindFirstObjectByType<SoundtrackManager>();
            }

            if (_menuPanel == null || _countdownPanel == null)
            {
                BuildUIHierarchy();
            }

            BindListeners();
        }

        private void EnsureEventSystem()
        {
            EventSystem es = FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }
            else if (es.GetComponent<InputSystemUIInputModule>() == null && es.GetComponent<StandaloneInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BindListeners()
        {
            if (_playButton != null)
            {
                _playButton.onClick.RemoveAllListeners();
                _playButton.onClick.AddListener(OnPlayClicked);
            }

            if (_startAgainButton != null)
            {
                _startAgainButton.onClick.RemoveAllListeners();
                _startAgainButton.onClick.AddListener(OnStartAgainClicked);
            }

            if (_volumeSlider != null)
            {
                float currentVol = _soundtrackManager != null ? _soundtrackManager.CurrentVolume : 0.8f;
                _volumeSlider.value = currentVol;
                UpdateVolumeLabel(currentVol);

                _volumeSlider.onValueChanged.RemoveAllListeners();
                _volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }

            if (_hudPauseButton != null)
            {
                _hudPauseButton.onClick.RemoveAllListeners();
                _hudPauseButton.onClick.AddListener(OnHudPauseClicked);
            }

            if (_gameOverPlayAgainButton != null)
            {
                _gameOverPlayAgainButton.onClick.RemoveAllListeners();
                _gameOverPlayAgainButton.onClick.AddListener(OnGameOverPlayAgainClicked);
            }

            if (_gameOverMenuButton != null)
            {
                _gameOverMenuButton.onClick.RemoveAllListeners();
                _gameOverMenuButton.onClick.AddListener(OnGameOverMenuClicked);
            }
        }

        private void OnPlayClicked()
        {
            PlayRequested?.Invoke();
        }

        private void OnStartAgainClicked()
        {
            StartAgainRequested?.Invoke();
        }

        private void OnGameOverPlayAgainClicked()
        {
            HideGameOver();
            StartAgainRequested?.Invoke();
        }

        private void OnGameOverMenuClicked()
        {
            HideGameOver();
            MenuRequested?.Invoke();
        }

        private void OnVolumeChanged(float value)
        {
            if (_soundtrackManager != null)
            {
                _soundtrackManager.SetVolume(value);
            }
            UpdateVolumeLabel(value);
        }

        private void OnHudPauseClicked()
        {
            PauseRequested?.Invoke();
        }

        private void UpdateVolumeLabel(float value)
        {
            if (_volumeText != null)
            {
                int pct = Mathf.RoundToInt(value * 100f);
                _volumeText.text = $"SOUND VOLUME: {pct}%";
            }
        }

        public void ShowMenu(bool isResume)
        {
            HideGameOver();

            if (_menuPanel != null)
            {
                _menuPanel.SetActive(true);
            }

            if (_playButtonText != null)
            {
                _playButtonText.text = isResume ? "RESUME" : "PLAY";
            }

            if (_hudPauseButton != null)
            {
                _hudPauseButton.gameObject.SetActive(false);
            }

            if (_volumeSlider != null && _soundtrackManager != null)
            {
                _volumeSlider.value = _soundtrackManager.CurrentVolume;
                UpdateVolumeLabel(_soundtrackManager.CurrentVolume);
            }
        }

        public void HideMenu()
        {
            if (_menuPanel != null)
            {
                _menuPanel.SetActive(false);
            }

            if (_hudPauseButton != null)
            {
                _hudPauseButton.gameObject.SetActive(true);
            }
        }

        public void ShowCountdown(string countText, int targetNumber = 0)
        {
            HideGameOver();
            HideMenu();

            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(true);
            }

            if (_countdownText != null)
            {
                _countdownText.text = countText;
            }

            if (_countdownTargetText != null && targetNumber > 0)
            {
                _countdownTargetText.text = $"TARGET: {targetNumber}";
            }

            if (_countdownSubText != null && targetNumber > 0)
            {
                _countdownSubText.text = $"Roll the die and make it stop on {targetNumber}!";
            }

            if (_hudPauseButton != null)
            {
                _hudPauseButton.gameObject.SetActive(false);
            }
        }

        public void HideCountdown()
        {
            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(false);
            }

            if (_hudPauseButton != null)
            {
                _hudPauseButton.gameObject.SetActive(true);
            }
        }

        public void ShowGameOver(bool won, int rolledNumber, int targetNumber)
        {
            HideMenu();
            HideCountdown();

            if (_gameOverPanel != null)
            {
                _gameOverPanel.SetActive(true);
            }

            if (_gameOverTitleText != null)
            {
                _gameOverTitleText.text = won ? "★ YOU WON! ★" : "GAME OVER";
                _gameOverTitleText.color = won ? new Color(0.28f, 0.95f, 0.45f) : new Color(0.96f, 0.28f, 0.28f);
            }

            if (_gameOverSubtitleText != null)
            {
                _gameOverSubtitleText.text = won
                    ? $"Lucky Roll! You hit target {targetNumber}!"
                    : $"The die stopped on {rolledNumber}, but target was {targetNumber}.";
                _gameOverSubtitleText.color = won ? new Color(1.0f, 0.90f, 0.35f) : new Color(0.78f, 0.84f, 0.92f);
            }

            if (_gameOverTargetBadgeText != null)
            {
                _gameOverTargetBadgeText.text = $"TARGET\n<b>{targetNumber}</b>";
            }

            if (_gameOverRolledBadgeText != null)
            {
                _gameOverRolledBadgeText.text = $"ROLLED\n<b>{rolledNumber}</b>";
                _gameOverRolledBadgeText.color = won ? new Color(0.35f, 1.0f, 0.55f) : new Color(1.0f, 0.42f, 0.42f);
            }

            if (_hudPauseButton != null)
            {
                _hudPauseButton.gameObject.SetActive(false);
            }
        }

        public void HideGameOver()
        {
            if (_gameOverPanel != null)
            {
                _gameOverPanel.SetActive(false);
            }
        }

        [ContextMenu("Build UI Hierarchy")]
        public void BuildUIHierarchy()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                canvas = GetComponent<Canvas>();
            }

            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 50;

                CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;

                gameObject.AddComponent<GraphicRaycaster>();
            }

            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (defaultFont == null)
            {
                defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            if (defaultFont == null)
            {
                try
                {
                    defaultFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
                }
                catch
                {
                    // Fallback
                }
            }

            Transform rootTransform = canvas.transform;

            // 1. Semi-transparent Menu Overlay
            GameObject menuObj = CreateUIObject("MenuOverlayPanel", rootTransform);
            RectTransform menuRt = menuObj.GetComponent<RectTransform>();
            menuRt.anchorMin = Vector2.zero;
            menuRt.anchorMax = Vector2.one;
            menuRt.sizeDelta = Vector2.zero;
            menuRt.anchoredPosition = Vector2.zero;

            Image menuBg = menuObj.GetComponent<Image>() ?? menuObj.AddComponent<Image>();
            // Half-transparent dark backdrop over gameplay
            menuBg.color = new Color(0.04f, 0.06f, 0.12f, 0.78f);
            menuBg.raycastTarget = true;
            _menuPanel = menuObj;

            // Inner Menu Card
            GameObject cardObj = CreateUIObject("MenuCard", menuObj.transform);
            RectTransform cardRt = cardObj.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(560f, 480f);
            cardRt.anchoredPosition = Vector2.zero;

            Image cardBg = cardObj.GetComponent<Image>() ?? cardObj.AddComponent<Image>();
            cardBg.color = new Color(0.09f, 0.12f, 0.20f, 0.92f);

            // Title
            CreateTextElement(cardObj.transform, "TitleText", "LUCKY NUMBERS", 46, FontStyle.Bold,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(500f, 65f),
                new Color(0.98f, 0.92f, 0.45f), defaultFont);

            // Subtitle
            CreateTextElement(cardObj.transform, "SubtitleText", "Roll the die from the inside!\n[W, A, S, D] to Move / Push | [SPACE] to Toss", 17, FontStyle.Normal,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -125f), new Vector2(500f, 45f),
                new Color(0.75f, 0.82f, 0.92f), defaultFont);

            // Play Button
            GameObject playBtnObj = CreateButtonElement(cardObj.transform, "PlayButton", "PLAY", 26,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -195f), new Vector2(340f, 58f),
                new Color(0.18f, 0.55f, 0.35f, 1f), defaultFont, out Text playTxt);
            _playButton = playBtnObj.GetComponent<Button>();
            _playButtonText = playTxt;

            // Start Again Button
            GameObject startAgainBtnObj = CreateButtonElement(cardObj.transform, "StartAgainButton", "START AGAIN", 22,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(340f, 52f),
                new Color(0.25f, 0.35f, 0.52f, 1f), defaultFont, out Text _);
            _startAgainButton = startAgainBtnObj.GetComponent<Button>();

            // Sound Loud Bar (Volume Slider) Label
            GameObject volLabelObj = CreateTextElement(cardObj.transform, "VolumeLabel", "SOUND VOLUME: 80%", 18, FontStyle.Bold,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -345f), new Vector2(400f, 30f),
                Color.white, defaultFont);
            _volumeText = volLabelObj.GetComponent<Text>();

            // Sound Loud Bar Slider
            GameObject sliderObj = CreateSliderElement(cardObj.transform, "VolumeSlider",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -385f), new Vector2(340f, 26f));
            _volumeSlider = sliderObj.GetComponent<Slider>();

            // 2. Countdown Panel
            GameObject cdObj = CreateUIObject("CountdownPanel", rootTransform);
            RectTransform cdRt = cdObj.GetComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(0.5f, 0.5f);
            cdRt.anchorMax = new Vector2(0.5f, 0.5f);
            cdRt.pivot = new Vector2(0.5f, 0.5f);
            cdRt.sizeDelta = new Vector2(560f, 360f);
            cdRt.anchoredPosition = Vector2.zero;

            Image cdBg = cdObj.GetComponent<Image>() ?? cdObj.AddComponent<Image>();
            cdBg.color = new Color(0.05f, 0.08f, 0.16f, 0.94f);

            CreateTextElement(cdObj.transform, "MissionTitle", "YOUR LUCKY TARGET NUMBER", 20, FontStyle.Bold,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(500f, 32f),
                new Color(0.55f, 0.78f, 1.0f), defaultFont);

            GameObject targetTxtObj = CreateTextElement(cdObj.transform, "TargetNumberText", "TARGET: 20", 44, FontStyle.Bold,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(500f, 55f),
                new Color(1f, 0.86f, 0.2f), defaultFont);
            _countdownTargetText = targetTxtObj.GetComponent<Text>();

            GameObject subTxtObj = CreateTextElement(cdObj.transform, "InstructionText", "Roll the die and make it stop on this number to win!", 17, FontStyle.Normal,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(500f, 30f),
                new Color(0.80f, 0.86f, 0.94f), defaultFont);
            _countdownSubText = subTxtObj.GetComponent<Text>();

            GameObject cdTxtObj = CreateTextElement(cdObj.transform, "CountdownText", "3", 88, FontStyle.Bold,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 85f), new Vector2(250f, 100f),
                new Color(1f, 0.88f, 0.2f), defaultFont);
            _countdownText = cdTxtObj.GetComponent<Text>();
            _countdownPanel = cdObj;
            _countdownPanel.SetActive(false);

            // 3. Game Over Panel
            GameObject goObj = CreateUIObject("GameOverPanel", rootTransform);
            RectTransform goRt = goObj.GetComponent<RectTransform>();
            goRt.anchorMin = Vector2.zero;
            goRt.anchorMax = Vector2.one;
            goRt.sizeDelta = Vector2.zero;
            goRt.anchoredPosition = Vector2.zero;

            Image goBg = goObj.GetComponent<Image>() ?? goObj.AddComponent<Image>();
            goBg.color = new Color(0.04f, 0.06f, 0.12f, 0.85f);
            goBg.raycastTarget = true;
            _gameOverPanel = goObj;

            GameObject goCard = CreateUIObject("GameOverCard", goObj.transform);
            RectTransform goCardRt = goCard.GetComponent<RectTransform>();
            goCardRt.anchorMin = new Vector2(0.5f, 0.5f);
            goCardRt.anchorMax = new Vector2(0.5f, 0.5f);
            goCardRt.pivot = new Vector2(0.5f, 0.5f);
            goCardRt.sizeDelta = new Vector2(600f, 480f);
            goCardRt.anchoredPosition = Vector2.zero;

            Image goCardBg = goCard.GetComponent<Image>() ?? goCard.AddComponent<Image>();
            goCardBg.color = new Color(0.08f, 0.11f, 0.20f, 0.96f);

            GameObject goTitleObj = CreateTextElement(goCard.transform, "TitleText", "★ YOU WON! ★", 48, FontStyle.Bold,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(540f, 60f),
                new Color(0.28f, 0.95f, 0.45f), defaultFont);
            _gameOverTitleText = goTitleObj.GetComponent<Text>();

            GameObject goSubObj = CreateTextElement(goCard.transform, "SubtitleText", "Awesome roll! You hit the target number!", 18, FontStyle.Normal,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -115f), new Vector2(540f, 35f),
                new Color(0.85f, 0.90f, 0.98f), defaultFont);
            _gameOverSubtitleText = goSubObj.GetComponent<Text>();

            // Comparison Badges Container
            GameObject badgesObj = CreateUIObject("BadgesContainer", goCard.transform);
            RectTransform badgesRt = badgesObj.GetComponent<RectTransform>();
            badgesRt.anchorMin = new Vector2(0.5f, 1f);
            badgesRt.anchorMax = new Vector2(0.5f, 1f);
            badgesRt.pivot = new Vector2(0.5f, 0.5f);
            badgesRt.sizeDelta = new Vector2(460f, 95f);
            badgesRt.anchoredPosition = new Vector2(0f, -195f);

            // Left Badge: Target
            GameObject targetBadgeObj = CreateUIObject("TargetBadge", badgesObj.transform);
            RectTransform targetBadgeRt = targetBadgeObj.GetComponent<RectTransform>();
            targetBadgeRt.anchorMin = new Vector2(0f, 0.5f);
            targetBadgeRt.anchorMax = new Vector2(0f, 0.5f);
            targetBadgeRt.pivot = new Vector2(0f, 0.5f);
            targetBadgeRt.sizeDelta = new Vector2(215f, 90f);
            targetBadgeRt.anchoredPosition = Vector2.zero;
            Image targetBadgeBg = targetBadgeObj.GetComponent<Image>() ?? targetBadgeObj.AddComponent<Image>();
            targetBadgeBg.color = new Color(0.12f, 0.16f, 0.28f, 0.9f);

            GameObject targetBadgeTxtObj = CreateTextElement(targetBadgeObj.transform, "Text", "TARGET\n<b>20</b>", 22, FontStyle.Normal,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(1f, 0.85f, 0.2f), defaultFont);
            _gameOverTargetBadgeText = targetBadgeTxtObj.GetComponent<Text>();

            // Right Badge: Rolled
            GameObject rolledBadgeObj = CreateUIObject("RolledBadge", badgesObj.transform);
            RectTransform rolledBadgeRt = rolledBadgeObj.GetComponent<RectTransform>();
            rolledBadgeRt.anchorMin = new Vector2(1f, 0.5f);
            rolledBadgeRt.anchorMax = new Vector2(1f, 0.5f);
            rolledBadgeRt.pivot = new Vector2(1f, 0.5f);
            rolledBadgeRt.sizeDelta = new Vector2(215f, 90f);
            rolledBadgeRt.anchoredPosition = Vector2.zero;
            Image rolledBadgeBg = rolledBadgeObj.GetComponent<Image>() ?? rolledBadgeObj.AddComponent<Image>();
            rolledBadgeBg.color = new Color(0.12f, 0.16f, 0.28f, 0.9f);

            GameObject rolledBadgeTxtObj = CreateTextElement(rolledBadgeObj.transform, "Text", "ROLLED\n<b>20</b>", 22, FontStyle.Normal,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.35f, 1.0f, 0.55f), defaultFont);
            _gameOverRolledBadgeText = rolledBadgeTxtObj.GetComponent<Text>();

            // Play Again Button
            GameObject goPlayAgainBtnObj = CreateButtonElement(goCard.transform, "PlayAgainButton", "PLAY AGAIN", 24,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(340f, 54f),
                new Color(0.18f, 0.60f, 0.35f, 1f), defaultFont, out Text _);
            _gameOverPlayAgainButton = goPlayAgainBtnObj.GetComponent<Button>();

            // Main Menu Button
            GameObject goMenuBtnObj = CreateButtonElement(goCard.transform, "MainMenuButton", "MAIN MENU", 20,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 45f), new Vector2(340f, 46f),
                new Color(0.24f, 0.32f, 0.48f, 1f), defaultFont, out Text _);
            _gameOverMenuButton = goMenuBtnObj.GetComponent<Button>();

            _gameOverPanel.SetActive(false);

            // 4. HUD Pause Button (top right)
            GameObject pauseBtnObj = CreateUIObject("HudPauseButton", rootTransform);
            RectTransform pauseRt = pauseBtnObj.GetComponent<RectTransform>();
            pauseRt.anchorMin = new Vector2(1f, 1f);
            pauseRt.anchorMax = new Vector2(1f, 1f);
            pauseRt.pivot = new Vector2(1f, 1f);
            pauseRt.sizeDelta = new Vector2(110f, 44f);
            pauseRt.anchoredPosition = new Vector2(-25f, -25f);

            Image pauseBg = pauseBtnObj.GetComponent<Image>() ?? pauseBtnObj.AddComponent<Image>();
            pauseBg.color = new Color(0.12f, 0.16f, 0.24f, 0.85f);

            Button pauseBtn = pauseBtnObj.GetComponent<Button>() ?? pauseBtnObj.AddComponent<Button>();
            _hudPauseButton = pauseBtn;

            CreateTextElement(pauseBtnObj.transform, "Text", "❚❚ Menu", 18, FontStyle.Bold,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                Color.white, defaultFont);
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            Transform existing = (parent != null) ? parent.Find(name) : null;
            if (existing != null)
            {
                RectTransform existingRt = existing.GetComponent<RectTransform>();
                if (existingRt != null)
                {
                    return existing.gameObject;
                }

                if (Application.isPlaying)
                {
                    Destroy(existing.gameObject);
                }
                else
                {
                    DestroyImmediate(existing.gameObject);
                }
            }

            GameObject obj = new GameObject(name, typeof(RectTransform));
            if (parent != null)
            {
                obj.transform.SetParent(parent, false);
            }
            return obj;
        }

        private GameObject CreateTextElement(Transform parent, string name, string text, int fontSize, FontStyle style,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color color, Font font)
        {
            GameObject obj = CreateUIObject(name, parent);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Text txt = obj.GetComponent<Text>() ?? obj.AddComponent<Text>();
            if (font != null)
            {
                txt.font = font;
            }
            txt.text = text;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.raycastTarget = false;

            return obj;
        }

        private GameObject CreateButtonElement(Transform parent, string name, string label, int fontSize,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta,
            Color normalColor, Font font, out Text buttonText)
        {
            GameObject btnObj = CreateUIObject(name, parent);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = btnObj.GetComponent<Image>() ?? btnObj.AddComponent<Image>();
            img.color = normalColor;

            Button btn = btnObj.GetComponent<Button>() ?? btnObj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = normalColor;
            cb.highlightedColor = normalColor * 1.2f;
            cb.pressedColor = normalColor * 0.8f;
            btn.colors = cb;

            GameObject textObj = CreateTextElement(btnObj.transform, "Text", label, fontSize, FontStyle.Bold,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.white, font);
            buttonText = textObj.GetComponent<Text>();

            return btnObj;
        }

        private GameObject CreateSliderElement(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            GameObject sliderObj = CreateUIObject(name, parent);
            RectTransform rt = sliderObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Slider slider = sliderObj.GetComponent<Slider>() ?? sliderObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;

            // Background
            GameObject bgObj = CreateUIObject("Background", sliderObj.transform);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.sizeDelta = Vector2.zero;
            bgRt.anchoredPosition = Vector2.zero;

            Image bgImg = bgObj.GetComponent<Image>() ?? bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.18f, 0.22f, 0.32f, 1f);

            // Fill Area
            GameObject faObj = CreateUIObject("Fill Area", sliderObj.transform);
            RectTransform faRt = faObj.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.sizeDelta = Vector2.zero;
            faRt.anchoredPosition = Vector2.zero;

            // Fill
            GameObject fillObj = CreateUIObject("Fill", faObj.transform);
            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.sizeDelta = Vector2.zero;

            Image fillImg = fillObj.GetComponent<Image>() ?? fillObj.AddComponent<Image>();
            fillImg.color = new Color(0.35f, 0.72f, 0.95f, 1f);

            // Handle Slide Area
            GameObject haObj = CreateUIObject("Handle Slide Area", sliderObj.transform);
            RectTransform haRt = haObj.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.sizeDelta = Vector2.zero;

            // Handle
            GameObject handleObj = CreateUIObject("Handle", haObj.transform);
            RectTransform handleRt = handleObj.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(26f, 26f);

            Image handleImg = handleObj.GetComponent<Image>() ?? handleObj.AddComponent<Image>();
            handleImg.color = Color.white;

            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;

            return sliderObj;
        }
    }
}
