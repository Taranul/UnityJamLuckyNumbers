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

        protected override void Configure(IContainerBuilder builder)
        {
            if (_icosahedronController != null)
            {
                builder.RegisterComponent(_icosahedronController);
                if (_icosahedronController.RollMotor != null) builder.RegisterComponent(_icosahedronController.RollMotor);
                if (_icosahedronController.FaceTracker != null) builder.RegisterComponent(_icosahedronController.FaceTracker);
                if (_icosahedronController.GroundDetector != null) builder.RegisterComponent(_icosahedronController.GroundDetector);
            }
            else
            {
                builder.RegisterComponentInHierarchy<IcosahedronController>();
                builder.RegisterComponentInHierarchy<DieRollMotor>();
                builder.RegisterComponentInHierarchy<DieFaceTracker>();
                builder.RegisterComponentInHierarchy<DieGroundDetector>();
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
        }
    }
}
