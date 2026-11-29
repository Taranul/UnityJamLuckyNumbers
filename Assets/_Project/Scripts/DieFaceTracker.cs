using System;
using UnityEngine;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Tracks icosahedron face geometry, active top/bottom face numbers, tilt angles,
    /// landing events, and target adjacent faces.
    /// </summary>
    public class DieFaceTracker : MonoBehaviour
    {
        [SerializeField] private float _flatAngleThreshold = 6.0f;

        public int CurrentBottomFaceNumber { get; private set; } = 1;
        public int CurrentTopFaceNumber { get; private set; } = 20;
        public int TargetTopFaceNumber { get; private set; } = 20;
        public int TargetBottomFaceNumber { get; private set; } = 1;
        public float CurrentTiltAngle { get; private set; } = 0f;
        public bool IsRestingFlat { get; private set; } = true;
        public float FlatAngleThreshold => _flatAngleThreshold;

        /// <summary>
        /// Fired when the die settles flat onto a new face, passing the top rolled number (1-20).
        /// </summary>
        public event Action<int> OnFaceLanded;

        private Vector3[] _canonicalFaceNormals;
        private int[] _canonicalFaceNumbers;
        private bool _wasRestingFlat = true;

        private void Awake()
        {
            InitializeFaceData();
            UpdateTopAndBottomFaces();
        }

        private void Update()
        {
            UpdateTopAndBottomFaces();
        }

        public void InitializeFaceData()
        {
            var faceData = IcosahedronGenerator.ComputeCanonicalFaceData();
            _canonicalFaceNormals = faceData.normals;
            _canonicalFaceNumbers = faceData.numbers;
        }

        /// <summary>
        /// Recalculates top/bottom faces and tilt angle based on current die orientation.
        /// </summary>
        public float UpdateTopAndBottomFaces()
        {
            if (_canonicalFaceNormals == null || _canonicalFaceNormals.Length == 0)
            {
                InitializeFaceData();
                if (_canonicalFaceNormals == null || _canonicalFaceNormals.Length == 0) return -1f;
            }

            float maxBottomDot = -999f;
            int bestBottomIndex = 0;
            float maxTopDot = -999f;
            int bestTopIndex = 0;

            for (int i = 0; i < _canonicalFaceNormals.Length; i++)
            {
                Vector3 worldNormal = transform.TransformDirection(_canonicalFaceNormals[i]);
                float bottomDot = Vector3.Dot(worldNormal, Vector3.down);
                if (bottomDot > maxBottomDot)
                {
                    maxBottomDot = bottomDot;
                    bestBottomIndex = i;
                }

                float topDot = Vector3.Dot(worldNormal, Vector3.up);
                if (topDot > maxTopDot)
                {
                    maxTopDot = topDot;
                    bestTopIndex = i;
                }
            }

            if (_canonicalFaceNumbers != null && _canonicalFaceNumbers.Length > bestBottomIndex)
            {
                CurrentBottomFaceNumber = _canonicalFaceNumbers[bestBottomIndex];
                CurrentTopFaceNumber = _canonicalFaceNumbers[bestTopIndex];
            }

            CurrentTiltAngle = Mathf.Acos(Mathf.Clamp(maxBottomDot, -1f, 1f)) * Mathf.Rad2Deg;
            return maxBottomDot;
        }

        /// <summary>
        /// Updates the current top/bottom face, tilt angle, and landing state.
        /// </summary>
        public void UpdateFaces(bool isGrounded, bool isActivelyRolling, float angularSpeed)
        {
            float maxBottomDot = UpdateTopAndBottomFaces();

            bool nowFlat = isGrounded && !isActivelyRolling && CurrentTiltAngle < _flatAngleThreshold && angularSpeed < 0.25f;

            if (!_wasRestingFlat && nowFlat)
            {
                OnFaceLanded?.Invoke(CurrentTopFaceNumber);
            }

            _wasRestingFlat = nowFlat;
            IsRestingFlat = nowFlat;

            if (IsRestingFlat)
            {
                TargetTopFaceNumber = CurrentTopFaceNumber;
                TargetBottomFaceNumber = CurrentBottomFaceNumber;
            }
        }

        /// <summary>
        /// Computes the rotation needed to align the closest face flat against the ground (normal = Vector3.down).
        /// </summary>
        public Quaternion GetTargetFlatRotation()
        {
            if (_canonicalFaceNormals == null || _canonicalFaceNormals.Length == 0) return transform.rotation;

            Vector3 bestNormal = Vector3.down;
            float maxDot = -1f;

            for (int i = 0; i < _canonicalFaceNormals.Length; i++)
            {
                Vector3 worldNormal = transform.TransformDirection(_canonicalFaceNormals[i]);
                float dot = Vector3.Dot(worldNormal, Vector3.down);
                if (dot > maxDot)
                {
                    maxDot = dot;
                    bestNormal = worldNormal;
                }
            }

            Quaternion alignRot = Quaternion.FromToRotation(bestNormal, Vector3.down);
            return alignRot * transform.rotation;
        }

        /// <summary>
        /// Predicts the adjacent face in the given world direction for roll targeting.
        /// </summary>
        public void ComputeTargetAdjacentFace(Vector3 worldMovementDir)
        {
            if (_canonicalFaceNormals == null || _canonicalFaceNormals.Length == 0) return;

            Vector3 localMoveDir = transform.InverseTransformDirection(worldMovementDir);
            localMoveDir = new Vector3(localMoveDir.x, 0f, localMoveDir.z).normalized;

            float bestDot = -999f;
            int bestAdjNumber = CurrentBottomFaceNumber;

            for (int i = 0; i < _canonicalFaceNormals.Length; i++)
            {
                Vector3 localNormal = _canonicalFaceNormals[i];
                float dotWithDown = Vector3.Dot(localNormal, Vector3.down);

                if (dotWithDown > 0.65f && dotWithDown < 0.85f)
                {
                    Vector3 faceDir = new Vector3(localNormal.x, 0f, localNormal.z).normalized;
                    float alignDot = Vector3.Dot(faceDir, localMoveDir);
                    if (alignDot > bestDot)
                    {
                        bestDot = alignDot;
                        bestAdjNumber = _canonicalFaceNumbers[i];
                    }
                }
            }

            TargetBottomFaceNumber = bestAdjNumber;
            TargetTopFaceNumber = 21 - bestAdjNumber;
        }

        public void SetRestingFlat(bool flat)
        {
            IsRestingFlat = flat;
            _wasRestingFlat = flat;
        }
    }
}
