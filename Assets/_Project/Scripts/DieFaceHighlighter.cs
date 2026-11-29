using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace LuckyNumbers.PhysicsPrototype
{
    /// <summary>
    /// Highlights the face of the icosahedron directly opposite to the surface
    /// the player is currently on. Renders a glowing triangular highlight mesh
    /// visible from both inside and outside the die, and illuminates the interior.
    /// </summary>
    public class DieFaceHighlighter : MonoBehaviour
    {
        [Header("Target References")]
        [SerializeField] private Transform _playerTransform;
        [SerializeField] private DieFaceTracker _faceTracker;

        [Header("Highlight Visuals")]
        [SerializeField] private Color _highlightColor = new Color(1.0f, 0.84f, 0.25f, 0.92f);
        [SerializeField] private float _baseGlowIntensity = 2.8f;
        [SerializeField] private bool _enablePulse = true;
        [SerializeField] private bool _enablePointLight = true;

        public int CurrentOppositeFaceNumber { get; private set; } = 20;
        public int CurrentOppositeFaceIndex { get; private set; } = -1;

        private Vector3[] _unitVertices;
        private int[][] _faces;
        private Vector3[] _canonicalNormals;
        private int[] _canonicalNumbers;

        private GameObject _highlightContainer;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _highlightMesh;
        private Material _highlightMaterial;
        private Light _faceLight;

        private float _innerRadius = 8.0f;
        private float _wallThickness = 0.5f;

        [Inject]
        public void Construct(PlayerController player)
        {
            if (player != null)
            {
                _playerTransform = player.transform;
            }
        }

        private void Awake()
        {
            InitializeFaceGeometry();
            EnsureHighlightVisuals();

            if (_playerTransform == null)
            {
                PlayerController pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) _playerTransform = pc.transform;
            }

            if (_faceTracker == null)
            {
                _faceTracker = GetComponent<DieFaceTracker>();
            }

            IcosahedronGenerator gen = GetComponent<IcosahedronGenerator>();
            if (gen != null)
            {
                _innerRadius = gen.InnerRadius;
                _wallThickness = gen.WallThickness;
            }

            UpdateOppositeFace(forceUpdate: true);
        }

        public void SetPlayer(Transform player)
        {
            _playerTransform = player;
            UpdateOppositeFace(forceUpdate: true);
        }

        private void InitializeFaceGeometry()
        {
            IcosahedronGenerator.GetCanonicalAlignedGeometry(out _unitVertices, out _faces);
            var faceData = IcosahedronGenerator.ComputeCanonicalFaceData();
            _canonicalNormals = faceData.normals;
            _canonicalNumbers = faceData.numbers;
        }

        private void EnsureHighlightVisuals()
        {
            if (_highlightContainer == null)
            {
                Transform existing = transform.Find("OppositeFaceHighlight");
                _highlightContainer = (existing != null) ? existing.gameObject : new GameObject("OppositeFaceHighlight");
                _highlightContainer.transform.SetParent(transform, false);
            }

            _meshFilter = _highlightContainer.GetComponent<MeshFilter>() ?? _highlightContainer.AddComponent<MeshFilter>();
            _meshRenderer = _highlightContainer.GetComponent<MeshRenderer>() ?? _highlightContainer.AddComponent<MeshRenderer>();

            if (_highlightMesh == null)
            {
                _highlightMesh = new Mesh();
                _highlightMesh.name = "OppositeFaceHighlightMesh";
                _meshFilter.sharedMesh = _highlightMesh;
            }

            if (_highlightMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                _highlightMaterial = new Material(shader);
                _highlightMaterial.name = "OppositeFaceHighlightMat";
                _highlightMaterial.color = _highlightColor;

                // Configure emission
                _highlightMaterial.EnableKeyword("_EMISSION");
                _highlightMaterial.SetColor("_EmissionColor", _highlightColor * _baseGlowIntensity);

                _meshRenderer.sharedMaterial = _highlightMaterial;
                _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            if (_enablePointLight && _faceLight == null)
            {
                _faceLight = _highlightContainer.GetComponent<Light>() ?? _highlightContainer.AddComponent<Light>();
                _faceLight.type = LightType.Point;
                _faceLight.color = _highlightColor;
                _faceLight.range = _innerRadius * 1.8f;
                _faceLight.intensity = 2.2f;
            }
        }

        private void LateUpdate()
        {
            UpdateOppositeFace(forceUpdate: false);
            UpdateGlowPulse();
        }

        private void UpdateOppositeFace(bool forceUpdate)
        {
            if (_canonicalNormals == null || _canonicalNormals.Length == 0) return;

            int bestFaceIndex = 0;

            if (_playerTransform != null)
            {
                // Player's local position inside the die indicates which surface they are currently on
                Vector3 localPlayerPos = transform.InverseTransformPoint(_playerTransform.position);
                if (localPlayerPos.sqrMagnitude > 0.04f)
                {
                    // Direction directly opposite to player's contact face
                    Vector3 oppDir = -localPlayerPos.normalized;
                    float maxDot = -999f;
                    for (int i = 0; i < _canonicalNormals.Length; i++)
                    {
                        float dot = Vector3.Dot(_canonicalNormals[i], oppDir);
                        if (dot > maxDot)
                        {
                            maxDot = dot;
                            bestFaceIndex = i;
                        }
                    }
                }
                else
                {
                    bestFaceIndex = GetTopFaceIndex();
                }
            }
            else
            {
                bestFaceIndex = GetTopFaceIndex();
            }

            if (bestFaceIndex != CurrentOppositeFaceIndex || forceUpdate)
            {
                CurrentOppositeFaceIndex = bestFaceIndex;
                CurrentOppositeFaceNumber = (_canonicalNumbers != null && _canonicalNumbers.Length > bestFaceIndex)
                    ? _canonicalNumbers[bestFaceIndex]
                    : 20;

                RebuildHighlightMesh(bestFaceIndex);
            }
        }

        private int GetTopFaceIndex()
        {
            float maxTopDot = -999f;
            int bestIndex = 0;
            for (int i = 0; i < _canonicalNormals.Length; i++)
            {
                Vector3 worldNormal = transform.TransformDirection(_canonicalNormals[i]);
                float dot = Vector3.Dot(worldNormal, Vector3.up);
                if (dot > maxTopDot)
                {
                    maxTopDot = dot;
                    bestIndex = i;
                }
            }
            return bestIndex;
        }

        private void RebuildHighlightMesh(int faceIndex)
        {
            if (_faces == null || faceIndex < 0 || faceIndex >= _faces.Length || _unitVertices == null) return;

            int[] face = _faces[faceIndex];
            Vector3 u0 = _unitVertices[face[0]];
            Vector3 u1 = _unitVertices[face[1]];
            Vector3 u2 = _unitVertices[face[2]];

            float rIn = _innerRadius - 0.04f;
            float rOut = _innerRadius + _wallThickness + 0.04f;

            // Interior triangle vertices (scaled slightly inside so visible on the ceiling/wall)
            Vector3 in0 = u0 * rIn;
            Vector3 in1 = u1 * rIn;
            Vector3 in2 = u2 * rIn;

            // Exterior triangle vertices (scaled slightly outside so visible to exterior orbit camera)
            Vector3 out0 = u0 * rOut;
            Vector3 out1 = u1 * rOut;
            Vector3 out2 = u2 * rOut;

            Vector3 normal = _canonicalNormals[faceIndex];
            Vector3 faceCenterIn = (in0 + in1 + in2) / 3f;

            // Position point light at the center of the highlighted face shining inward
            if (_faceLight != null)
            {
                _faceLight.transform.localPosition = faceCenterIn - (normal * 0.4f);
            }

            // Build double-sided highlight mesh: interior face (inward normals) + exterior face (outward normals)
            Vector3[] verts = new Vector3[6];
            verts[0] = in0;
            verts[1] = in1;
            verts[2] = in2;
            verts[3] = out0;
            verts[4] = out1;
            verts[5] = out2;

            Vector3[] norms = new Vector3[6];
            norms[0] = -normal;
            norms[1] = -normal;
            norms[2] = -normal;
            norms[3] = normal;
            norms[4] = normal;
            norms[5] = normal;

            Vector2[] uvs = new Vector2[6]
            {
                new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f)
            };

            int[] tris = new int[12]
            {
                // Interior triangle (winding order facing inward towards die center)
                0, 2, 1,
                // Interior backface (for omnidirectional visibility inside)
                0, 1, 2,
                // Exterior triangle (winding order facing outward)
                3, 4, 5,
                // Exterior backface
                3, 5, 4
            };

            _highlightMesh.Clear();
            _highlightMesh.vertices = verts;
            _highlightMesh.normals = norms;
            _highlightMesh.uv = uvs;
            _highlightMesh.triangles = tris;
            _highlightMesh.RecalculateBounds();
        }

        private void UpdateGlowPulse()
        {
            if (!_enablePulse || _highlightMaterial == null) return;

            float pulse = Mathf.PingPong(Time.time * 2.5f, 0.45f);
            float intensity = _baseGlowIntensity + pulse;
            Color pulsedColor = _highlightColor * intensity;
            _highlightMaterial.SetColor("_EmissionColor", pulsedColor);

            if (_faceLight != null)
            {
                _faceLight.intensity = 2.0f + pulse * 1.5f;
            }
        }
    }
}
