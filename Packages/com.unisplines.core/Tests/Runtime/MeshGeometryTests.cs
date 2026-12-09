using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class MeshGeometryTests : MeshFixture
    {
        [Test]
        public void TubeVerticesLieAtHalfTheScaledSampleSize()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(6)));
            tube.Size = 1.5f;
            tube.Sides = 10;
            tube.RebuildImmediate();
            var vertices = tube.Mesh.vertices;
            var normals = tube.Mesh.normals;
            Assert.That(tube.RingCount, Is.EqualTo(tube.SampleCount));
            for (var ring = 0; ring < tube.RingCount; ring++)
            {
                tube.GetSample(ring, out var sample);
                for (var j = 0; j <= tube.Sides; j++)
                {
                    float3 vertex = vertices[ring * (tube.Sides + 1) + j];
                    var offset = vertex - sample.Position;
                    Assert.That(math.length(offset), Is.EqualTo(1.5f * sample.Size * 0.5f).Within(1e-3f));
                    Assert.That(math.abs(math.dot(offset, sample.Forward)), Is.LessThan(1e-3f));
                    Assert.That(math.distance(math.normalize(offset), (float3)normals[ring * (tube.Sides + 1) + j]), Is.LessThan(1e-3f));
                }
            }
        }

        [Test]
        public void PathHasTheScaledWidthAndFollowsTheFrame()
        {
            var path = CreateGenerator<SplinePathMesh>(CreateSpline(MeshTestUtility.Wave(6)));
            path.Size = 2f;
            path.Slices = 3;
            path.RebuildImmediate();
            var vertices = path.Mesh.vertices;
            var normals = path.Mesh.normals;
            for (var ring = 0; ring < path.RingCount; ring++)
            {
                path.GetSample(ring, out var sample);
                var left = (float3)vertices[ring * 4];
                var right = (float3)vertices[ring * 4 + 3];
                Assert.That(math.distance(left, right), Is.EqualTo(2f * sample.Size).Within(1e-3f));
                Assert.That(math.dot(math.normalize(right - left), sample.Right), Is.GreaterThan(0.9999f));
                Assert.That(math.distance((left + right) * 0.5f, sample.Position), Is.LessThan(1e-3f));
                for (var k = 0; k < 4; k++) Assert.That(math.distance((float3)normals[ring * 4 + k], sample.Up), Is.LessThan(1e-3f));
            }
        }

        [Test]
        public void OffsetAndRotationMoveTheCrossSection()
        {
            var path = CreateGenerator<SplinePathMesh>(CreateSpline(MeshTestUtility.Wave(6)));
            path.Rotation = 90f;
            path.Offset = new float3(0f, 2f, 0f);
            path.RebuildImmediate();
            var vertices = path.Mesh.vertices;
            path.GetSample(3, out var sample);
            var left = (float3)vertices[6];
            var right = (float3)vertices[7];
            Assert.That(math.abs(math.dot(math.normalize(right - left), sample.Up)), Is.GreaterThan(0.999f));
            var center = (left + right) * 0.5f;
            Assert.That(math.length(center - sample.Position), Is.EqualTo(2f).Within(1e-3f));
            Assert.That(math.abs(math.dot(math.normalize(center - sample.Position), sample.Right)), Is.GreaterThan(0.999f));
        }

        [Test]
        public void HalfRevolveIsAnOpenTroughBelowTheSpline()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(5)));
            tube.Revolve = 180f;
            tube.Sides = 8;
            tube.RebuildImmediate();
            var vertices = tube.Mesh.vertices;
            for (var ring = 0; ring < tube.RingCount; ring++)
            {
                tube.GetSample(ring, out var sample);
                var radius = sample.Size * 0.5f;
                var lowest = 0f;
                for (var j = 0; j <= 8; j++)
                {
                    var height = math.dot((float3)vertices[ring * 9 + j] - sample.Position, sample.Up);
                    Assert.That(height, Is.LessThan(1e-3f));
                    lowest = math.min(lowest, height);
                }
                Assert.That(lowest, Is.EqualTo(-radius).Within(1e-3f));
                Assert.That(math.dot((float3)vertices[ring * 9] - sample.Position, sample.Right), Is.EqualTo(-radius).Within(1e-3f));
                Assert.That(math.dot((float3)vertices[ring * 9 + 8] - sample.Position, sample.Right), Is.EqualTo(radius).Within(1e-3f));
            }
        }

        [Test]
        public void CapsCloseTheTube([Values(TubeCapMode.Flat, TubeCapMode.Round)] TubeCapMode cap, [Values(3, 7, 16)] int sides)
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(5)));
            tube.CapMode = cap;
            tube.Sides = sides;
            tube.RebuildImmediate();
            MeshTestUtility.AssertWatertight(tube.Mesh);
            var vertices = tube.Mesh.vertices;
            tube.GetSample(tube.SampleCount - 1, out var end);
            var apex = (float3)vertices[vertices.Length - 1];
            var expected = cap == TubeCapMode.Round ? end.Size * 0.5f : 0f;
            Assert.That(math.dot(apex - end.Position, end.Forward), Is.EqualTo(expected).Within(1e-3f));
            tube.Revolve = 270f;
            tube.RebuildImmediate();
            MeshTestUtility.Validate(tube.Mesh, (tube.RingCount - 1) * sides * 2 + CapTriangles(tube), new MeshCheck { Winding = true, Tangents = true, MinArea = 1e-9f });
        }

        [Test]
        public void ShapeCurveOffsetsSlicesAlongUp()
        {
            var path = CreateGenerator<SplinePathMesh>(CreateSpline(MeshTestUtility.Wave(5)));
            path.Slices = 4;
            path.UseShapeCurve = true;
            path.ShapeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            path.ShapeExposure = 2f;
            path.RebuildImmediate();
            var vertices = path.Mesh.vertices;
            var normals = path.Mesh.normals;
            path.GetSample(2, out var sample);
            for (var k = 0; k <= 4; k++)
            {
                var offset = (float3)vertices[2 * 5 + k] - sample.Position;
                Assert.That(math.dot(offset, sample.Up), Is.EqualTo(2f * k / 4f).Within(2e-3f));
                Assert.That(math.dot(offset, sample.Right), Is.EqualTo((k / 4f - 0.5f) * sample.Size).Within(2e-3f));
                var slope = new float3(sample.Right * sample.Size + sample.Up * 2f);
                Assert.That(math.abs(math.dot((float3)normals[2 * 5 + k], math.normalize(slope))), Is.LessThan(1e-3f));
            }
        }

        [Test]
        public void LinearCornersDuplicateTheRing()
        {
            var spline = CreateSpline(MeshTestUtility.Corner(), SplineType.Linear, 4);
            var tube = CreateGenerator<SplineTube>(spline);
            tube.Sides = 8;
            tube.RebuildImmediate();
            Assert.That(tube.RingCount, Is.EqualTo(tube.SampleCount + 1));
            var rings = tube.RingArray;
            var corner = -1;
            for (var i = 1; i < rings.Length; i++)
            {
                if (rings[i].Strip < 0) corner = i;
            }
            Assert.That(corner, Is.GreaterThan(0));
            Assert.That(math.distance(rings[corner - 1].Position, new float3(6f, 0f, 0f)), Is.LessThan(1e-4f));
            Assert.That(math.distance(rings[corner - 1].Forward, new float3(1f, 0f, 0f)), Is.LessThan(1e-4f));
            Assert.That(math.distance(rings[corner].Forward, new float3(0f, 0f, 1f)), Is.LessThan(1e-4f));
            var vertices = tube.Mesh.vertices;
            var normals = tube.Mesh.normals;
            for (var j = 0; j <= 8; j++)
            {
                var incoming = (corner - 1) * 9 + j;
                var outgoing = corner * 9 + j;
                Assert.That(Vector3.Distance(vertices[incoming], vertices[outgoing]), Is.LessThan(1e-4f));
                Assert.That(math.abs(normals[incoming].x), Is.LessThan(1e-4f));
                Assert.That(math.abs(normals[outgoing].z), Is.LessThan(1e-4f));
            }
            MeshTestUtility.Validate(tube.Mesh, Strips(tube) * 16, MeshCheck.Surface);
        }

        [Test]
        public void LateralOffsetFollowsBothFramesAtACorner()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Corner(), SplineType.Linear, 4));
            tube.Offset = new float3(1f, 0f, 0f);
            tube.RebuildImmediate();
            var rings = tube.RingArray;
            for (var i = 1; i < rings.Length; i++)
            {
                if (rings[i].Strip >= 0) continue;
                Assert.That(math.distance(rings[i - 1].Position, new float3(6f, 0f, -1f)), Is.LessThan(1e-4f));
                Assert.That(math.distance(rings[i].Position, new float3(7f, 0f, 0f)), Is.LessThan(1e-4f));
            }
            MeshTestUtility.Validate(tube.Mesh, Strips(tube) * tube.Sides * 2, MeshCheck.Surface);
        }

        [Test]
        public void CompensatedPathKeepsItsWidthAcrossCorners([Values] bool compensate)
        {
            var path = CreateGenerator<SplinePathMesh>(CreateSpline(MeshTestUtility.Corner(), SplineType.Linear, 4));
            path.CompensateCorners = compensate;
            path.RebuildImmediate();
            var rings = path.RingArray;
            var corner = -1;
            for (var i = 1; i < rings.Length; i++)
            {
                if (rings[i].Strip < 0) corner = i;
            }
            var vertices = path.Mesh.vertices;
            var incomingRight = (float3)vertices[(corner - 1) * 2 + 1];
            var outgoingRight = (float3)vertices[corner * 2 + 1];
            if (compensate)
            {
                Assert.That(math.distance(incomingRight, outgoingRight), Is.LessThan(1e-4f));
                Assert.That(math.abs(incomingRight.z), Is.EqualTo(0.5f).Within(1e-4f));
                Assert.That(math.abs(outgoingRight.x - 6f), Is.EqualTo(0.5f).Within(1e-4f));
            }
            else
            {
                Assert.That(math.distance(incomingRight, outgoingRight), Is.GreaterThan(0.1f));
            }
        }

        [Test]
        public void MeshScaleRegionScalesTheCrossSection()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(6)));
            tube.MeshScaleRegion.Keys = new[] { new MeshScaleKey(new ModifierRegion(0.4, 0.6), new float3(2f, 3f, 1f)) };
            tube.Sides = 4;
            tube.RebuildImmediate();
            var vertices = tube.Mesh.vertices;
            var checkedInside = 0;
            for (var ring = 0; ring < tube.RingCount; ring++)
            {
                tube.GetSample(ring, out var sample);
                var radius = sample.Size * 0.5f;
                var inside = sample.Percent > 0.4 && sample.Percent < 0.6;
                var scale = inside ? new float2(2f, 3f) : sample.Percent < 0.4 || sample.Percent > 0.6 ? new float2(1f) : new float2(-1f);
                if (scale.x < 0f) continue;
                checkedInside += inside ? 1 : 0;
                var bottom = (float3)vertices[ring * 5 + 2] - sample.Position;
                var right = (float3)vertices[ring * 5 + 3] - sample.Position;
                Assert.That(math.dot(bottom, -sample.Up), Is.EqualTo(radius * scale.y).Within(1e-3f));
                Assert.That(math.dot(right, sample.Right), Is.EqualTo(radius * scale.x).Within(1e-3f));
            }
            Assert.That(checkedInside, Is.GreaterThan(0));
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator MeshScaleKeysChangedAtRuntimeRebuild()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(6)));
            yield return null;
            var builds = tube.GenerateCount;
            var bounds = tube.Mesh.bounds;
            tube.MeshScaleRegion.Keys = new[] { new MeshScaleKey(new ModifierRegion(0.0, 1.0), new float3(4f, 4f, 1f)) };
            yield return null;
            yield return null;
            Assert.That(tube.GenerateCount, Is.EqualTo(builds + 1));
            Assert.That(tube.Mesh.bounds.size.y, Is.GreaterThan(bounds.size.y * 1.5f));
        }

        SplineContainer Circle()
        {
            var points = new ControlPoint[6];
            for (var i = 0; i < points.Length; i++)
            {
                var angle = 2f * math.PI * i / points.Length;
                points[i] = new ControlPoint(new float3(4f * math.cos(angle), 0f, 4f * math.sin(angle)));
            }
            return CreateSpline(points, SplineType.CatmullRom, 10, true);
        }

        [Test]
        public void NegativeSizeClampsToZero()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(4)));
            tube.Size = -2f;
            Assert.That(tube.Size, Is.EqualTo(0f));
        }

        [Test]
        public void RecalculatedNormalsJoinWhereAClosedSplineMeetsItself([Values] bool tube)
        {
            var spline = Circle();
            SplineMeshGenerator generator = tube ? CreateGenerator<SplineTube>(spline) : CreateGenerator<SplinePathMesh>(spline);
            generator.NormalMethod = NormalMethod.Recalculate;
            generator.RebuildImmediate();
            var rings = generator.RingArray;
            var last = rings.Length - 1;
            Assert.That(math.distance(rings[0].Position, rings[last].Position), Is.LessThan(1e-4f));
            var columns = generator.VertexCount / rings.Length;
            Assert.That(columns * rings.Length, Is.EqualTo(generator.VertexCount));
            var vertices = generator.Mesh.vertices;
            var normals = generator.Mesh.normals;
            for (var j = 0; j < columns; j++)
            {
                Assert.That(Vector3.Distance(vertices[j], vertices[last * columns + j]), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(normals[j], normals[last * columns + j]), Is.LessThan(1e-4f), $"column {j}");
            }
        }

        [Test]
        public void ClosedSplineWithAFullClipGetsNoCaps([Values(TubeCapMode.Flat, TubeCapMode.Round)] TubeCapMode cap)
        {
            var tube = CreateGenerator<SplineTube>(Circle());
            tube.CapMode = cap;
            tube.RebuildImmediate();
            Assert.That(tube.VertexCount, Is.EqualTo(tube.RingCount * (tube.Sides + 1)));
            Assert.That(tube.TriangleCount, Is.EqualTo(Strips(tube) * tube.Sides * 2));
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, MeshCheck.Surface);
            tube.Clip = new ClipRange(0.1, 0.9);
            tube.RebuildImmediate();
            Assert.That(tube.VertexCount, Is.EqualTo((tube.RingCount + 2 * tube.CapRows) * (tube.Sides + 1) + 2));
            Assert.That(tube.TriangleCount, Is.EqualTo(Strips(tube) * tube.Sides * 2 + CapTriangles(tube)));
        }
    }
}
