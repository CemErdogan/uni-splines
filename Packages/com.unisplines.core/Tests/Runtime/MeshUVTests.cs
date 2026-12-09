using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class MeshUVTests : MeshFixture
    {
        SplinePathMesh CreatePath(UVMode mode, double from, double to)
        {
            var path = CreateGenerator<SplinePathMesh>(CreateSpline(MeshTestUtility.Uneven(), SplineType.CatmullRom, 6));
            path.UVMode = mode;
            path.SetClipRange(from, to);
            path.RebuildImmediate();
            return path;
        }

        static float FirstU(SplinePathMesh path)
        {
            return path.Mesh.uv[0].x;
        }

        static float LastU(SplinePathMesh path)
        {
            return path.Mesh.uv[(path.RingCount - 1) * 2].x;
        }

        [Test]
        public void ClipRunsFromZeroToOneByPercent([Values(0.0, 0.2)] double from)
        {
            var path = CreatePath(UVMode.Clip, from, 0.8);
            var uvs = path.Mesh.uv;
            for (var ring = 0; ring < path.RingCount; ring++)
            {
                path.GetSample(ring, out var sample);
                Assert.That(uvs[ring * 2].x, Is.EqualTo((float)sample.Percent).Within(1e-5f));
                Assert.That(uvs[ring * 2].y, Is.EqualTo(0f));
                Assert.That(uvs[ring * 2 + 1].y, Is.EqualTo(1f));
            }
            Assert.That(FirstU(path), Is.EqualTo(0f));
            Assert.That(LastU(path), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void UniformClipMeasuresWorldUnitsFromTheClipStart([Values(0.0, 0.2)] double from)
        {
            var path = CreatePath(UVMode.UniformClip, from, 0.8);
            var uvs = path.Mesh.uv;
            var total = 0f;
            for (var ring = 1; ring < path.RingCount; ring++)
            {
                path.GetSample(ring - 1, out var previous);
                path.GetSample(ring, out var sample);
                var step = math.distance(previous.Position, sample.Position);
                total += step;
                Assert.That(uvs[ring * 2].x - uvs[(ring - 1) * 2].x, Is.EqualTo(step).Within(1e-4f));
            }
            Assert.That(FirstU(path), Is.EqualTo(0f));
            Assert.That(LastU(path), Is.EqualTo(total).Within(1e-3f));
            Assert.That(total, Is.EqualTo(path.CalculateLength()).Within(path.CalculateLength() * 0.01f));
        }

        [Test]
        public void UniformTexelDensityStaysConstantWhenTheSplineGrows()
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(10f, 0f, 0f)) };
            var spline = CreateSpline(points, SplineType.Linear, 4);
            var path = CreateGenerator<SplinePathMesh>(spline);
            path.UVMode = UVMode.UniformClip;
            path.UVScale = new float2(0.5f, 1f);
            path.RebuildImmediate();
            Assert.That(LastU(path), Is.EqualTo(5f).Within(1e-4f));
            spline.SetPointPosition(1, new float3(30f, 0f, 0f), SplineSpace.Local);
            spline.RebuildImmediate();
            path.RebuildImmediate();
            Assert.That(LastU(path), Is.EqualTo(15f).Within(1e-3f));
            var uvs = path.Mesh.uv;
            var vertices = path.Mesh.vertices;
            for (var ring = 1; ring < path.RingCount; ring++)
            {
                var du = uvs[ring * 2].x - uvs[(ring - 1) * 2].x;
                var dx = vertices[ring * 2].x - vertices[(ring - 1) * 2].x;
                Assert.That(du / dx, Is.EqualTo(0.5f).Within(1e-4f));
            }
        }

        [Test]
        public void ClampMeasuresAgainstTheWholeSpline()
        {
            var path = CreatePath(UVMode.Clamp, 0.2, 0.8);
            Assert.That(FirstU(path), Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(LastU(path), Is.EqualTo(0.8f).Within(1e-5f));
            var uniform = CreatePath(UVMode.UniformClamp, 0.2, 0.8);
            var spline = uniform.Spline;
            Assert.That(FirstU(uniform), Is.EqualTo((float)spline.GetDistance(0.2)).Within(1e-3f));
            Assert.That(LastU(uniform), Is.EqualTo((float)spline.GetDistance(0.8)).Within(0.01f * spline.Length));
        }

        static bool TryUAt(SplinePathMesh path, float3 position, out float u)
        {
            var vertices = path.Mesh.vertices;
            var uvs = path.Mesh.uv;
            for (var ring = 0; ring < path.RingCount; ring++)
            {
                var center = ((float3)vertices[ring * 2] + (float3)vertices[ring * 2 + 1]) * 0.5f;
                if (math.distance(center, position) > 1e-4f) continue;
                u = uvs[ring * 2].x;
                return true;
            }
            u = 0f;
            return false;
        }

        [Test]
        public void ClampModesDoNotSlideWhenTheClipRangeChanges([Values] UVMode mode)
        {
            var path = CreatePath(mode, 0.2, 0.8);
            var positions = new float3[path.RingCount];
            var before = new float[path.RingCount];
            for (var ring = 0; ring < path.RingCount; ring++)
            {
                path.GetSample(ring, out var sample);
                positions[ring] = sample.Position;
                TryUAt(path, sample.Position, out before[ring]);
            }
            path.SetClipRange(0.3, 0.9);
            path.RebuildImmediate();
            var clamped = mode == UVMode.Clamp || mode == UVMode.UniformClamp;
            var tolerance = mode == UVMode.UniformClamp ? 2e-3f * path.Spline.Length : 1e-5f;
            var matched = 0;
            var slid = 0;
            for (var ring = 1; ring + 1 < positions.Length; ring++)
            {
                if (!TryUAt(path, positions[ring], out var after)) continue;
                matched++;
                if (math.abs(after - before[ring]) > tolerance) slid++;
            }
            Assert.That(matched, Is.GreaterThan(5));
            if (clamped) Assert.That(slid, Is.EqualTo(0));
            else Assert.That(slid, Is.EqualTo(matched));
        }

        [Test]
        public void ScaleOffsetAndRotationTransformTheUVs()
        {
            var path = CreatePath(UVMode.Clip, 0.0, 1.0);
            var raw = path.Mesh.uv;
            path.UVScale = new float2(2f, 3f);
            path.UVOffset = new float2(0.25f, -0.5f);
            path.UVRotation = 90f;
            path.RebuildImmediate();
            var transformed = path.Mesh.uv;
            for (var i = 0; i < raw.Length; i++)
            {
                var scaled = (float2)raw[i] * new float2(2f, 3f);
                var expected = new float2(-scaled.y, scaled.x) + new float2(0.25f, -0.5f);
                Assert.That(math.distance(expected, transformed[i]), Is.LessThan(1e-4f));
            }
            MeshTestUtility.Validate(path.Mesh, (path.RingCount - 1) * 2, MeshCheck.Surface);
        }

        [Test]
        public void UVTwistRotatesVAlongTheTube()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(5)));
            tube.Sides = 6;
            tube.RebuildImmediate();
            var raw = tube.Mesh.uv;
            tube.UVTwist = 2f;
            tube.RebuildImmediate();
            var twisted = tube.Mesh.uv;
            for (var ring = 0; ring < tube.RingCount; ring++)
            {
                tube.GetSample(ring, out var sample);
                for (var j = 0; j <= 6; j++)
                {
                    var index = ring * 7 + j;
                    Assert.That(raw[index].y, Is.EqualTo(j / 6f).Within(1e-5f));
                    Assert.That(twisted[index].y - raw[index].y, Is.EqualTo(2f * (float)sample.Percent).Within(1e-4f));
                    Assert.That(twisted[index].x, Is.EqualTo(raw[index].x));
                }
            }
        }

        [Test]
        public void CapUVsAreAPlanarDisc()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(5)));
            tube.CapMode = TubeCapMode.Flat;
            tube.CapUVScale = 0.5f;
            tube.Sides = 8;
            tube.RebuildImmediate();
            var uvs = tube.Mesh.uv;
            var first = tube.RingCount * 9;
            for (var j = 0; j <= 8; j++) Assert.That(math.distance(uvs[first + j], new float2(0.5f)), Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(math.distance(uvs[uvs.Length - 1], new float2(0.5f)), Is.LessThan(1e-6f));
        }
    }
}
