using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public class SplinePrimitivesTests
    {
        static readonly float3 Back = new float3(0f, 0f, -1f);

        NativeList<ControlPoint> _output;

        [SetUp]
        public void SetUp()
        {
            _output = new NativeList<ControlPoint>(256, Allocator.Persistent);
        }

        [TearDown]
        public void TearDown()
        {
            _output.Dispose();
        }

        NativeSpline Build(SplinePrimitives.Shape shape)
        {
            var spline = new NativeSpline(Allocator.Persistent)
            {
                Type = shape.Type,
                Closed = shape.Closed
            };
            spline.SetPoints(_output.AsArray().AsReadOnlySpan());
            spline.Rebuild();
            return spline;
        }

        void AssertFlatDefaults()
        {
            for (var i = 0; i < _output.Length; i++)
            {
                Assert.That(_output[i].Normal, Is.EqualTo(Back));
                Assert.That(_output[i].Size, Is.EqualTo(1f));
                Assert.That(_output[i].Color, Is.EqualTo(Color.white));
            }
        }

        static void AssertTangentContinuous(NativeSpline spline)
        {
            var segments = spline.Segments;
            for (var i = spline.Closed ? 0 : 1; i < segments.Length; i++)
            {
                var previous = segments[(i - 1 + segments.Length) % segments.Length];
                var end = math.normalize((previous.C1 + 2f * previous.C2 + 3f * previous.C3).xyz);
                var start = math.normalize(segments[i].C1.xyz);
                Assert.That(math.dot(end, start), Is.GreaterThan(0.99999f), $"joint {i}");
            }
        }

        static float MaxRadialError(NativeSpline spline, float2 radius)
        {
            var worst = 0f;
            for (var k = 0; k < 4096; k++)
            {
                var p = spline.EvaluatePosition(k / 4096.0);
                worst = math.max(worst, math.abs(math.length(p.xy / radius) - 1f));
                Assert.That(p.z, Is.EqualTo(0f));
            }
            return worst;
        }

        [Test]
        public void LineSpansTheLength([Values(false, true)] bool centered)
        {
            var shape = SplinePrimitives.Line(10f, 4, centered, _output);
            Assert.That(shape.Type, Is.EqualTo(SplineType.Linear));
            Assert.That(shape.Closed, Is.False);
            Assert.That(_output.Length, Is.EqualTo(5));
            Assert.That(_output[0].Position, Is.EqualTo(new float3(centered ? -5f : 0f, 0f, 0f)));
            Assert.That(_output[4].Position, Is.EqualTo(new float3(centered ? 5f : 10f, 0f, 0f)));
            Assert.That(_output[1].Position.x - _output[0].Position.x, Is.EqualTo(2.5f).Within(1e-6f));
            AssertFlatDefaults();
            SplinePrimitives.Line(3f, 0, false, _output);
            Assert.That(_output.Length, Is.EqualTo(2));
        }

        [Test]
        public void EllipseRadialErrorIsBounded()
        {
            var circle = SplinePrimitives.Ellipse(new float2(3f), _output);
            Assert.That(circle.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(circle.Closed, Is.True);
            Assert.That(_output.Length, Is.EqualTo(4));
            AssertFlatDefaults();
            using (var spline = Build(circle))
            {
                var error = MaxRadialError(spline, new float2(3f));
                Debug.Log($"[accuracy] primitives-circle radial error={error:E2} relative");
                Assert.That(error, Is.LessThan(2.8e-4f));
                Assert.That(error, Is.GreaterThan(2.6e-4f));
                AssertTangentContinuous(spline);
            }
            var radius = new float2(4f, 1.5f);
            var ellipse = SplinePrimitives.Ellipse(radius, _output);
            using (var spline = Build(ellipse))
            {
                var error = MaxRadialError(spline, radius);
                Debug.Log($"[accuracy] primitives-ellipse normalised radial error={error:E2}");
                Assert.That(error, Is.LessThan(2.8e-4f));
            }
        }

        [Test]
        public void RectangleHasCorners()
        {
            var shape = SplinePrimitives.Rectangle(new float2(6f, 4f), _output);
            Assert.That(shape.Type, Is.EqualTo(SplineType.Linear));
            Assert.That(shape.Closed, Is.True);
            Assert.That(_output.Length, Is.EqualTo(4));
            Assert.That(_output[0].Position, Is.EqualTo(new float3(3f, -2f, 0f)));
            Assert.That(_output[1].Position, Is.EqualTo(new float3(3f, 2f, 0f)));
            Assert.That(_output[2].Position, Is.EqualTo(new float3(-3f, 2f, 0f)));
            Assert.That(_output[3].Position, Is.EqualTo(new float3(-3f, -2f, 0f)));
            AssertFlatDefaults();
            using var spline = Build(shape);
            Assert.That(spline.Length, Is.EqualTo(20f).Within(1e-4f));
        }

        [Test]
        public void RoundedRectangleIsTangentContinuous()
        {
            var size = new float2(6f, 4f);
            var radius = new float2(1f, 0.5f);
            var shape = SplinePrimitives.RoundedRectangle(size, radius, _output);
            Assert.That(shape.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(shape.Closed, Is.True);
            Assert.That(_output.Length, Is.EqualTo(8));
            AssertFlatDefaults();
            using var spline = Build(shape);
            AssertTangentContinuous(spline);
            var min = new float3(float.MaxValue);
            var max = new float3(float.MinValue);
            for (var k = 0; k < 2048; k++)
            {
                var p = spline.EvaluatePosition(k / 2048.0);
                min = math.min(min, p);
                max = math.max(max, p);
            }
            Assert.That(math.distance(max.xy, size * 0.5f), Is.LessThan(1e-4f));
            Assert.That(math.distance(min.xy, -size * 0.5f), Is.LessThan(1e-4f));
            var expectedLength = 2f * (size.x - 2f * radius.x) + 2f * (size.y - 2f * radius.y) + EllipsePerimeter(radius);
            Assert.That(spline.Length, Is.EqualTo(expectedLength).Within(1e-3f * expectedLength));
            SplinePrimitives.RoundedRectangle(size, float2.zero, _output);
            Assert.That(_output.Length, Is.EqualTo(4));
            Assert.That(_output[0].Position, Is.EqualTo(new float3(3f, 2f, 0f)));
        }

        static float EllipsePerimeter(float2 radius)
        {
            var h = math.square(radius.x - radius.y) / math.square(radius.x + radius.y);
            return math.PI * (radius.x + radius.y) * (1f + 3f * h / (10f + math.sqrt(4f - 3f * h)));
        }

        [Test]
        public void CapsuleIsTangentContinuous()
        {
            var shape = SplinePrimitives.Capsule(1f, 5f, _output);
            Assert.That(shape.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(shape.Closed, Is.True);
            Assert.That(_output.Length, Is.EqualTo(6));
            AssertFlatDefaults();
            using (var spline = Build(shape))
            {
                AssertTangentContinuous(spline);
                var expected = 2f * 3f + 2f * math.PI;
                Assert.That(spline.Length, Is.EqualTo(expected).Within(1e-3f * expected));
            }
            var round = SplinePrimitives.Capsule(1f, 1f, _output);
            Assert.That(_output.Length, Is.EqualTo(4));
            using (var spline = Build(round)) Assert.That(MaxRadialError(spline, new float2(1f)), Is.LessThan(2.8e-4f));
        }

        [Test]
        public void PolygonVerticesLieOnRadius([Values(2, 3, 6)] int sides)
        {
            var shape = SplinePrimitives.Polygon(2f, sides, _output);
            Assert.That(shape.Type, Is.EqualTo(SplineType.Linear));
            Assert.That(shape.Closed, Is.True);
            var expected = math.max(sides, 3);
            Assert.That(_output.Length, Is.EqualTo(expected));
            Assert.That(math.distance(_output[0].Position, new float3(0f, 2f, 0f)), Is.LessThan(1e-5f));
            for (var i = 0; i < expected; i++)
            {
                Assert.That(math.length(_output[i].Position), Is.EqualTo(2f).Within(1e-5f));
                var next = _output[(i + 1) % expected].Position;
                Assert.That(math.distance(_output[i].Position, next), Is.EqualTo(4f * math.sin(math.PI / expected)).Within(1e-5f));
            }
            AssertFlatDefaults();
        }

        [Test]
        public void StarAlternatesRadii()
        {
            var shape = SplinePrimitives.Star(3f, 0.4f, 5, _output);
            Assert.That(shape.Type, Is.EqualTo(SplineType.Linear));
            Assert.That(shape.Closed, Is.True);
            Assert.That(_output.Length, Is.EqualTo(10));
            for (var i = 0; i < 10; i++) Assert.That(math.length(_output[i].Position), Is.EqualTo(i % 2 == 0 ? 3f : 1.8f).Within(1e-5f));
            Assert.That(math.distance(_output[0].Position, new float3(0f, 3f, 0f)), Is.LessThan(1e-5f));
            AssertFlatDefaults();
        }

        [Test]
        public void SpiralHasRadiiAndTurns([Values(false, true)] bool clockwise, [Values(0.5f, 1f, 2f)] float curve)
        {
            var shape = SplinePrimitives.Spiral(1f, 3f, 2f, 2.5f, clockwise, curve, _output);
            Assert.That(shape.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(shape.Closed, Is.False);
            Assert.That(_output.Length, Is.EqualTo(21));
            Assert.That(math.length(_output[0].Position.xy), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(math.length(_output[20].Position.xy), Is.EqualTo(3f).Within(1e-5f));
            Assert.That(_output[20].Position.z, Is.EqualTo(-2f).Within(1e-5f));
            Assert.That(math.length(_output[10].Position.xy), Is.EqualTo(1f + 2f * math.pow(0.5f, curve)).Within(1e-5f));
            using var spline = Build(shape);
            var sweep = 0f;
            var previous = spline.EvaluatePosition(0.0);
            for (var k = 1; k <= 1000; k++)
            {
                var p = spline.EvaluatePosition(k / 1000.0);
                Assert.That(math.all(math.isfinite(p)), Is.True);
                sweep += math.atan2(previous.x * p.y - previous.y * p.x, math.dot(previous.xy, p.xy));
                previous = p;
            }
            Assert.That(sweep / (2f * math.PI), Is.EqualTo(clockwise ? -2.5f : 2.5f).Within(1e-3f));
            AssertTangentContinuous(spline);
            for (var i = 0; i < _output.Length; i++) Assert.That(math.length(_output[i].TangentOut), Is.LessThan(2f));
        }

        [Test]
        public void OrientRotatesEverything()
        {
            SplinePrimitives.Ellipse(new float2(2f, 1f), _output);
            var original = _output.ToArray(Allocator.Temp);
            var rotation = quaternion.Euler(0.4f, -1.2f, 0.3f);
            SplinePrimitives.Orient(_output.AsArray().AsSpan(), rotation);
            for (var i = 0; i < _output.Length; i++)
            {
                Assert.That(math.distance(_output[i].Position, math.mul(rotation, original[i].Position)), Is.LessThan(1e-5f));
                Assert.That(math.distance(_output[i].TangentOut, math.mul(rotation, original[i].TangentOut)), Is.LessThan(1e-5f));
                Assert.That(math.distance(_output[i].Normal, math.mul(rotation, Back)), Is.LessThan(1e-5f));
            }
            original.Dispose();
        }

        static void AssertNoAllocation(TestDelegate call)
        {
            call();
            call();
            NoAllocation.Assert(call);
        }

        [Test]
        public void PrimitivesDoNotAllocate()
        {
            AssertNoAllocation(() => SplinePrimitives.Line(4f, 8, true, _output));
            AssertNoAllocation(() => SplinePrimitives.Ellipse(new float2(2f, 1f), _output));
            AssertNoAllocation(() => SplinePrimitives.Rectangle(new float2(2f, 1f), _output));
            AssertNoAllocation(() => SplinePrimitives.RoundedRectangle(new float2(2f, 1f), new float2(0.3f), _output));
            AssertNoAllocation(() => SplinePrimitives.Capsule(1f, 4f, _output));
            AssertNoAllocation(() => SplinePrimitives.Polygon(1f, 7, _output));
            AssertNoAllocation(() => SplinePrimitives.Star(1f, 0.5f, 7, _output));
            AssertNoAllocation(() => SplinePrimitives.Spiral(0.5f, 2f, 1f, 4f, false, 0.7f, _output));
            AssertNoAllocation(() => SplinePrimitives.Orient(_output.AsArray().AsSpan(), quaternion.Euler(0.1f, 0.2f, 0.3f)));
        }
    }
}
