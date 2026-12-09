using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines.Tests
{
    public class MeshValidityTests : MeshFixture
    {
        [Test]
        public void TubeIsValid([Values] TubeCapMode cap, [Values(3, 8)] int sides, [Values(360f, 180f)] float revolve, [Values] NormalMethod normals, [Values] bool doubleSided, [Values] bool flip)
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(6)));
            tube.CapMode = cap;
            tube.Sides = sides;
            tube.Revolve = revolve;
            tube.NormalMethod = normals;
            tube.DoubleSided = doubleSided;
            tube.FlipFaces = flip;
            tube.RebuildImmediate();
            Assert.That(tube.RingCount, Is.EqualTo(tube.SampleCount));
            var expected = ((tube.RingCount - 1) * sides * 2 + CapTriangles(tube)) * Copies(tube);
            var check = MeshCheck.Surface;
            check.Handedness = cap != TubeCapMode.Round;
            MeshTestUtility.Validate(tube.Mesh, expected, check);
            Assert.That(tube.TriangleCount, Is.EqualTo(expected));
            Assert.That(tube.VertexCount, Is.EqualTo(tube.Mesh.vertexCount));
        }

        [Test]
        public void PathIsValid([Values(1, 4)] int slices, [Values] bool shape, [Values] bool compensate, [Values] NormalMethod normals, [Values] bool doubleSided, [Values] bool flip)
        {
            var path = CreateGenerator<SplinePathMesh>(CreateSpline(MeshTestUtility.Wave(6)));
            path.Slices = slices;
            path.UseShapeCurve = shape;
            path.ShapeExposure = 0.5f;
            path.CompensateCorners = compensate;
            path.NormalMethod = normals;
            path.DoubleSided = doubleSided;
            path.FlipFaces = flip;
            path.RebuildImmediate();
            var expected = (path.RingCount - 1) * slices * 2 * Copies(path);
            MeshTestUtility.Validate(path.Mesh, expected, MeshCheck.Surface);
        }

        [Test]
        public void GeneratorsOnCornersAndClosedSplinesAreValid([Values] SplineType type, [Values] bool closed)
        {
            var straight = type == SplineType.Linear || type == SplineType.Bezier;
            var points = closed ? MeshTestUtility.Corner() : MeshTestUtility.Wave(5);
            if (closed && !straight)
            {
                for (var i = 0; i < points.Length; i++) points[i].Position *= 3f;
            }
            var spline = CreateSpline(points, type, straight ? 6 : 16, closed);
            var tube = CreateGenerator<SplineTube>(spline);
            tube.CapMode = closed ? TubeCapMode.None : TubeCapMode.Flat;
            tube.RebuildImmediate();
            MeshTestUtility.Validate(tube.Mesh, (Strips(tube) * tube.Sides * 2 + CapTriangles(tube)), MeshCheck.Surface);
            var path = CreateGenerator<SplinePathMesh>(spline);
            path.CompensateCorners = true;
            path.RebuildImmediate();
            MeshTestUtility.Validate(path.Mesh, Strips(path) * 2, MeshCheck.Surface);
        }

        [Test]
        public void FlipFacesReversesTrianglesAndNormals([Values] bool tube)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            SplineMeshGenerator generator = tube ? CreateGenerator<SplineTube>(spline) : CreateGenerator<SplinePathMesh>(spline);
            var normals = generator.Mesh.normals;
            var indices = generator.Mesh.GetIndices(0);
            generator.FlipFaces = true;
            generator.RebuildImmediate();
            var flippedNormals = generator.Mesh.normals;
            var flipped = generator.Mesh.GetIndices(0);
            for (var i = 0; i < normals.Length; i++) Assert.That(Vector3.Distance(normals[i], -flippedNormals[i]), Is.LessThan(1e-5f));
            for (var t = 0; t < indices.Length; t += 3)
            {
                Assert.That(flipped[t], Is.EqualTo(indices[t]));
                Assert.That(flipped[t + 1], Is.EqualTo(indices[t + 2]));
                Assert.That(flipped[t + 2], Is.EqualTo(indices[t + 1]));
            }
        }

        [Test]
        public void DoubleSidedAddsABackFace([Values] bool tube)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            SplineMeshGenerator generator = tube ? CreateGenerator<SplineTube>(spline) : CreateGenerator<SplinePathMesh>(spline);
            var vertexCount = generator.VertexCount;
            var triangleCount = generator.TriangleCount;
            generator.DoubleSided = true;
            generator.RebuildImmediate();
            Assert.That(generator.VertexCount, Is.EqualTo(vertexCount * 2));
            Assert.That(generator.TriangleCount, Is.EqualTo(triangleCount * 2));
            var vertices = generator.Mesh.vertices;
            var normals = generator.Mesh.normals;
            for (var i = 0; i < vertexCount; i++)
            {
                Assert.That(vertices[i + vertexCount], Is.EqualTo(vertices[i]));
                Assert.That(Vector3.Distance(normals[i], -normals[i + vertexCount]), Is.LessThan(1e-5f));
            }
        }

        [Test]
        public void LargeMeshesSwitchToThirtyTwoBitIndices()
        {
            var points = new ControlPoint[400];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, math.sin(i * 0.3f) * 3f, math.cos(i * 0.2f) * 2f));
            var spline = CreateSpline(points, SplineType.CatmullRom, 12);
            var tube = CreateGenerator<SplineTube>(spline);
            tube.Sides = 16;
            tube.Size = 0.5f;
            tube.RebuildImmediate();
            Assert.That(tube.VertexCount, Is.GreaterThan(65535));
            Assert.That(tube.Mesh.indexFormat, Is.EqualTo(IndexFormat.UInt32));
            MeshTestUtility.Validate(tube.Mesh, (tube.RingCount - 1) * 32, MeshCheck.Surface);
            spline.SampleRate = 2;
            spline.RebuildImmediate();
            tube.RebuildImmediate();
            Assert.That(tube.VertexCount, Is.LessThanOrEqualTo(65535));
            Assert.That(tube.Mesh.indexFormat, Is.EqualTo(IndexFormat.UInt16));
            MeshTestUtility.Validate(tube.Mesh, (tube.RingCount - 1) * 32, MeshCheck.Surface);
        }

        [Test]
        public void MissingOrShortSplineClearsTheMesh()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            var tube = CreateGenerator<SplineTube>(spline);
            Assert.That(tube.VertexCount, Is.GreaterThan(0));
            tube.Spline = null;
            tube.RebuildImmediate();
            Assert.That(tube.VertexCount, Is.EqualTo(0));
            Assert.That(tube.Mesh.vertexCount, Is.EqualTo(0));
            tube.Spline = spline;
            tube.RebuildImmediate();
            Assert.That(tube.Mesh.vertexCount, Is.GreaterThan(0));
            spline.SetPoints(new[] { new ControlPoint(float3.zero) }, SplineSpace.Local);
            spline.RebuildImmediate();
            tube.RebuildImmediate();
            Assert.That(tube.Mesh.vertexCount, Is.EqualTo(0));
        }

        [Test]
        public void NewGeneratorsAreValid([Values(0, 1, 2, 3)] int kind, [Values] NormalMethod normals, [Values] bool doubleSided, [Values] bool flip)
        {
            SplineMeshGenerator generator;
            Mesh box = null;
            if (kind == 0)
            {
                var ring = new ControlPoint[10];
                for (var i = 0; i < ring.Length; i++) ring[i] = new ControlPoint(new float3(4f * math.cos(i * 0.6283f), 0f, 4f * math.sin(i * 0.6283f) * (i % 2 == 0 ? 1f : 0.6f)));
                var surface = CreateGenerator<SplineSurface>(CreateSpline(ring, SplineType.CatmullRom, 6, true));
                surface.Extrude = 1f;
                surface.Expand = 0.3f;
                generator = surface;
            }
            else if (kind == 1)
            {
                box = MeshTestUtility.SegmentedBox(6, 2f, 0.4f, true, true);
                var extrude = CreateGenerator<SplineExtrude>(CreateSpline(MeshTestUtility.Wave(5)));
                var channel = extrude.AddChannel();
                channel.AddMesh(box).RemoveInnerFaces = true;
                channel.AutoCount = true;
                generator = extrude;
            }
            else if (kind == 2)
            {
                var waveform = CreateGenerator<SplineWaveform>(CreateSpline(MeshTestUtility.Wave(5)));
                waveform.Slices = 3;
                generator = waveform;
            }
            else
            {
                var loft = CreateGenerator<SplineLoft>(CreateSpline(MeshTestUtility.Wave(5)));
                for (var r = 1; r < 3; r++)
                {
                    var points = MeshTestUtility.Wave(5);
                    for (var i = 0; i < points.Length; i++) points[i].Position += new float3(0f, r, r * 3f);
                    loft.AddRail(CreateSpline(points));
                }
                loft.SeparateMaterialIds = true;
                generator = loft;
            }
            generator.NormalMethod = normals;
            generator.DoubleSided = doubleSided;
            generator.FlipFaces = flip;
            generator.RebuildImmediate();
            Assert.That(generator.TriangleCount, Is.GreaterThan(0));
            MeshTestUtility.Validate(generator.Mesh, generator.TriangleCount, MeshCheck.Surface);
            if (box != null) Object.DestroyImmediate(box);
        }
    }
}
