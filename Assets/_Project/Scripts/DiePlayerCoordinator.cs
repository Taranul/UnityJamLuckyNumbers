using UnityEngine;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Translates player movement intentions into die rotational drive across both ground and mid-air states.
    /// Strictly requires physical interior contact and scales torque dynamically with climb elevation and leverage.
    /// </summary>
    public class DiePlayerCoordinator
    {
        private readonly float _minRollSlopeAngle;
        private readonly float _maxRollSlopeAngle;
        private readonly float _heightTorqueMultiplier;
        private readonly float _rollResponsiveness;
        private readonly float _wallPushBoost;

        public DiePlayerCoordinator(
            float minRollSlopeAngle = 12.0f,
            float maxRollSlopeAngle = 38.0f,
            float heightTorqueMultiplier = 0.55f,
            float rollResponsiveness = 1.0f,
            float wallPushBoost = 0.8f)
        {
            _minRollSlopeAngle = minRollSlopeAngle;
            _maxRollSlopeAngle = maxRollSlopeAngle;
            _heightTorqueMultiplier = heightTorqueMultiplier;
            _rollResponsiveness = rollResponsiveness;
            _wallPushBoost = wallPushBoost;
        }

        /// <summary>
        /// Evaluates player movement and physical contact, applying continuous torque to the die.
        /// When airborne, only applies torque if the player is physically contacting and climbing on an interior surface!
        /// </summary>
        public void UpdateDieDrive(
            IcosahedronController icoController,
            InteriorPlayerMotor playerMotor,
            Vector2 moveInput,
            Vector3 desiredDirection,
            Transform playerTransform)
        {
            if (icoController == null || playerMotor == null) return;

            // RULE 1: STRICT CONTACT REQUIREMENT
            // The die CANNOT be rotated if the player is floating freely without touching an interior surface!
            if (!playerMotor.IsContacting)
            {
                icoController.StopRollFromPlayer();
                return;
            }

            // RULE 2: ACTIVE MOVEMENT REQUIREMENT
            // The player must actively move/push to exert physical torque.
            if (moveInput.sqrMagnitude < 0.001f || desiredDirection.sqrMagnitude < 0.001f)
            {
                icoController.StopRollFromPlayer();
                return;
            }

            Vector3 horizDir = new Vector3(desiredDirection.x, 0f, desiredDirection.z).normalized;
            Vector3 rollAxis = Vector3.Cross(Vector3.up, horizDir).normalized;

            // RULE 3: CLIMBING & ELEVATION LEVERAGE
            // The higher the player climbs up the interior plane, the greater their rotational leverage on the die.
            float lowestFloorY = icoController.LowestInteriorFloorY;
            float climbElevation = Mathf.Clamp(playerTransform.position.y - (lowestFloorY + 0.9f), 0f, 3.5f);
            float heightMultiplier = Mathf.Clamp(1.0f + (climbElevation * _heightTorqueMultiplier), 1.0f, 2.2f);

            // Wall push contribution
            float wallPushFactor = playerMotor.IsPushingWall
                ? (playerMotor.WallPushDot * _wallPushBoost * moveInput.magnitude)
                : 0f;

            if (playerMotor.IsPushingWall && moveInput.sqrMagnitude > 0.1f)
            {
                wallPushFactor = Mathf.Max(wallPushFactor, 0.5f * moveInput.magnitude);
            }

            // Base contact effort
            float baseEffort = Mathf.Clamp01(moveInput.magnitude);

            // Slope angle factor when grounded
            float angleFactor = 0f;
            if (playerMotor.IsWalkableSlope)
            {
                float currentSlopeAngle = Vector3.Angle(playerMotor.FloorNormal, Vector3.up);
                if (currentSlopeAngle > _minRollSlopeAngle)
                {
                    angleFactor = Mathf.InverseLerp(_minRollSlopeAngle, _maxRollSlopeAngle, currentSlopeAngle);
                }
            }

            float effortDrive = Mathf.Max(baseEffort, angleFactor + wallPushFactor);
            float totalEffort = effortDrive * heightMultiplier * _rollResponsiveness;

            // RULE 4: TWO POWERS ACCELERATION
            // Determine player torque power (Power 2), which accumulates against the toss momentum (Power 1).
            float basePower = (icoController.RollMotor != null) ? icoController.RollMotor.PlayerTorquePower : 6.0f;
            float angularAcceleration = basePower * totalEffort;

            if (totalEffort > 0.02f)
            {
                icoController.ApplyPlayerTorque(rollAxis, angularAcceleration, totalEffort, horizDir);
            }
            else
            {
                icoController.StopRollFromPlayer();
            }
        }
    }
}
