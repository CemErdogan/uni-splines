using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public unsafe class PolylineFitTests
    {
        PolylineState _state;
        UnsafeList<ControlPoint> _points;
        NativeList<float3> _slice;

        [SetUp]
        public void SetUp()
        {
            _state = PolylineState.Create();
            _points = new UnsafeList<ControlPoint>(0, Allocator.Persistent);
            _slice = new NativeList<float3>(0, Allocator.Persistent);
        }

        [TearDown]
        public void TearDown()
        {
            _state.Dispose();
            _points.Dispose();
            _slice.Dispose();
        }

        static PolylineFit Fit(float spacing, int passes = 0, float smoothing = 0f, int pinned = 1, float tolerance = 0f)
        {
            return new PolylineFit
            {
                Spacing = spacing,
                SmoothPasses = passes,
                Smoothing = smoothing,
                PinnedEnds = pinned,
                Tolerance = tolerance,
                StartUp = new float3(0f, 1f, 0f)
            };
        }

        bool Apply(float3[] input, in PolylineFit fit)
        {
            int applied;
            fixed (float3* pointer = input)
            fixed (UnsafeList<ControlPoint>* points = &_points)
            {
                PolylineFitter.Apply(pointer, input.Length, fit, float4x4.identity, 0, ref _state, points, out applied);
            }
            return applied != 0;
        }

        ControlPoint[] Result()
        {
            var result = new ControlPoint[_points.Length];
            for (var i = 0; i < result.Length; i++) result[i] = _points[i];
            return result;
        }

        static float3[] BunchedArc()
        {
            var input = new float3[48];
            var angle = 0f;
            for (var i = 0; i < input.Length; i++)
            {
                input[i] = new float3(math.cos(angle), 0f, math.sin(angle)) * 10f;
                angle += i < 24 ? 0.005f : 0.04f;
            }
            return input;
        }

        static float3[] Helix(int count)
        {
            var input = new float3[count];
            for (var i = 0; i < count; i++) input[i] = new float3(math.cos(i * 0.3f) * 2f, i * 0.15f, math.sin(i * 0.3f) * 2f);
            return input;
        }

        static float Length(float3[] input)
        {
            var length = 0f;
            for (var i = 1; i < input.Length; i++) length += math.distance(input[i - 1], input[i]);
            return length;
        }

        static void AssertFinite(ControlPoint[] points)
        {
            for (var i = 0; i < points.Length; i++)
            {
                Assert.That(math.all(math.isfinite(points[i].Position)), Is.True, $"position {i}");
                Assert.That(math.all(math.isfinite(points[i].Normal)), Is.True, $"normal {i}");
                Assert.That(math.length(points[i].Normal), Is.EqualTo(1f).Within(1e-4f), $"normal {i}");
            }
        }

        [Test]
        public void ResamplesBunchedVerticesEvenly()
        {
            var input = BunchedArc();
            const float spacing = 0.25f;
            Apply(input, Fit(spacing));
            var points = Result();
            Assert.That(points.Length, Is.EqualTo((int)math.ceil(Length(input) / spacing) + 1));
            var shortest = float.MaxValue;
            var longest = 0f;
            for (var i = 1; i < points.Length; i++)
            {
                var gap = math.distance(points[i - 1].Position, points[i].Position);
                shortest = math.min(shortest, gap);
                longest = math.max(longest, gap);
            }
            Assert.That(longest / shortest, Is.LessThan(1.01f));
            Assert.That(longest, Is.LessThanOrEqualTo(spacing * 1.001f));
        }

        [Test]
        public void KeepsEndsExactly([Values(0, 4)] int passes)
        {
            var input = BunchedArc();
            Apply(input, Fit(0.3f, passes, 1f));
            var points = Result();
            Assert.That(points[0].Position, Is.EqualTo(input[0]));
            Assert.That(points[points.Length - 1].Position, Is.EqualTo(input[input.Length - 1]));
        }

        [Test]
        public void SmoothingLeavesPinnedEndsAlone()
        {
            var input = Helix(30);
            Apply(input, Fit(0.2f));
            var raw = Result();
            Apply(input, Fit(0.2f, 6, 1f, 3));
            var smoothed = Result();
            Assert.That(smoothed.Length, Is.EqualTo(raw.Length));
            var last = raw.Length - 1;
            for (var i = 0; i < 3; i++)
            {
                Assert.That(smoothed[i].Position, Is.EqualTo(raw[i].Position), $"start {i}");
                Assert.That(smoothed[last - i].Position, Is.EqualTo(raw[last - i].Position), $"end {i}");
            }
            var moved = 0f;
            for (var i = 3; i < last - 2; i++) moved = math.max(moved, math.distance(smoothed[i].Position, raw[i].Position));
            Assert.That(moved, Is.GreaterThan(1e-3f));
        }

        [Test]
        public void NormalsAreUnitAndPerpendicular([Values(0f, 0.2f)] float spacing)
        {
            Apply(Helix(40), Fit(spacing, 2, 0.5f));
            var points = Result();
            AssertFinite(points);
            var last = points.Length - 1;
            for (var i = 0; i < points.Length; i++)
            {
                var direction = math.normalize(points[math.min(i + 1, last)].Position - points[math.max(i - 1, 0)].Position);
                Assert.That(math.abs(math.dot(direction, points[i].Normal)), Is.LessThan(1e-4f), $"point {i}");
            }
        }

        [Test]
        public void DegenerateInputDoesNotBreak()
        {
            Assert.That(Apply(new float3[0], Fit(0.1f)), Is.True);
            Assert.That(_points.Length, Is.EqualTo(0));

            Apply(new[] { new float3(1f, 2f, 3f) }, Fit(0.1f));
            Assert.That(_points.Length, Is.EqualTo(1));
            AssertFinite(Result());

            var same = new[] { new float3(1f), new float3(1f), new float3(1f), new float3(1f) };
            Apply(same, Fit(0.1f, 3, 1f));
            Assert.That(_points.Length, Is.EqualTo(2));
            AssertFinite(Result());

            Apply(same, Fit(0f, 3, 1f));
            Assert.That(_points.Length, Is.EqualTo(4));
            AssertFinite(Result());

            var vertical = new[] { float3.zero, new float3(0f, 1f, 0f), new float3(0f, 1f, 0f), new float3(0f, 2f, 0f) };
            _state.Seeded = 0;
            Apply(vertical, Fit(0f));
            AssertFinite(Result());

            var fit = Fit(0.5f);
            fit.StartUp = float3.zero;
            fit.SmoothPasses = -3;
            fit.PinnedEnds = -1;
            _state.Seeded = 0;
            Apply(Helix(12), fit);
            AssertFinite(Result());

            fit.Spacing = 1e-30f;
            Apply(Helix(4), fit);
            Assert.That(_points.Length, Is.EqualTo(1 << 16));
        }

        [Test]
        public void ToleranceSkipsSmallMoves()
        {
            var input = Helix(20);
            var fit = Fit(0.2f, tolerance: 0.01f);
            Assert.That(Apply(input, fit), Is.True);
            var before = Result();
            for (var i = 0; i < input.Length; i++) input[i].x += 0.009f;
            Assert.That(Apply(input, fit), Is.False);
            Assert.That(Result(), Is.EqualTo(before));
            fit.Spacing = 0.3f;
            Assert.That(Apply(input, fit), Is.True);
            input[7].y += 0.02f;
            Assert.That(Apply(input, fit), Is.True);
            _points.ElementAt(0).Position.z += 1f;
            Assert.That(Apply(input, fit), Is.True);
        }

        static float3 RopeDirection(int step, int segment)
        {
            var turn = math.PI * step / 300f;
            var bend = quaternion.AxisAngle(new float3(0f, 1f, 0f), segment * 0.06f * math.cos(step * 0.02f));
            var heading = quaternion.AxisAngle(new float3(0f, 0f, 1f), turn + segment * 0.05f * math.sin(step * 0.05f));
            return math.mul(heading, math.mul(bend, new float3(1f, 0f, 0f)));
        }

        static void Rope(int step, float3[] rope)
        {
            rope[0] = new float3(math.sin(step * 0.01f), 0f, 0f);
            for (var i = 1; i < rope.Length; i++) rope[i] = rope[i - 1] + RopeDirection(step, i - 1) * 0.3f;
        }

        float WorstStepAngle(bool warm)
        {
            var rope = new float3[30];
            var fit = Fit(0.25f, 2, 0.5f, 2);
            var previous = new float3[64];
            var previousCount = 0;
            var worst = 0f;
            for (var step = 0; step <= 300; step++)
            {
                Rope(step, rope);
                if (!warm) _state.Seeded = 0;
                Apply(rope, fit);
                Assert.That(_points.Length, Is.LessThanOrEqualTo(previous.Length));
                if (previousCount == _points.Length)
                {
                    for (var i = 0; i < previousCount; i++)
                    {
                        var cosine = math.clamp(math.dot(previous[i], _points[i].Normal), -1f, 1f);
                        worst = math.max(worst, math.degrees(math.acos(cosine)));
                    }
                }
                previousCount = _points.Length;
                for (var i = 0; i < previousCount; i++) previous[i] = _points[i].Normal;
            }
            return worst;
        }

        [Test]
        public void NormalsStayCoherentAcrossFrames()
        {
            var warm = WorstStepAngle(true);
            _state.Seeded = 0;
            var cold = WorstStepAngle(false);
            UnityEngine.Debug.Log($"[accuracy] polyline-normal-step worst warm {warm:F2} deg, reseeded from fixed up {cold:F2} deg");
            Assert.That(warm, Is.LessThan(10f));
            Assert.That(cold, Is.GreaterThan(45f));
        }

        [Test]
        public void SliceInterpolatesEnds()
        {
            var line = new float3[11];
            for (var i = 0; i < line.Length; i++) line[i] = new float3(i, 0f, 0f);
            SplineOps.SlicePolyline(line, 2.5f, 7.25f, _slice);
            Assert.That(_slice.Length, Is.EqualTo(7));
            Assert.That(_slice[0], Is.EqualTo(new float3(2.5f, 0f, 0f)));
            Assert.That(_slice[1], Is.EqualTo(new float3(3f, 0f, 0f)));
            Assert.That(_slice[5], Is.EqualTo(new float3(7f, 0f, 0f)));
            Assert.That(_slice[6], Is.EqualTo(new float3(7.25f, 0f, 0f)));

            SplineOps.SlicePolyline(line, 3f, 5f, _slice);
            Assert.That(_slice.Length, Is.EqualTo(3));
            Assert.That(_slice[0], Is.EqualTo(new float3(3f, 0f, 0f)));
            Assert.That(_slice[2], Is.EqualTo(new float3(5f, 0f, 0f)));

            SplineOps.SlicePolyline(line, -4f, 100f, _slice);
            Assert.That(_slice.Length, Is.EqualTo(line.Length));
            Assert.That(_slice[0], Is.EqualTo(line[0]));
            Assert.That(_slice[_slice.Length - 1], Is.EqualTo(line[line.Length - 1]));

            SplineOps.SlicePolyline(line, 6f, 2f, _slice);
            Assert.That(_slice.Length, Is.EqualTo(2));
            Assert.That(_slice[0], Is.EqualTo(_slice[1]));
        }

        [Test]
        public void SliceLengthMatchesWindow()
        {
            var helix = Helix(50);
            var total = Length(helix);
            for (var k = 0; k < 20; k++)
            {
                var from = total * k / 25f;
                var to = from + total * 0.2f;
                SplineOps.SlicePolyline(helix, from, to, _slice);
                var length = 0f;
                for (var i = 1; i < _slice.Length; i++) length += math.distance(_slice[i - 1], _slice[i]);
                Assert.That(length, Is.EqualTo(to - from).Within(1e-3f), $"window {k}");
            }
        }

        [Test]
        public void SliceDegenerateInput()
        {
            SplineOps.SlicePolyline(new float3[0], 0f, 1f, _slice);
            Assert.That(_slice.Length, Is.EqualTo(0));
            SplineOps.SlicePolyline(new[] { new float3(2f) }, 0f, 1f, _slice);
            Assert.That(_slice.Length, Is.EqualTo(1));
            SplineOps.SlicePolyline(new[] { new float3(2f), new float3(2f), new float3(2f) }, 0f, 1f, _slice);
            Assert.That(_slice.Length, Is.EqualTo(2));
            Assert.That(_slice[0], Is.EqualTo(new float3(2f)));
        }
    }
}
