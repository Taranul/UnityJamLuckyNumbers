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
    /// Can automatically build UI elements if not wired in the scene.
    /// </summary>
    public class GameMenuUI : MonoBehaviour
    {
        [Header("Managers")]
        [SerializeField] private GameManager _gameManager;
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

        [Header("In-Game HUD Pause Button")]
        [SerializeField] private Button _hudPauseButton;

        [Inject]
        public void Construct(GameManager gameManager, SoundtrackManager soundtrackManager)
        {
            _gameManager = gameManager;
            _soundtrackManager = soundtrackManager;
        }

        private void Awake()
        {
            EnsureEventSystem();

            if (_gameManager == null)
            {
                _gameManager = FindFirstObjectByType<GameManager>();
            }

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
        }

        private void OnPlayClicked()
        {
            if (_gameManager != null)
            {
                _gameManager.PlayPressed();
            }
        }

        private void OnStartAgainClicked()
        {
            if (_gameManager != null)
            {
                _gameManager.StartAgainPressed();
            }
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
            if (_gameManager != null)
            {
                _gameManager.PauseGame();
            }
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

        public void ShowCountdown(string countText)
        {
            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(true);
            }

            if (_countdownText != null)
            {
                _countdownText.text = countText;
            }
        }

        public void HideCountdown()
        {
            if (_countdownPanel != null)
            {
                _countdownPanel.SetActive(false);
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

            Transform rootTransform = canvas.transform;

            // 1. Semi-transparent Menu Overlay
            Transform existingMenu = rootTransform.Find("MenuOverlayPanel");
            GameObject menuObj = existingMenu != null ? existingMenu.gameObject : new GameObject("MenuOverlayPanel");
            menuObj.transform.SetParent(rootTransform, false);

            RectTransform menuRt = menuObj.GetComponent<RectTransform>() ?? menuObj.AddComponent<RectTransform>();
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
            Transform existingCard = menuObj.transform.Find("MenuCard");
            GameObject cardObj = existingCard != null ? existingCard.gameObject : new GameObject("MenuCard");
            cardObj.transform.SetParent(menuObj.transform, false);

            RectTransform cardRt = cardObj.GetComponent<RectTransform>() ?? cardObj.AddComponent<RectTransform>();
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
            Transform existingCd = rootTransform.Find("CountdownPanel");
            GameObject cdObj = existingCd != null ? existingCd.gameObject : new GameObject("CountdownPanel");
            cdObj.transform.SetParent(rootTransform, false);

            RectTransform cdRt = cdObj.GetComponent<RectTransform>() ?? cdObj.AddComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(0.5f, 0.5f);
            cdRt.anchorMax = new Vector2(0.5f, 0.5f);
            cdRt.pivot = new Vector2(0.5f, 0.5f);
            cdRt.sizeDelta = new Vector2(300f, 300f);
            cdRt.anchoredPosition = Vector2.zero;

            GameObject cdTxtObj = CreateTextElement(cdObj.transform, "CountdownText", "3", 120, FontStyle.Bold,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(1f, 0.88f, 0.2f), defaultFont);
            _countdownText = cdTxtObj.GetComponent<Text>();
            _countdownPanel = cdObj;
            _countdownPanel.SetActive(false);

            // 3. HUD Pause Button (top right)
            Transform existingPause = rootTransform.Find("HudPauseButton");
            GameObject pauseBtnObj = existingPause != null ? existingPause.gameObject : new GameObject("HudPauseButton");
            pauseBtnObj.transform.SetParent(rootTransform, false);

            RectTransform pauseRt = pauseBtnObj.GetComponent<RectTransform>() ?? pauseBtnObj.AddComponent<RectTransform>();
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

        private GameObject CreateTextElement(Transform parent, string name, string text, int fontSize, FontStyle style,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color color, Font font)
        {
            Transform existing = parent.Find(name);
            GameObject obj = existing != null ? existing.gameObject : new GameObject(name);
            obj.transform.SetParent(parent, false);

            RectTransform rt = obj.GetComponent<RectTransform>() ?? obj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Text txt = obj.GetComponent<Text>() ?? obj.AddComponent<Text>();
            txt.font = font;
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
            Transform existing = parent.Find(name);
            GameObject btnObj = existing != null ? existing.gameObject : new GameObject(name);
            btnObj.transform.SetParent(parent, false);

            RectTransform rt = btnObj.GetComponent<RectTransform>() ?? btnObj.AddComponent<RectTransform>();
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
            Transform existing = parent.Find(name);
            GameObject sliderObj = existing != null ? existing.gameObject : new GameObject(name);
            sliderObj.transform.SetParent(parent, false);

            RectTransform rt = sliderObj.GetComponent<RectTransform>() ?? sliderObj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Slider slider = sliderObj.GetComponent<Slider>() ?? sliderObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;

            // Background
            Transform existingBg = sliderObj.transform.Find("Background");
            GameObject bgObj = existingBg != null ? existingBg.gameObject : new GameObject("Background");
            bgObj.transform.SetParent(sliderObj.transform, false);

            RectTransform bgRt = bgObj.GetComponent<RectTransform>() ?? bgObj.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.sizeDelta = Vector2.zero;
            bgRt.anchoredPosition = Vector2.zero;

            Image bgImg = bgObj.GetComponent<Image>() ?? bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.18f, 0.22f, 0.32f, 1f);

            // Fill Area
            Transform existingFa = sliderObj.transform.Find("Fill Area");
            GameObject faObj = existingFa != null ? existingFa.gameObject : new GameObject("Fill Area");
            faObj.transform.SetParent(sliderObj.transform, false);

            RectTransform faRt = faObj.GetComponent<RectTransform>() ?? faObj.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.sizeDelta = Vector2.zero;
            faRt.anchoredPosition = Vector2.zero;

            // Fill
            Transform existingFill = faObj.transform.Find("Fill");
            GameObject fillObj = existingFill != null ? existingFill.gameObject : new GameObject("Fill");
            fillObj.transform.SetParent(faObj.transform, false);

            RectTransform fillRt = fillObj.GetComponent<RectTransform>() ?? fillObj.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.sizeDelta = Vector2.zero;

            Image fillImg = fillObj.GetComponent<Image>() ?? fillObj.AddComponent<Image>();
            fillImg.color = new Color(0.35f, 0.72f, 0.95f, 1f);

            // Handle Area
            Transform existingHa = sliderObj.transform.Find("Handle Slide Area");
            GameObject haObj = existingHa != null ? existingHa.gameObject : new GameObject("Handle Slide Area");
            haObj.transform.SetParent(sliderObj.transform, false);

            RectTransform haRt = haObj.GetComponent<RectTransform>() ?? haObj.AddComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.sizeDelta = Vector2.zero;

            // Handle
            Transform existingHandle = haObj.transform.Find("Handle");
            GameObject handleObj = existingHandle != null ? existingHandle.gameObject : new GameObject("Handle");
            handleObj.transform.SetParent(haObj.transform, false);

            RectTransform handleRt = handleObj.GetComponent<RectTransform>() ?? handleObj.AddComponent<RectTransform>();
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
