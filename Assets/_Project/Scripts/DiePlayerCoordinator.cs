using UnityEngine;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Translates player movement intentions into die rotational drive across both ground and mid-air states.
    /// Eliminates airborne dead zones and ensures smooth, continuous arcade control.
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
            float heightTorqueMultiplier = 0.45f,
            float rollResponsiveness = 1.2f,
            float wallPushBoost = 0.8f)
        {
            _minRollSlopeAngle = minRollSlopeAngle;
            _maxRollSlopeAngle = maxRollSlopeAngle;
            _heightTorqueMultiplier = heightTorqueMultiplier;
            _rollResponsiveness = rollResponsiveness;
            _wallPushBoost = wallPushBoost;
        }

        /// <summary>
        /// Evaluates player movement and updates the die's roll or aerial attitude drive.
        /// </summary>
        public void UpdateDieDrive(
            IcosahedronController icoController,
            InteriorPlayerMotor playerMotor,
            Vector2 moveInput,
            Vector3 desiredDirection,
            Transform playerTransform)
        {
            if (icoController == null) return;

            if (moveInput.sqrMagnitude < 0.001f || desiredDirection.sqrMagnitude < 0.001f)
            {
                icoController.StopRollFromPlayer();
                return;
            }

            Vector3 horizDir = new Vector3(desiredDirection.x, 0f, desiredDirection.z).normalized;
            Vector3 rollAxis = Vector3.Cross(Vector3.up, horizDir);

            bool isGroundedOnTable = icoController.IsGroundedOnTable;

            if (!isGroundedOnTable)
            {
                // AIRBORNE MODE: Direct aerial rotation control
                // Player maintains full arcade agility mid-air
                float airAngularSpeed = 3.5f * moveInput.magnitude * _rollResponsiveness;
                float airEffort = moveInput.magnitude;
                icoController.DriveRollFromPlayer(rollAxis, airAngularSpeed, airEffort, horizDir);
                return;
            }

            // GROUND MODE: 3-tier drive calculation
            float currentSlopeAngle = Vector3.Angle(playerMotor.FloorNormal, Vector3.up);
            float angleFactor = 0f;
            if (playerMotor.IsWalkableSlope && currentSlopeAngle > _minRollSlopeAngle)
            {
                angleFactor = Mathf.InverseLerp(_minRollSlopeAngle, _maxRollSlopeAngle, currentSlopeAngle);
            }

            float wallPushFactor = playerMotor.IsPushingWall
                ? (playerMotor.WallPushDot * _wallPushBoost * moveInput.magnitude)
                : 0f;

            if (playerMotor.IsPushingWall && moveInput.sqrMagnitude > 0.1f)
            {
                wallPushFactor = Mathf.Max(wallPushFactor, 0.6f * moveInput.magnitude);
            }

            float baseDrive = Mathf.Max(angleFactor, wallPushFactor);
            if (angleFactor > 0.05f && wallPushFactor > 0.05f)
            {
                baseDrive = angleFactor + wallPushFactor;
            }

            if (moveInput.sqrMagnitude > 0.05f)
            {
                baseDrive = Mathf.Max(baseDrive, 0.50f * moveInput.magnitude);
            }

            float lowestFloorY = icoController.LowestInteriorFloorY;
            float climbHeight = Mathf.Max(0f, playerTransform.position.y - (lowestFloorY + 1.0f));
            float heightMultiplier = 1.0f + (climbHeight * _heightTorqueMultiplier);

            float totalEffort = baseDrive * heightMultiplier;

            if (totalEffort > 0.02f)
            {
                float floorRadius = 6.046f;
                float baseAngularSpeed = (playerMotor.MoveSpeed / floorRadius) * _rollResponsiveness * totalEffort;
                baseAngularSpeed = Mathf.Min(baseAngularSpeed, 4.0f);

                icoController.DriveRollFromPlayer(rollAxis, baseAngularSpeed, totalEffort, horizDir);
            }
            else
            {
                icoController.StopRollFromPlayer();
            }
        }
    }
}
