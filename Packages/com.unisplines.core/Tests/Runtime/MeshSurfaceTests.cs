using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class MeshSurfaceTests : MeshFixture
    {
        static ControlPoint[] Outline(float2[] corners, bool clockwise)
        {
            var points = new ControlPoint[corners.Length];
            for (var i = 0; i < corners.Length; i++)
            {
                var corner = corners[clockwise ? corners.Length - 1 - i : i];
                points[i] = new ControlPoint(new float3(corner.x, 0f, corner.y));
            }
            return points;
        }

        static float PolygonArea(float2[] corners)
        {
            var area = 0f;
            for (var i = 0; i < corners.Length; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % corners.Length];
                area += a.x * b.y - b.x * a.y;
            }
            return math.abs(area) * 0.5f;
        }

        static float MeshArea(Mesh mesh, int firstTriangle, int triangleCount)
        {
            var vertices = mesh.vertices;
            var indices = mesh.GetIndices(0);
            var area = 0f;
            for (var t = firstTriangle; t < firstTriangle + triangleCount; t++)
            {
                float3 a = vertices[indices[t * 3]];
                float3 b = vertices[indices[t * 3 + 1]];
                float3 c = vertices[indices[t * 3 + 2]];
                area += 0.5f * math.length(math.cross(b - a, c - a));
            }
            return area;
        }

        static float2[] Square(float side)
        {
            return new[] { new float2(0f, 0f), new float2(side, 0f), new float2(side, side), new float2(0f, side) };
        }

        static float2[] LShape()
        {
            return new[] { new float2(0f, 0f), new float2(4f, 0f), new float2(4f, 1f), new float2(1f, 1f), new float2(1f, 3f), new float2(0f, 3f) };
        }

        static float2[] Star(int tips)
        {
            var corners = new float2[tips * 2];
            for (var i = 0; i < corners.Length; i++)
            {
                var angle = math.PI * i / tips;
                var radius = i % 2 == 0 ? 5f : 2f;
                corners[i] = new float2(math.cos(angle), math.sin(angle)) * radius;
            }
            return corners;
        }

        static float2[] Comb(int teeth)
        {
            var corners = new float2[teeth * 4 + 2];
            var index = 0;
            corners[index++] = new float2(0f, 0f);
            for (var t = 0; t < teeth; t++)
            {
                corners[index++] = new float2(t * 2f, 5f);
                corners[index++] = new float2(t * 2f + 1f, 5f);
                corners[index++] = new float2(t * 2f + 1f, 1f);
                corners[index++] = new float2(t * 2f + 2f, 1f);
            }
            corners[index] = new float2(teeth * 2f, 0f);
            return corners;
        }

        static float2[] Spiral(int turns, int steps)
        {
            var count = turns * steps;
            var corners = new float2[count * 2];
            for (var i = 0; i < count; i++)
            {
                var angle = 2f * math.PI * i / steps;
                var radius = 2f + 1.5f * angle;
                corners[i] = new float2(math.cos(angle), math.sin(angle)) * radius;
                corners[corners.Length - 1 - i] = new float2(math.cos(angle), math.sin(angle)) * (radius + 0.8f);
            }
            return corners;
        }

        SplineSurface CreateSurface(float2[] corners, bool clockwise, int sampleRate = 1, bool closed = true)
        {
            var spline = CreateSpline(Outline(corners, clockwise), SplineType.Linear, sampleRate, closed);
            return CreateGenerator<SplineSurface>(spline);
        }

        static void AssertFlatUp(Mesh mesh)
        {
            var normals = mesh.normals;
            for (var i = 0; i < normals.Length; i++) Assert.That(math.distance(normals[i], new float3(0f, 1f, 0f)), Is.LessThan(1e-4f), $"normal {i}");
        }

        [Test]
        public void FillAreaEqualsThePolygonArea([Values(0, 1, 2, 3)] int shape, [Values] bool clockwise, [Values(1, 4)] int sampleRate)
        {
            var corners = shape == 0 ? Square(3f) : shape == 1 ? LShape() : shape == 2 ? Star(6) : Comb(5);
            var surface = CreateSurface(corners, clockwise, sampleRate);
            var mesh = surface.Mesh;
            Assert.That(surface.TriangleCount, Is.GreaterThan(0));
            Assert.That(MeshArea(mesh, 0, surface.TriangleCount), Is.EqualTo(PolygonArea(corners)).Within(PolygonArea(corners) * 1e-4f));
            MeshTestUtility.Validate(mesh, surface.TriangleCount, MeshCheck.Surface);
            AssertFlatUp(mesh);
            if (sampleRate == 1) Assert.That(surface.TriangleCount, Is.EqualTo(corners.Length - 2));
        }

        [Test]
        public void CapUVsArePlanarWithTheBaseTransform()
        {
            var surface = CreateSurface(LShape(), false);
            surface.UVScale = new float2(0.5f, 2f);
            surface.UVOffset = new float2(1f, 0f);
            surface.RebuildImmediate();
            var vertices = surface.Mesh.vertices;
            var uvs = surface.Mesh.uv;
            for (var i = 0; i < vertices.Length; i++)
            {
                Assert.That(uvs[i].x, Is.EqualTo(vertices[i].x * 0.5f + 1f).Within(1e-4f));
                Assert.That(uvs[i].y, Is.EqualTo((3f - vertices[i].z) * 2f).Within(1e-4f));
            }
            MeshTestUtility.Validate(surface.Mesh, surface.TriangleCount, MeshCheck.Surface);
        }

        [Test]
        public void TwoDimensionalSplinesFillInTheirPlane()
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(3f, 0f, 0f)), new ControlPoint(new float3(3f, 2f, 0f)), new ControlPoint(new float3(0f, 2f, 0f)) };
            var spline = CreateSpline(points, SplineType.Linear, 2, true);
            spline.Is2D = true;
            spline.RebuildImmediate();
            var surface = CreateGenerator<SplineSurface>(spline);
            Assert.That(MeshArea(surface.Mesh, 0, surface.TriangleCount), Is.EqualTo(6f).Within(1e-4f));
            var normal = surface.Mesh.normals[0];
            Assert.That(math.abs(normal.z), Is.EqualTo(1f).Within(1e-4f));
            MeshTestUtility.Validate(surface.Mesh, surface.TriangleCount, MeshCheck.Surface);
        }

        [Test]
        public void SpiralAndLargeCircleTriangulateCompletely([Values] bool clockwise)
        {
            var spiral = Spiral(3, 40);
            var surface = CreateSurface(spiral, clockwise);
            Assert.That(surface.TriangleCount, Is.EqualTo(spiral.Length - 2));
            Assert.That(MeshArea(surface.Mesh, 0, surface.TriangleCount), Is.EqualTo(PolygonArea(spiral)).Within(PolygonArea(spiral) * 1e-3f));
            MeshTestUtility.Validate(surface.Mesh, surface.TriangleCount, MeshCheck.Surface);
            var circle = new float2[5000];
            for (var i = 0; i < circle.Length; i++) circle[i] = new float2(math.cos(2f * math.PI * i / circle.Length), math.sin(2f * math.PI * i / circle.Length)) * 50f;
            var large = CreateSurface(circle, clockwise);
            Assert.That(large.TriangleCount, Is.EqualTo(circle.Length - 2));
            Assert.That(MeshArea(large.Mesh, 0, large.TriangleCount), Is.EqualTo(PolygonArea(circle)).Within(PolygonArea(circle) * 1e-3f));
            MeshTestUtility.Validate(large.Mesh, large.TriangleCount, new MeshCheck { Winding = true, Tangents = true, Handedness = true, MinArea = 0f });
        }

        [Test]
        public void SelfIntersectingOutlineFinishesWithBestEffortOutput()
        {
            var corners = new float2[64];
            for (var i = 0; i < corners.Length; i++)
            {
                var angle = 2f * math.PI * i / corners.Length;
                corners[i] = new float2(math.sin(angle), math.sin(angle) * math.cos(angle)) * 10f;
            }
            var surface = CreateSurface(corners, false);
            Assert.That(surface.TriangleCount, Is.GreaterThan(0));
            Assert.That(surface.TriangleCount, Is.LessThanOrEqualTo(corners.Length - 2));
            MeshTestUtility.Validate(surface.Mesh, surface.TriangleCount, new MeshCheck { MinArea = -1f });
        }

        [Test]
        public void DuplicateSamplesAndAnOpenSplineAreHandled()
        {
            var points = new[] { new float2(0f, 0f), new float2(4f, 0f), new float2(4f, 0f), new float2(4f, 3f) };
            var surface = CreateSurface(points, false, 1, false);
            Assert.That(surface.TriangleCount, Is.EqualTo(1));
            Assert.That(MeshArea(surface.Mesh, 0, 1), Is.EqualTo(6f).Within(1e-4f));
            MeshTestUtility.Validate(surface.Mesh, 1, MeshCheck.Surface);
        }

        [Test]
        public void ExpandOffsetsTheOutlineByTheAmount([Values(0.5f, -0.5f)] float expand, [Values] bool clockwise)
        {
            var surface = CreateSurface(Square(4f), clockwise);
            surface.Expand = expand;
            surface.RebuildImmediate();
            var side = 4f + 2f * expand;
            Assert.That(MeshArea(surface.Mesh, 0, surface.TriangleCount), Is.EqualTo(side * side).Within(1e-3f));
            var bounds = surface.Mesh.bounds;
            Assert.That(bounds.size.x, Is.EqualTo(side).Within(1e-4f));
            Assert.That(bounds.min.x, Is.EqualTo(-expand).Within(1e-4f));
        }

        [Test]
        public void ExtrudeAddsAFarFaceAndHardSideWalls([Values(1.5f, -1.5f)] float extrude, [Values] bool clockwise)
        {
            var surface = CreateSurface(Square(4f), clockwise);
            surface.Extrude = extrude;
            surface.SideUVScale = new float2(0.5f, 2f);
            surface.RebuildImmediate();
            var mesh = surface.Mesh;
            Assert.That(surface.TriangleCount, Is.EqualTo(2 + 2 + 4 * 2));
            Assert.That(mesh.vertexCount, Is.EqualTo(4 + 4 + 2 * 4 * 2));
            MeshTestUtility.Validate(mesh, surface.TriangleCount, MeshCheck.Surface);
            MeshTestUtility.AssertWatertight(mesh);
            var bounds = mesh.bounds;
            Assert.That(bounds.size.y, Is.EqualTo(math.abs(extrude)).Within(1e-4f));
            Assert.That(bounds.min.y, Is.EqualTo(math.min(0f, -extrude)).Within(1e-4f));
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uvs = mesh.uv;
            for (var i = 0; i < 4; i++) Assert.That(normals[i].y, Is.EqualTo(extrude > 0f ? 1f : -1f).Within(1e-4f));
            for (var i = 4; i < 8; i++) Assert.That(normals[i].y, Is.EqualTo(extrude > 0f ? -1f : 1f).Within(1e-4f));
            for (var i = 8; i < vertices.Length; i++)
            {
                Assert.That(normals[i].y, Is.EqualTo(0f).Within(1e-4f), "walls are vertical");
                var depth = math.abs(vertices[i].y);
                Assert.That(uvs[i].y, Is.EqualTo(depth * 2f).Within(1e-4f), "V runs across the thickness");
            }
            for (var corner = 0; corner < 4; corner++)
            {
                var incoming = normals[8 + 2 * corner];
                var outgoing = normals[8 + 2 * corner + 1];
                Assert.That(Vector3.Dot(incoming, outgoing), Is.EqualTo(0f).Within(1e-4f), "corner columns keep their own normals");
                Assert.That(Vector3.Distance(vertices[8 + 2 * corner], vertices[8 + 2 * corner + 1]), Is.LessThan(1e-5f));
            }
            for (var corner = 1; corner < 4; corner++) Assert.That(uvs[8 + 2 * corner + 1].x, Is.EqualTo(corner * 4f * 0.5f).Within(1e-4f), "U runs along the outline by distance");
            Assert.That(uvs[8].x, Is.EqualTo(16f * 0.5f).Within(1e-4f), "the closing edge ends at the outline length");
        }

        [Test]
        public void SmoothOutlinesShareWallNormals()
        {
            var circle = new float2[32];
            for (var i = 0; i < circle.Length; i++) circle[i] = new float2(math.cos(2f * math.PI * i / circle.Length), math.sin(2f * math.PI * i / circle.Length)) * 3f;
            var surface = CreateSurface(circle, false);
            surface.Extrude = 1f;
            surface.RebuildImmediate();
            var normals = surface.Mesh.normals;
            var first = 2 * circle.Length;
            for (var i = 0; i < circle.Length; i++) Assert.That(Vector3.Distance(normals[first + 2 * i], normals[first + 2 * i + 1]), Is.LessThan(1e-4f));
            MeshTestUtility.Validate(surface.Mesh, surface.TriangleCount, MeshCheck.Surface);
            MeshTestUtility.AssertWatertight(surface.Mesh);
        }

        [Test]
        public void ExtrudePathSweepsTheOutlineWithCapsAtBothEnds()
        {
            var surface = CreateSurface(Square(2f), false);
            var pathPoints = new[] { new ControlPoint(new float3(1f, 0f, 1f)), new ControlPoint(new float3(1f, -4f, 1f)), new ControlPoint(new float3(5f, -8f, 1f)) };
            for (var i = 0; i < pathPoints.Length; i++) pathPoints[i].Normal = new float3(0f, 0f, 1f);
            var path = CreateSpline(pathPoints, SplineType.CatmullRom, 8);
            surface.ExtrudePath = path;
            surface.RebuildImmediate();
            var rings = path.Native.SampleCount;
            var mesh = surface.Mesh;
            Assert.That(mesh.vertexCount, Is.EqualTo(4 + 4 + 2 * 4 * rings));
            Assert.That(surface.TriangleCount, Is.EqualTo(2 + 2 + 4 * (rings - 1) * 2));
            MeshTestUtility.Validate(mesh, surface.TriangleCount, MeshCheck.Surface);
            MeshTestUtility.AssertWatertight(mesh);
            var vertices = mesh.vertices;
            for (var i = 0; i < 4; i++) Assert.That(vertices[i].y, Is.EqualTo(0f).Within(1e-4f));
            var end = path.EvaluatePosition(1.0);
            var center = float3.zero;
            for (var i = 4; i < 8; i++) center += (float3)vertices[i];
            Assert.That(math.distance(center / 4f, end), Is.LessThan(1e-3f));
            var builds = surface.GenerateCount;
            path.SetPointPosition(2, new float3(6f, -9f, 1f), SplineSpace.Local);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(surface.GenerateCount, Is.GreaterThan(builds));
        }

        [Test]
        public void DestroyingTheExtrudePathRemovesItsWalls()
        {
            var surface = CreateSurface(Square(2f), false);
            var flatVertices = surface.Mesh.vertexCount;
            var pathPoints = new[] { new ControlPoint(new float3(1f, 0f, 1f)), new ControlPoint(new float3(1f, -4f, 1f)), new ControlPoint(new float3(5f, -8f, 1f)) };
            for (var i = 0; i < pathPoints.Length; i++) pathPoints[i].Normal = new float3(0f, 0f, 1f);
            var path = CreateSpline(pathPoints, SplineType.CatmullRom, 8);
            surface.ExtrudePath = path;
            surface.RebuildImmediate();
            Assert.That(surface.Mesh.vertexCount, Is.GreaterThan(flatVertices));
            Object.DestroyImmediate(path.gameObject);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(surface.Mesh.vertexCount, Is.EqualTo(flatVertices));
            Assert.That(surface.TriangleCount, Is.EqualTo(2));
        }
    }
}
