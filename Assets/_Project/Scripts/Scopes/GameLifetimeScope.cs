using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// VContainer lifetime scope for the gameplay scene.
    /// Registers core controllers and modular sub-components.
    /// </summary>
    public class GameLifetimeScope : LifetimeScope
    {
        [Header("High-Level Controllers")]
        [SerializeField] private IcosahedronController _icosahedronController;
        [SerializeField] private PlayerController _playerController;
        [SerializeField] private CameraController _cameraController;

        [Header("Game Flow & Audio")]
        [SerializeField] private GameManager _gameManager;
        [SerializeField] private SoundtrackManager _soundtrackManager;
        [SerializeField] private GameMenuUI _gameMenuUI;
        [SerializeField] private DieHUD _dieHUD;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_icosahedronController != null)
            {
                builder.RegisterComponent(_icosahedronController);
                if (_icosahedronController.RollMotor != null) builder.RegisterComponent(_icosahedronController.RollMotor);
                if (_icosahedronController.FaceTracker != null) builder.RegisterComponent(_icosahedronController.FaceTracker);
                if (_icosahedronController.GroundDetector != null) builder.RegisterComponent(_icosahedronController.GroundDetector);
                if (_icosahedronController.FaceHighlighter != null) builder.RegisterComponent(_icosahedronController.FaceHighlighter);
            }
            else
            {
                builder.RegisterComponentInHierarchy<IcosahedronController>();
                builder.RegisterComponentInHierarchy<DieRollMotor>();
                builder.RegisterComponentInHierarchy<DieFaceTracker>();
                builder.RegisterComponentInHierarchy<DieGroundDetector>();
                builder.RegisterComponentInHierarchy<DieFaceHighlighter>();
            }

            if (_playerController != null)
            {
                builder.RegisterComponent(_playerController);
                if (_playerController.Motor != null) builder.RegisterComponent(_playerController.Motor);
                if (_playerController.InputReader != null) builder.RegisterComponent(_playerController.InputReader);
            }
            else
            {
                builder.RegisterComponentInHierarchy<PlayerController>();
                builder.RegisterComponentInHierarchy<InteriorPlayerMotor>();
                builder.RegisterComponentInHierarchy<DieInputReader>();
            }

            if (_cameraController != null)
            {
                builder.RegisterComponent(_cameraController);
            }
            else
            {
                builder.RegisterComponentInHierarchy<CameraController>();
            }

            if (_soundtrackManager != null)
            {
                builder.RegisterComponent(_soundtrackManager);
            }
            else
            {
                builder.RegisterComponentInHierarchy<SoundtrackManager>();
            }

            if (_gameManager != null)
            {
                builder.RegisterComponent(_gameManager);
            }
            else
            {
                builder.RegisterComponentInHierarchy<GameManager>();
            }

            if (_gameMenuUI != null)
            {
                builder.RegisterComponent(_gameMenuUI);
            }
            else
            {
                builder.RegisterComponentInHierarchy<GameMenuUI>();
            }

            if (_dieHUD != null)
            {
                builder.RegisterComponent(_dieHUD);
            }
            else
            {
                builder.RegisterComponentInHierarchy<DieHUD>();
            }
        }
    }
}
