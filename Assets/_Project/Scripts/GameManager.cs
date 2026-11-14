using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;

namespace LuckyNumbers.PhysicsPrototype
{
    public enum GameState
    {
        MainMenu,
        Countdown,
        Playing,
        Paused
    }

    /// <summary>
    /// Central game manager orchestrating game states, pause flow,
    /// 3-to-1 countdown with frozen time, soundtrack playback, and from-scratch restarts.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private PlayerController _player;
        [SerializeField] private IcosahedronController _die;
        [SerializeField] private CameraController _camera;
        [SerializeField] private SoundtrackManager _soundtrack;
        [SerializeField] private GameMenuUI _menuUI;

        public GameState CurrentState { get; private set; } = GameState.MainMenu;

        private Vector3 _dieSpawnPosition;
        private Quaternion _dieSpawnRotation;
        private Vector3 _playerSpawnPosition;
        private Quaternion _playerSpawnRotation;
        private Coroutine _countdownCoroutine;

        [Inject]
        public void Construct(
            PlayerController player,
            IcosahedronController die,
            CameraController camera,
            SoundtrackManager soundtrack,
            GameMenuUI menuUI)
        {
            UnsubscribeMenuEvents();
            _player = player;
            _die = die;
            _camera = camera;
            _soundtrack = soundtrack;
            _menuUI = menuUI;
            SubscribeMenuEvents();
        }

        private void Awake()
        {
            FindSceneReferences();
        }

        private void OnEnable()
        {
            SubscribeMenuEvents();
        }

        private void OnDisable()
        {
            UnsubscribeMenuEvents();
        }

        private void Start()
        {
            CacheSpawnPositions();
            InitializeAtMenu();
        }

        private void Update()
        {
            HandlePauseInput();
        }

        private void FindSceneReferences()
        {
            if (_player == null) _player = FindFirstObjectByType<PlayerController>();
            if (_die == null) _die = FindFirstObjectByType<IcosahedronController>();
            if (_camera == null) _camera = FindFirstObjectByType<CameraController>();
            if (_soundtrack == null) _soundtrack = FindFirstObjectByType<SoundtrackManager>();
            if (_menuUI == null)
            {
                _menuUI = FindFirstObjectByType<GameMenuUI>();
                SubscribeMenuEvents();
            }
        }

        private void SubscribeMenuEvents()
        {
            if (_menuUI != null)
            {
                _menuUI.PlayRequested -= PlayPressed;
                _menuUI.PlayRequested += PlayPressed;
                _menuUI.StartAgainRequested -= StartAgainPressed;
                _menuUI.StartAgainRequested += StartAgainPressed;
                _menuUI.PauseRequested -= PauseGame;
                _menuUI.PauseRequested += PauseGame;
            }
        }

        private void UnsubscribeMenuEvents()
        {
            if (_menuUI != null)
            {
                _menuUI.PlayRequested -= PlayPressed;
                _menuUI.StartAgainRequested -= StartAgainPressed;
                _menuUI.PauseRequested -= PauseGame;
            }
        }

        private void CacheSpawnPositions()
        {
            if (_die != null)
            {
                _dieSpawnPosition = _die.transform.position;
                _dieSpawnRotation = _die.transform.rotation;
            }

            if (_player != null)
            {
                _playerSpawnPosition = _player.transform.position;
                _playerSpawnRotation = _player.transform.rotation;
            }
        }

        private void InitializeAtMenu()
        {
            CurrentState = GameState.MainMenu;
            FreezeGameplay();

            if (_soundtrack != null)
            {
                _soundtrack.StopSoundtrack();
            }

            if (_menuUI != null)
            {
                _menuUI.ShowMenu(isResume: false);
            }
        }

        private void HandlePauseInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
            {
                if (CurrentState == GameState.Playing)
                {
                    PauseGame();
                }
                else if (CurrentState == GameState.Paused)
                {
                    ResumeGame();
                }
            }
        }

        public void PlayPressed()
        {
            if (CurrentState == GameState.MainMenu || CurrentState == GameState.Paused)
            {
                StartCountdownSequence();
            }
        }

        public void StartAgainPressed()
        {
            ResetGameFromScratch();
            StartCountdownSequence();
        }

        public void PauseGame()
        {
            if (CurrentState != GameState.Playing) return;

            CurrentState = GameState.Paused;
            FreezeGameplay();

            if (_soundtrack != null)
            {
                _soundtrack.PauseSoundtrack();
            }

            if (_menuUI != null)
            {
                _menuUI.ShowMenu(isResume: true);
            }
        }

        public void ResumeGame()
        {
            if (CurrentState != GameState.Paused) return;
            StartCountdownSequence();
        }

        private void StartCountdownSequence()
        {
            if (_countdownCoroutine != null)
            {
                StopCoroutine(_countdownCoroutine);
            }

            CurrentState = GameState.Countdown;
            FreezeGameplay();

            if (_soundtrack != null)
            {
                _soundtrack.PauseSoundtrack();
            }

            if (_menuUI != null)
            {
                _menuUI.HideMenu();
            }

            _countdownCoroutine = StartCoroutine(CountdownRoutine());
        }

        private IEnumerator CountdownRoutine()
        {
            int count = 3;
            while (count > 0)
            {
                if (_menuUI != null)
                {
                    _menuUI.ShowCountdown(count.ToString());
                }

                yield return new WaitForSecondsRealtime(1.0f);
                count--;
            }

            if (_menuUI != null)
            {
                _menuUI.HideCountdown();
            }

            BeginActiveGameplay();
            _countdownCoroutine = null;
        }

        private void BeginActiveGameplay()
        {
            CurrentState = GameState.Playing;
            UnfreezeGameplay();

            if (_soundtrack != null)
            {
                _soundtrack.PlaySoundtrack();
            }
        }

        private void FreezeGameplay()
        {
            Time.timeScale = 0f;

            if (_player != null && _player.InputReader != null)
            {
                _player.InputReader.InputBlocked = true;
            }

            if (_die != null)
            {
                _die.TossBlocked = true;
            }

            if (_camera != null)
            {
                _camera.OrbitBlocked = true;
            }
        }

        private void UnfreezeGameplay()
        {
            Time.timeScale = 1f;

            if (_player != null && _player.InputReader != null)
            {
                _player.InputReader.InputBlocked = false;
            }

            if (_die != null)
            {
                _die.TossBlocked = false;
            }

            if (_camera != null)
            {
                _camera.OrbitBlocked = false;
            }
        }

        private void ResetGameFromScratch()
        {
            if (_die != null)
            {
                _die.ResetToSpawn(_dieSpawnPosition, _dieSpawnRotation);
            }

            if (_player != null)
            {
                _player.ResetToSpawn(_playerSpawnPosition, _playerSpawnRotation);
            }

            if (_camera != null)
            {
                _camera.ResetView();
            }

            if (_soundtrack != null)
            {
                _soundtrack.StopSoundtrack();
            }
        }
    }
}
