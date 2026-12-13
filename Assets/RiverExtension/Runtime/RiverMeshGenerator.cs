using System.Collections.Generic;
using UnityEngine;

namespace RiverExtension
{
    /// <summary>
    /// Pure, testable mesh builder for a spline river.
    /// Builds a flat water ribbon plus two bank ribbons from a list of
    /// <see cref="RiverControlPoint"/>s using Catmull-Rom interpolation.
    /// All positions are in the local space of the owning RiverSpline.
    /// </summary>
    public static class RiverMeshGenerator
    {
        public struct RiverMeshData
        {
            public Mesh waterMesh;
            public Mesh bankMesh;
            public float totalLength;
            public List<Vector3> centerline;
            public List<Vector3> tangents;
            public List<float> widths;
            public List<float> cumulativeLength;
        }

        /// <summary>Build water + bank meshes from control points.</summary>
        public static RiverMeshData Build(
            IList<RiverControlPoint> points,
            int segmentsPerSegment,
            int crossSectionResolution,
            float bankWidth,
            float bankHeight,
            int bankSegments,
            bool smooth)
        {
            var data = new RiverMeshData
            {
                waterMesh = new Mesh { name = "RiverWaterMesh" },
                bankMesh = new Mesh { name = "RiverBankMesh" },
                centerline = new List<Vector3>(),
                tangents = new List<Vector3>(),
                widths = new List<float>(),
                cumulativeLength = new List<float>(),
            };

            if (points == null || points.Count < 2)
            {
                data.waterMesh.RecalculateBounds();
                data.bankMesh.RecalculateBounds();
                return data;
            }

            int segPer = Mathf.Max(1, segmentsPerSegment);
            int across = Mathf.Max(1, crossSectionResolution);
            int bankSeg = Mathf.Max(1, bankSegments);
            bankWidth = Mathf.Max(0.1f, bankWidth);
            bankHeight = Mathf.Max(0f, bankHeight);

            // ---- Sample the spline into a dense centerline -----------------
            for (int i = 0; i < points.Count - 1; i++)
            {
                for (int s = 0; s < segPer; s++)
                {
                    float t = s / (float)segPer;
                    SampleSegment(points, i, t, smooth, out Vector3 pos, out Vector3 tan, out float w);
                    AddSample(data, pos, tan, w);
                }
            }
            // Final control point.
            SampleSegment(points, points.Count - 2, 1f, smooth, out Vector3 endPos, out Vector3 endTan, out float endW);
            AddSample(data, endPos, endTan, endW);

            // Cumulative length (for flow UVs).
            float len = 0f;
            for (int i = 0; i < data.centerline.Count; i++)
            {
                if (i > 0) len += Vector3.Distance(data.centerline[i - 1], data.centerline[i]);
                data.cumulativeLength.Add(len);
            }
            data.totalLength = len;

            BuildWaterMesh(data, across);
            BuildBankMesh(data, bankSeg, bankWidth, bankHeight);
            return data;
        }

        private static void AddSample(RiverMeshData data, Vector3 pos, Vector3 tangent, float width)
        {
            if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.forward;
            tangent.Normalize();
            // Keep the side direction consistent along the spline.
            if (data.tangents.Count > 0)
            {
                Vector3 prevSide = Vector3.Cross(Vector3.up, data.tangents[data.tangents.Count - 1]);
                Vector3 side = Vector3.Cross(Vector3.up, tangent);
                if (Vector3.Dot(prevSide, side) < 0f) tangent = -tangent;
            }
            data.centerline.Add(pos);
            data.tangents.Add(tangent);
            data.widths.Add(Mathf.Max(0.1f, width));
        }

        private static void BuildWaterMesh(RiverMeshData data, int across)
        {
            int rows = data.centerline.Count;
            int cols = across + 1;
            var verts = new List<Vector3>(rows * cols);
            var normals = new List<Vector3>(rows * cols);
            var uvs = new List<Vector2>(rows * cols);
            var tangents = new List<Vector4>(rows * cols);
            var indices = new List<int>((rows - 1) * across * 6);

            for (int i = 0; i < rows; i++)
            {
                Vector3 center = data.centerline[i];
                Vector3 tangent = data.tangents[i];
                Vector3 side = Vector3.Cross(Vector3.up, tangent);
                if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
                side.Normalize();
                float w = data.widths[i];
                float length = data.cumulativeLength[i];

                for (int j = 0; j < cols; j++)
                {
                    float u = j / (float)across;
                    float xOffset = (u - 0.5f) * w;
                    verts.Add(center + side * xOffset);
                    normals.Add(Vector3.up);
                    // UV.y is in metres along the river so the shader can
                    // scroll flow at a constant world-space speed.
                    uvs.Add(new Vector2(u, length));
                    tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, 1f));
                }
            }

            for (int i = 0; i < rows - 1; i++)
            {
                for (int j = 0; j < across; j++)
                {
                    int a = i * cols + j;
                    int b = a + 1;
                    int c = a + cols;
                    int d = c + 1;
                    // Winding chosen so faces point up (+Y).
                    indices.Add(a); indices.Add(c); indices.Add(b);
                    indices.Add(b); indices.Add(c); indices.Add(d);
                }
            }

            Mesh mesh = data.waterMesh;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTangents(tangents);
            // Use the triangles property: SetIndices(bool) overload was removed in
            // newer Unity versions (replaced by an int submesh overload), while
            // Mesh.triangles works on every Unity version.
            mesh.triangles = indices.ToArray();
            mesh.RecalculateBounds();
        }

        private static void BuildBankMesh(RiverMeshData data, int bankSeg, float bankWidth, float bankHeight)
        {
            int rows = data.centerline.Count;
            int cols = bankSeg + 1;
            var verts = new List<Vector3>(rows * cols * 2);
            var normals = new List<Vector3>(rows * cols * 2);
            var uvs = new List<Vector2>(rows * cols * 2);
            var indices = new List<int>((rows - 1) * bankSeg * 6 * 2);

            // Two strips: left (sideSign -1) and right (+1), no shared verts.
            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                float sideSign = sideIndex == 0 ? -1f : 1f;
                int stripStart = verts.Count;

                for (int i = 0; i < rows; i++)
                {
                    Vector3 center = data.centerline[i];
                    Vector3 tangent = data.tangents[i];
                    Vector3 side = Vector3.Cross(Vector3.up, tangent);
                    if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
                    side.Normalize();
                    float w = data.widths[i];
                    float length = data.cumulativeLength[i];

                    for (int k = 0; k < cols; k++)
                    {
                        float v = k / (float)bankSeg;
                        // Smoothstep profile: flat at the water edge, rising to bankHeight.
                        float smooth = v * v * (3f - 2f * v);
                        float y = bankHeight * smooth;
                        float xOffset = sideSign * (w * 0.5f + v * bankWidth);
                        verts.Add(center + side * xOffset + Vector3.up * y);

                        // Profile direction (outward + up) crossed with river direction = normal.
                        float dyDv = bankHeight * (6f * v - 6f * v * v);
                        Vector3 profileDir = side * (sideSign * bankWidth) + Vector3.up * dyDv;
                        Vector3 n = Vector3.Cross(profileDir, tangent);
                        if (n.sqrMagnitude < 0.0001f) n = Vector3.up;
                        n.Normalize();
                        if (n.y < 0f) n = -n;
                        normals.Add(n);
                        uvs.Add(new Vector2(v, length));
                    }
                }

                for (int i = 0; i < rows - 1; i++)
                {
                    for (int k = 0; k < bankSeg; k++)
                    {
                        int a = stripStart + i * cols + k;
                        int b = a + 1;
                        int c = a + cols;
                        int d = c + 1;
                        if (sideSign > 0f)
                        {
                            indices.Add(a); indices.Add(c); indices.Add(b);
                            indices.Add(b); indices.Add(c); indices.Add(d);
                        }
                        else
                        {
                            indices.Add(a); indices.Add(b); indices.Add(c);
                            indices.Add(b); indices.Add(d); indices.Add(c);
                        }
                    }
                }
            }

            Mesh mesh = data.bankMesh;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            // Use the triangles property: SetIndices(bool) overload was removed in
            // newer Unity versions (replaced by an int submesh overload), while
            // Mesh.triangles works on every Unity version.
            mesh.triangles = indices.ToArray();
            mesh.RecalculateBounds();
        }

        /// <summary>Sample the whole spline at global t in [0,1] (local space).</summary>
        public static void Sample(IList<RiverControlPoint> points, float tGlobal, bool smooth,
            out Vector3 position, out Vector3 tangent, out float width)
        {
            position = Vector3.zero;
            tangent = Vector3.forward;
            width = 1f;
            if (points == null || points.Count == 0) return;
            if (points.Count == 1)
            {
                position = points[0].position;
                width = points[0].width;
                return;
            }
            float clamped = Mathf.Clamp01(tGlobal);
            float f = clamped * (points.Count - 1);
            int seg = Mathf.Min(Mathf.FloorToInt(f), points.Count - 2);
            float t = f - seg;
            SampleSegment(points, seg, t, smooth, out position, out tangent, out width);
        }

        private static void SampleSegment(IList<RiverControlPoint> points, int i, float t, bool smooth,
            out Vector3 position, out Vector3 tangent, out float width)
        {
            Vector3 p1 = points[i].position;
            Vector3 p2 = points[i + 1].position;
            float w1 = points[i].width;
            float w2 = points[i + 1].width;

            if (!smooth)
            {
                position = Vector3.Lerp(p1, p2, t);
                tangent = (p2 - p1);
                width = Mathf.Lerp(w1, w2, t);
                return;
            }

            Vector3 p0 = points[Mathf.Max(0, i - 1)].position;
            Vector3 p3 = points[Mathf.Min(points.Count - 1, i + 2)].position;
            float w0 = points[Mathf.Max(0, i - 1)].width;
            float w3 = points[Mathf.Min(points.Count - 1, i + 2)].width;

            position = CatmullRom(p0, p1, p2, p3, t);
            tangent = (p2 - p0) * 0.5f;
            if (tangent.sqrMagnitude < 0.0001f) tangent = p2 - p1;
            width = CatmullRomFloat(w0, w1, w2, w3, t);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static float CatmullRomFloat(float p0, float p1, float p2, float p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}
