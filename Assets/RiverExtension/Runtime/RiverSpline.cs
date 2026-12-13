using System.Collections.Generic;
using UnityEngine;

namespace RiverExtension
{
    /// <summary>One adjustable spline control point (local space).</summary>
    [System.Serializable]
    public struct RiverControlPoint
    {
        [Tooltip("Position in the river's local space.")]
        public Vector3 position;
        [Tooltip("Water width at this point (metres). Drag the side handles in the Scene view to adjust.")]
        public float width;

        public RiverControlPoint(Vector3 position, float width)
        {
            this.position = position;
            this.width = width;
        }
    }

    /// <summary>
    /// Spline-based river. Owns the control points, generates a water ribbon
    /// mesh and a bank mesh, and exposes flow settings.
    /// Control points are stored in local space so the whole river can be
    /// moved / rotated / scaled as one object.
    /// </summary>
    [AddComponentMenu("River Extension/River Spline")]
    public class RiverSpline : MonoBehaviour
    {
        [Header("Spline")]
        [Tooltip("Control points. Edit them in the inspector or drag them in the Scene view.")]
        public List<RiverControlPoint> controlPoints = new List<RiverControlPoint>();
        [Tooltip("Catmull-Rom smoothing. Off = straight segments between points.")]
        public bool smoothSpline = true;

        [Header("Mesh")]
        public int segmentsPerSegment = 12;
        public int crossSectionResolution = 8;
        public int bankSegments = 3;
        public float bankWidth = 3f;
        public float bankHeight = 1.2f;

        [Header("Water")]
        public Material waterMaterial;
        public Material bankMaterial;
        [Tooltip("Flow speed multiplier (material _FlowSpeed). Positive = downstream (point order).")]
        public float flowSpeed = 1f;
        [Tooltip("Regenerate meshes automatically when values change in the editor.")]
        public bool autoGenerate = true;

        private GameObject waterGameObject;
        private GameObject bankGameObject;
        private MeshFilter waterMeshFilter;
        private MeshRenderer waterRenderer;
        private MeshFilter bankMeshFilter;
        private MeshRenderer bankRenderer;

        public Mesh WaterMesh => waterMeshFilter != null ? waterMeshFilter.sharedMesh : null;
        public Mesh BankMesh => bankMeshFilter != null ? bankMeshFilter.sharedMesh : null;
        public Renderer WaterRenderer => waterRenderer;
        public float TotalLength { get; private set; }

        private void Reset()
        {
            if (controlPoints == null || controlPoints.Count < 2)
            {
                controlPoints = DefaultSCurvePoints();
            }
            GenerateMesh();
        }

        private void OnEnable()
        {
            // Generated meshes are plain in-memory objects and are not saved
            // with the scene, so rebuild when entering play mode. In edit mode
            // the rebuild is driven by OnValidate.
            if (Application.isPlaying && (autoGenerate || WaterMesh == null))
                GenerateMesh();
        }

        private void OnValidate()
        {
            segmentsPerSegment = Mathf.Max(1, segmentsPerSegment);
            crossSectionResolution = Mathf.Max(1, crossSectionResolution);
            bankSegments = Mathf.Max(1, bankSegments);
            bankWidth = Mathf.Max(0.1f, bankWidth);
            bankHeight = Mathf.Max(0f, bankHeight);
            if (controlPoints != null)
            {
                for (int i = 0; i < controlPoints.Count; i++)
                {
                    var p = controlPoints[i];
                    p.width = Mathf.Max(0.1f, p.width);
                    controlPoints[i] = p;
                }
            }
#if UNITY_EDITOR
            // GenerateMesh creates GameObjects, which must not happen inside
            // OnValidate (it can run during loading / asset import) — defer it
            // to the next editor tick instead.
            if (autoGenerate)
            {
                editorRegenerateQueued = true;
                UnityEditor.EditorApplication.delayCall += EditorRegenerateMesh;
            }
            else ApplyFlowToMaterial();
#else
            if (autoGenerate) GenerateMesh();
            else ApplyFlowToMaterial();
#endif
        }

#if UNITY_EDITOR
        private bool editorRegenerateQueued;

        private void EditorRegenerateMesh()
        {
            if (!editorRegenerateQueued) return;
            editorRegenerateQueued = false;
            if (this == null) return; // component destroyed while queued
            GenerateMesh();
        }
#endif

        /// <summary>Default gentle S-curve used for new rivers.</summary>
        public static List<RiverControlPoint> DefaultSCurvePoints()
        {
            return new List<RiverControlPoint>
            {
                new RiverControlPoint(new Vector3(-8f, 0f, -12f), 4f),
                new RiverControlPoint(new Vector3(-4f, 0f, -4f), 5f),
                new RiverControlPoint(new Vector3(0f, 0f, 4f), 5f),
                new RiverControlPoint(new Vector3(4f, 0f, 12f), 4f),
                new RiverControlPoint(new Vector3(8f, 0f, 20f), 3f),
            };
        }

        public static List<RiverControlPoint> StraightPoints()
        {
            return new List<RiverControlPoint>
            {
                new RiverControlPoint(new Vector3(0f, 0f, -15f), 4f),
                new RiverControlPoint(new Vector3(0f, 0f, 0f), 4f),
                new RiverControlPoint(new Vector3(0f, 0f, 15f), 4f),
            };
        }

        public static List<RiverControlPoint> UBendPoints()
        {
            return new List<RiverControlPoint>
            {
                new RiverControlPoint(new Vector3(-8f, 0f, -10f), 4f),
                new RiverControlPoint(new Vector3(-8f, 0f, 0f), 4f),
                new RiverControlPoint(new Vector3(-4f, 0f, 8f), 4f),
                new RiverControlPoint(new Vector3(2f, 0f, 10f), 4f),
                new RiverControlPoint(new Vector3(8f, 0f, 6f), 3.5f),
                new RiverControlPoint(new Vector3(10f, 0f, -4f), 3f),
            };
        }

        public static List<RiverControlPoint> MeanderPoints()
        {
            var pts = new List<RiverControlPoint>();
            for (int i = 0; i <= 8; i++)
            {
                float z = -16f + i * 4f;
                float x = Mathf.Sin(i * 1.1f) * 6f;
                pts.Add(new RiverControlPoint(new Vector3(x, 0f, z), 3.5f + Mathf.Sin(i * 0.7f) * 0.8f));
            }
            return pts;
        }

        /// <summary>(Re)build water + bank meshes from the current spline.</summary>
        [ContextMenu("Generate Mesh")]
        public void GenerateMesh()
        {
            if (controlPoints == null || controlPoints.Count < 2) return;

            var data = RiverMeshGenerator.Build(
                controlPoints, segmentsPerSegment, crossSectionResolution,
                bankWidth, bankHeight, bankSegments, smoothSpline);
            TotalLength = data.totalLength;

            EnsureChildObjects();
            waterMeshFilter.sharedMesh = data.waterMesh;
            bankMeshFilter.sharedMesh = data.bankMesh;
            waterRenderer.sharedMaterial = waterMaterial;
            bankRenderer.sharedMaterial = bankMaterial;
            ApplyFlowToMaterial();
        }

        private void EnsureChildObjects()
        {
            waterGameObject = EnsureChild("WaterMesh", out waterMeshFilter, out waterRenderer);
            bankGameObject = EnsureChild("BankMesh", out bankMeshFilter, out bankRenderer);
        }

        private GameObject EnsureChild(string childName, out MeshFilter filter, out MeshRenderer renderer)
        {
            Transform existing = transform.Find(childName);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(childName);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
            }
            filter = go.GetComponent<MeshFilter>();
            if (filter == null) filter = go.AddComponent<MeshFilter>();
            renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null) renderer = go.AddComponent<MeshRenderer>();
            return go;
        }

        /// <summary>Push flowSpeed into the water material instance.</summary>
        public void ApplyFlowToMaterial()
        {
            // renderer.material creates an instance; instances made in edit mode
            // cannot be saved with the scene, so only touch materials in play mode.
            if (!Application.isPlaying) return;
            if (waterRenderer == null) return;
            // Use the instance so per-river flow does not affect other rivers sharing the material.
            Material mat = waterRenderer.material;
            if (mat != null && mat.HasProperty("_FlowSpeed"))
                mat.SetFloat("_FlowSpeed", flowSpeed);
        }

        /// <summary>Sample the spline at global t in [0,1]. Returns local-space values.</summary>
        public void SampleSpline(float t, out Vector3 localPosition, out Vector3 localTangent, out float width)
        {
            RiverMeshGenerator.Sample(controlPoints, t, smoothSpline, out localPosition, out localTangent, out width);
        }

        // ---- Editing API (used by the editor window / inspector) -----------

        public void AddPoint(Vector3 localPosition, float width)
        {
            if (controlPoints == null) controlPoints = new List<RiverControlPoint>();
            controlPoints.Add(new RiverControlPoint(localPosition, width));
            GenerateMesh();
        }

        public void InsertPoint(int index, Vector3 localPosition, float width)
        {
            if (controlPoints == null) controlPoints = new List<RiverControlPoint>();
            index = Mathf.Clamp(index, 0, controlPoints.Count);
            controlPoints.Insert(index, new RiverControlPoint(localPosition, width));
            GenerateMesh();
        }

        public void RemovePoint(int index)
        {
            if (controlPoints == null || controlPoints.Count <= 2) return;
            if (index < 0 || index >= controlPoints.Count) return;
            controlPoints.RemoveAt(index);
            GenerateMesh();
        }

        public void ReversePoints()
        {
            if (controlPoints == null) return;
            controlPoints.Reverse();
            GenerateMesh();
        }

        public void SetPoints(List<RiverControlPoint> points)
        {
            controlPoints = points ?? new List<RiverControlPoint>();
            GenerateMesh();
        }

        private void OnDrawGizmos()
        {
            if (controlPoints == null) return;
            Gizmos.color = Color.cyan;
            for (int i = 0; i < controlPoints.Count; i++)
            {
                Vector3 world = transform.TransformPoint(controlPoints[i].position);
                Gizmos.DrawWireSphere(world, 0.25f);
                if (i > 0)
                {
                    Vector3 prev = transform.TransformPoint(controlPoints[i - 1].position);
                    Gizmos.DrawLine(prev, world);
                }
            }
        }
    }
}
