using UnityEngine;

namespace RiverExtension
{
    /// <summary>
    /// Runtime helper for the lightweight BRP water shader
    /// (RiverWater.shader).
    ///
    /// The shader itself is cheap: procedural flow normals, Fresnel, one
    /// depth sample for the shore fade, and reflections from either the
    /// planar reflection texture rendered here or a sky gradient. This
    /// component:
    ///   1. Enables the depth texture on the main camera (used for the
    ///      shore depth fade).
    ///   2. Renders a planar reflection (mirrored camera into a
    ///      RenderTexture) once per frame and assigns it to the material as
    ///      _ReflectionTex / _ReflectionMatrix / _UsePlanarReflection.
    ///
    /// Attach it to the same GameObject as a <see cref="RiverSpline"/> (it
    /// finds the water renderer in its children) or directly to the water
    /// mesh object. Built-in Render Pipeline only.
    /// </summary>
    [AddComponentMenu("River Extension/River Water")]
    public class RiverWater : MonoBehaviour
    {
        private static readonly int ReflectionTexId = Shader.PropertyToID("_ReflectionTex");
        private static readonly int ReflectionMatrixId = Shader.PropertyToID("_ReflectionMatrix");
        private static readonly int UsePlanarReflectionId = Shader.PropertyToID("_UsePlanarReflection");

        [Header("Depth")]
        [Tooltip("Enable the camera depth texture. Required for the shore depth fade.")]
        public bool enableDepthTexture = true;

        [Header("Planar Reflection")]
        [Tooltip("Render a mirrored-camera planar reflection each frame (the water's main reflection source; sky gradient when off).")]
        public bool usePlanarReflectionFallback = true;
        [Tooltip("Planar reflection render target size (square). Lower = cheaper.")]
        public int reflectionResolution = 512;
        [Tooltip("Water plane height offset relative to this object's Y position.")]
        public float waterLevelOffset = 0f;

        private Camera reflectionCamera;
        private RenderTexture reflectionTexture;
        private Renderer cachedRenderer;
        private bool isRenderingReflection;

        private void OnEnable()
        {
            CacheRenderer();
            if (Application.isPlaying && usePlanarReflectionFallback) EnsureReflectionResources();
            EnsureDepthTexture();
        }

        private void OnDisable()
        {
            CleanupReflectionResources();
        }

        private void OnDestroy()
        {
            CleanupReflectionResources();
        }

        private void Update()
        {
            EnsureDepthTexture();
        }

        private void LateUpdate()
        {
            // Render the planar reflection fallback once per frame. OnWillRenderObject
            // cannot be used here: that message only reaches scripts on the GameObject
            // that has the Renderer, while this component usually sits on the
            // RiverSpline root object (renderer is on the "WaterMesh" child).
            if (!Application.isPlaying) return;
            if (!usePlanarReflectionFallback) return;
            if (isRenderingReflection) return;
            if (cachedRenderer != null && !cachedRenderer.isVisible) return;
            RenderReflection();
        }

        private void CacheRenderer()
        {
            cachedRenderer = GetComponent<Renderer>();
            if (cachedRenderer == null)
            {
                // RiverWater usually sits on the RiverSpline root; the water
                // mesh is a child named "WaterMesh".
                Transform child = transform.Find("WaterMesh");
                if (child != null) cachedRenderer = child.GetComponent<Renderer>();
            }
            if (cachedRenderer == null) cachedRenderer = GetComponentInChildren<Renderer>();
        }

        private void EnsureDepthTexture()
        {
            if (!enableDepthTexture || !Application.isPlaying) return;
            Camera main = Camera.main;
            if (main != null && (main.depthTextureMode & DepthTextureMode.Depth) == 0)
            {
                main.depthTextureMode |= DepthTextureMode.Depth;
            }
        }

        // ---- Planar reflection ---------------------------------------------

        private void EnsureReflectionResources()
        {
            if (reflectionTexture == null)
            {
                int res = Mathf.Clamp(reflectionResolution, 64, 2048);
                reflectionTexture = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32)
                {
                    name = "RiverPlanarReflection",
                    antiAliasing = 1,
                };
                reflectionTexture.Create();
            }
            if (reflectionCamera == null)
            {
                var go = new GameObject("RiverReflectionCamera", typeof(Camera));
                go.hideFlags = HideFlags.HideAndDontSave;
                reflectionCamera = go.GetComponent<Camera>();
                reflectionCamera.enabled = false;
                reflectionCamera.targetTexture = reflectionTexture;
                reflectionCamera.depthTextureMode = DepthTextureMode.Depth;
            }
        }

        private void CleanupReflectionResources()
        {
            // Fall back to the sky gradient if the reflection goes away.
            if (cachedRenderer != null)
            {
                Material mat = cachedRenderer.material;
                if (mat != null && mat.HasProperty(UsePlanarReflectionId))
                    mat.SetFloat(UsePlanarReflectionId, 0f);
            }
            if (reflectionCamera != null)
            {
                SafeDestroy(reflectionCamera.gameObject);
                reflectionCamera = null;
            }
            if (reflectionTexture != null)
            {
                reflectionTexture.Release();
                SafeDestroy(reflectionTexture);
                reflectionTexture = null;
            }
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            // Destroy() throws in edit mode; pick the right one for the context.
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void RenderReflection()
        {
            EnsureReflectionResources();
            CacheRenderer();
            if (reflectionCamera == null || reflectionTexture == null) return;
            Camera main = Camera.main;
            if (main == null) return;

            // Water plane: normal up, passing through this object's Y + offset.
            Vector3 planeNormal = Vector3.up;
            float planeDistance = -(transform.position.y + waterLevelOffset); // n.p + d = 0
            Matrix4x4 reflectionMatrix = CalculateReflectionMatrix(planeNormal, planeDistance);

            // Mirror the main camera across the water plane.
            Vector3 mirroredPos = reflectionMatrix.MultiplyPoint(main.transform.position);
            Vector3 mirroredForward = reflectionMatrix.MultiplyVector(main.transform.forward);
            Vector3 mirroredUp = reflectionMatrix.MultiplyVector(main.transform.up);
            if (mirroredForward.sqrMagnitude < 0.0001f) return;

            reflectionCamera.transform.position = mirroredPos;
            reflectionCamera.transform.rotation = Quaternion.LookRotation(mirroredForward, mirroredUp);
            reflectionCamera.fieldOfView = main.fieldOfView;
            reflectionCamera.nearClipPlane = main.nearClipPlane;
            reflectionCamera.farClipPlane = main.farClipPlane;
            reflectionCamera.cullingMask = main.cullingMask;
            reflectionCamera.clearFlags = main.clearFlags;
            reflectionCamera.backgroundColor = main.backgroundColor;
            reflectionCamera.allowHDR = main.allowHDR;
            reflectionCamera.allowMSAA = main.allowMSAA;
            reflectionCamera.renderingPath = main.renderingPath;

            bool wasRendererEnabled = cachedRenderer != null && cachedRenderer.enabled;
            if (cachedRenderer != null) cachedRenderer.enabled = false;

            isRenderingReflection = true;
            reflectionCamera.Render();
            isRenderingReflection = false;

            if (cachedRenderer != null) cachedRenderer.enabled = wasRendererEnabled;

            // Hand the reflection texture + projection matrix to the material.
            if (cachedRenderer != null)
            {
                Material mat = cachedRenderer.material;
                if (mat != null)
                {
                    mat.SetTexture(ReflectionTexId, reflectionTexture);
                    Matrix4x4 proj = reflectionCamera.projectionMatrix;
                    Matrix4x4 view = reflectionCamera.worldToCameraMatrix;
                    mat.SetMatrix(ReflectionMatrixId, proj * view);
                    mat.SetFloat(UsePlanarReflectionId, 1f);
                }
            }
        }

        private static Matrix4x4 CalculateReflectionMatrix(Vector3 normal, float distance)
        {
            // Plane: normal . p + distance = 0, normal must be unit length.
            Vector3 n = normal.normalized;
            float d = distance;
            var m = new Matrix4x4();
            m.SetRow(0, new Vector4(1f - 2f * n.x * n.x, -2f * n.x * n.y, -2f * n.x * n.z, -2f * d * n.x));
            m.SetRow(1, new Vector4(-2f * n.y * n.x, 1f - 2f * n.y * n.y, -2f * n.y * n.z, -2f * d * n.y));
            m.SetRow(2, new Vector4(-2f * n.z * n.x, -2f * n.z * n.y, 1f - 2f * n.z * n.z, -2f * d * n.z));
            m.SetRow(3, new Vector4(0f, 0f, 0f, 1f));
            return m;
        }
    }
}
