using System.Collections.Generic;
using NUnit.Framework;
using RiverExtension;
using UnityEngine;

namespace RiverExtension.Tests
{
    public class RiverMeshGeneratorTests
    {
        private static List<RiverControlPoint> StraightPoints()
        {
            return new List<RiverControlPoint>
            {
                new RiverControlPoint(new Vector3(0f, 0f, -10f), 4f),
                new RiverControlPoint(new Vector3(0f, 0f, 0f), 4f),
                new RiverControlPoint(new Vector3(0f, 0f, 10f), 4f),
            };
        }

        [Test]
        public void Build_StraightRiver_ProducesValidMeshes()
        {
            var data = RiverMeshGenerator.Build(StraightPoints(), 12, 8, 3f, 1.2f, 3, true);
            Assert.IsNotNull(data.waterMesh);
            Assert.IsNotNull(data.bankMesh);
            Assert.Greater(data.waterMesh.vertexCount, 0);
            Assert.Greater(data.bankMesh.vertexCount, 0);
            Assert.Greater(data.waterMesh.GetIndices(0).Length, 0);
            Assert.AreEqual(data.waterMesh.vertexCount, data.waterMesh.normals.Length);
            Assert.AreEqual(data.waterMesh.vertexCount, data.waterMesh.uv.Length);
            Assert.AreEqual(data.waterMesh.vertexCount, data.waterMesh.tangents.Length);
            Assert.Greater(data.totalLength, 19f);
            Assert.Less(data.totalLength, 21f);
        }

        [Test]
        public void Build_WaterMesh_FacesUp()
        {
            var data = RiverMeshGenerator.Build(StraightPoints(), 4, 4, 3f, 1.2f, 2, false);
            // All water normals should point up.
            foreach (var n in data.waterMesh.normals)
            {
                Assert.Less(Vector3.Distance(Vector3.up, n), 0.001f);
            }
            // Indices must be in range.
            int[] idx = data.waterMesh.GetIndices(0);
            foreach (int i in idx)
            {
                Assert.GreaterOrEqual(i, 0);
                Assert.Less(i, data.waterMesh.vertexCount);
            }
        }

        [Test]
        public void Build_CatmullRom_CurveStaysBetweenPoints()
        {
            var pts = new List<RiverControlPoint>
            {
                new RiverControlPoint(new Vector3(-5f, 0f, -5f), 3f),
                new RiverControlPoint(new Vector3(5f, 0f, 0f), 3f),
                new RiverControlPoint(new Vector3(-5f, 0f, 5f), 3f),
            };
            var data = RiverMeshGenerator.Build(pts, 16, 4, 2f, 1f, 2, true);
            Assert.Greater(data.centerline.Count, 10);
            // Sampled centerline should not explode far outside control bounds.
            foreach (var p in data.centerline)
            {
                Assert.LessOrEqual(Mathf.Abs(p.x), 8f);
                Assert.LessOrEqual(Mathf.Abs(p.z), 8f);
            }
        }

        [Test]
        public void Sample_EndPointsMatchControlPoints()
        {
            var pts = StraightPoints();
            RiverMeshGenerator.Sample(pts, 0f, true, out Vector3 p0, out _, out float w0);
            RiverMeshGenerator.Sample(pts, 1f, true, out Vector3 p1, out _, out float w1);
            Assert.Less(Vector3.Distance(pts[0].position, p0), 0.001f);
            Assert.Less(Vector3.Distance(pts[pts.Count - 1].position, p1), 0.001f);
            Assert.AreEqual(4f, w0, 0.001f);
            Assert.AreEqual(4f, w1, 0.001f);
        }

        [Test]
        public void Build_TooFewPoints_ReturnsEmptyMeshes()
        {
            var data = RiverMeshGenerator.Build(new List<RiverControlPoint>(), 12, 8, 3f, 1f, 3, true);
            Assert.AreEqual(0, data.waterMesh.vertexCount);
            Assert.AreEqual(0, data.bankMesh.vertexCount);
        }
    }
}
