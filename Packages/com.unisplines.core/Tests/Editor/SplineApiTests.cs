using System;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class SplineApiTests
    {
        const int RangeCount = 37;
        const float PositionTolerance = 1e-4f;
        const double PercentTolerance = 1e-9;

        static readonly double[][] Ranges =
        {
            new[] { 0.0, 1.0 },
            new[] { 0.2, 0.7 },
            new[] { 0.9, 0.1 },
            new[] { -0.3, 1.4 },
            new[] { 0.45, 0.45 }
        };

        GameObject _gameObject;
        SplineContainer _spline;
        SampleBuffer _samples;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("Spline");
            _gameObject.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(10f, 40f, 0f));
            _spline = _gameObject.AddComponent<SplineContainer>();
            _spline.SetPoints(TestSplines.RandomPoints(71, 9), SplineSpace.Local);
            _samples = new SampleBuffer();
        }

        [TearDown]
        public void TearDown()
        {
            _samples.Dispose();
            Object.DestroyImmediate(_gameObject);
        }

        static double Parameter(double from, double to, int index, int count)
        {
            return math.lerp(from, to, count > 1 ? index / (double)(count - 1) : 0.0);
        }

        static void AssertSame(in CurveSample expected, in CurveSample actual, string context)
        {
            Assert.That(math.distance(expected.Position, actual.Position), Is.LessThan(PositionTolerance), context);
            Assert.That(math.distance(expected.Forward, actual.Forward), Is.LessThan(1e-3f), context);
            Assert.That(math.distance(expected.Up, actual.Up), Is.LessThan(1e-3f), context);
            Assert.That(actual.Size, Is.EqualTo(expected.Size).Within(1e-4f), context);
            Assert.That(actual.Percent, Is.EqualTo(expected.Percent).Within(PercentTolerance), context);
        }

        [Test]
        public void NativeRangeMatchesSingleCalls([Values(SplineType.Bezier, SplineType.CatmullRom, SplineType.BSpline)] SplineType type, [Values] bool closed, [Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode)
        {
            using var spline = TestSplines.Create(TestSplines.RandomPoints(12, 7), type, closed);
            var native = spline;
            native.SampleMode = mode;
            native.Rebuild();
            var samples = new CurveSample[RangeCount];
            var positions = new float3[RangeCount];
            for (var r = 0; r < Ranges.Length; r++)
            {
                var from = Ranges[r][0];
                var to = Ranges[r][1];
                native.Evaluate(samples, from, to);
                native.EvaluatePositions(positions, from, to);
                for (var i = 0; i < RangeCount; i++)
                {
                    var t = Parameter(from, to, i, RangeCount);
                    var context = $"range={from}..{to} i={i}";
                    Assert.That(samples[i].Percent, Is.EqualTo(native.Evaluate(t).Percent).Within(PercentTolerance), context);
                    AssertSame(native.Evaluate(samples[i].Percent), samples[i], context);
                    Assert.That(math.distance(native.EvaluatePosition(t), positions[i]), Is.LessThan(PositionTolerance), context);
                }
            }
        }

        [Test]
        public void NativeRangeDefaultsCoverTheWholeSplineAndHandleTinyBuffers()
        {
            using var spline = TestSplines.Create(TestSplines.RandomPoints(5, 6), SplineType.CatmullRom, false);
            var native = spline;
            var buffer = new NativeArray<CurveSample>(9, Allocator.Temp);
            native.Evaluate(buffer);
            Assert.That(buffer[0].Percent, Is.EqualTo(0.0).Within(PercentTolerance));
            Assert.That(buffer[8].Percent, Is.EqualTo(1.0).Within(PercentTolerance));
            Assert.That(buffer[4].Percent, Is.EqualTo(0.5).Within(PercentTolerance));
            buffer.Dispose();
            var one = new CurveSample[1];
            native.Evaluate(one, 0.3, 0.9);
            AssertSame(native.Evaluate(0.3), one[0], "single");
            native.Evaluate(Span<CurveSample>.Empty, 0.2, 0.4);
            var positions = new NativeArray<float3>(3, Allocator.Temp);
            native.EvaluatePositions(positions);
            Assert.That(math.distance(native.EvaluatePosition(1.0), positions[2]), Is.LessThan(PositionTolerance));
            positions.Dispose();
        }

        [Test]
        public void ContainerRangeMatchesSingleCalls([Values] EvaluateMode mode, [Values] bool closed)
        {
            _spline.Closed = closed;
            var samples = new NativeArray<CurveSample>(RangeCount, Allocator.Temp);
            var positions = new NativeArray<float3>(RangeCount, Allocator.Temp);
            for (var r = 0; r < Ranges.Length; r++)
            {
                var from = Ranges[r][0];
                var to = Ranges[r][1];
                _spline.Evaluate(samples, from, to, mode);
                _spline.EvaluatePositions(positions, from, to, mode);
                for (var i = 0; i < RangeCount; i++)
                {
                    var t = Parameter(from, to, i, RangeCount);
                    var context = $"range={from}..{to} i={i}";
                    Assert.That(samples[i].Percent, Is.EqualTo(_spline.Evaluate(t, mode).Percent).Within(PercentTolerance), context);
                    AssertSame(_spline.Evaluate(samples[i].Percent, mode), samples[i], context);
                    Assert.That(math.distance(_spline.EvaluatePosition(t, mode), positions[i]), Is.LessThan(PositionTolerance), context);
                }
            }
            samples.Dispose();
            positions.Dispose();
        }

        [Test]
        public void ExistingBatchOverloadsStillBindToPercentInputs()
        {
            var percents = new[] { 0.5, 0.5, 0.5 };
            var sampleArray = new CurveSample[3];
            var positionArray = new float3[3];
            _spline.Evaluate(percents, sampleArray);
            _spline.Evaluate(new ReadOnlySpan<double>(percents), new Span<CurveSample>(sampleArray), EvaluateMode.Cached);
            _spline.EvaluatePositions(percents, positionArray);
            Span<double> stackPercents = stackalloc double[3];
            stackPercents.Fill(0.5);
            _spline.Evaluate(stackPercents, sampleArray);
            for (var i = 0; i < 3; i++) Assert.That(sampleArray[i].Percent, Is.EqualTo(0.5).Within(PercentTolerance));
            var nativePercents = new NativeArray<double>(percents, Allocator.Temp);
            var nativeSamples = new NativeArray<CurveSample>(3, Allocator.Temp);
            var nativePositions = new NativeArray<float3>(3, Allocator.Temp);
            _spline.Evaluate(nativePercents, nativeSamples);
            _spline.EvaluatePositions(nativePercents, nativePositions);
            for (var i = 0; i < 3; i++)
            {
                Assert.That(nativeSamples[i].Percent, Is.EqualTo(0.5).Within(PercentTolerance));
                Assert.That(math.distance(nativePositions[i], _spline.EvaluatePosition(0.5)), Is.LessThan(PositionTolerance));
            }
            _spline.Evaluate(sampleArray);
            Assert.That(sampleArray[1].Percent, Is.EqualTo(0.5).Within(PercentTolerance));
            Assert.That(sampleArray[2].Percent, Is.EqualTo(1.0).Within(PercentTolerance));
            _spline.Evaluate(nativeSamples, 0.25, mode: EvaluateMode.Cached);
            Assert.That(nativeSamples[0].Percent, Is.EqualTo(0.25).Within(1e-6));
            _spline.EvaluatePositions(positionArray, 0.0, 0.5);
            Assert.That(math.distance(positionArray[2], _spline.EvaluatePosition(0.5)), Is.LessThan(PositionTolerance));
            nativePercents.Dispose();
            nativeSamples.Dispose();
            nativePositions.Dispose();
        }

        [Test]
        public void SampleBufferRangeMatchesSingleCalls([Values] bool closed, [Values(0, 1, 2)] int clipKind)
        {
            _spline.Closed = closed;
            _spline.GetSamples(_samples);
            _samples.Clip = clipKind == 0 ? ClipRange.Full : clipKind == 1 ? new ClipRange(0.15, 0.75) : new ClipRange(0.7, 0.3);
            var samples = new CurveSample[RangeCount];
            var positions = new NativeArray<float3>(RangeCount, Allocator.Temp);
            for (var r = 0; r < Ranges.Length; r++)
            {
                var from = Ranges[r][0];
                var to = Ranges[r][1];
                _samples.Evaluate(samples, from, to);
                _samples.EvaluatePositions(positions, from, to);
                for (var i = 0; i < RangeCount; i++)
                {
                    var t = Parameter(from, to, i, RangeCount);
                    var context = $"range={from}..{to} i={i}";
                    Assert.That(samples[i].Percent, Is.EqualTo(_samples.Evaluate(t).Percent).Within(PercentTolerance), context);
                    AssertSame(_samples.Evaluate(samples[i].Percent), samples[i], context);
                    Assert.That(math.distance(_samples.EvaluatePosition(t), positions[i]), Is.LessThan(PositionTolerance), context);
                }
            }
            positions.Dispose();
        }

        [Test]
        public void SamplingValuesLocateTheSampleUnderAPercent([Values] bool closed, [Values(0, 1, 2)] int clipKind)
        {
            _spline.Closed = closed;
            _spline.GetSamples(_samples);
            _samples.Clip = clipKind == 0 ? ClipRange.Full : clipKind == 1 ? new ClipRange(0.15, 0.75) : new ClipRange(0.7, 0.3);
            for (var k = 0; k <= 40; k++)
            {
                var percent = k / 40.0;
                _samples.GetSamplingValues(percent, out var index, out var lerp);
                Assert.That(index, Is.InRange(0, _samples.Count - 2));
                Assert.That(lerp, Is.InRange(0.0, 1.0));
                var expected = math.lerp(_samples.GetSample(index).Position, _samples.GetSample(index + 1).Position, (float)lerp);
                Assert.That(math.distance(expected, _samples.EvaluatePosition(percent)), Is.LessThan(PositionTolerance), $"percent={percent}");
            }
        }

        [Test]
        public void ClippedSampleCountWalksFromStartToEnd([Values] bool closed, [Values(0, 1, 2)] int clipKind)
        {
            _spline.Closed = closed;
            _spline.GetSamples(_samples);
            var clip = clipKind == 0 ? ClipRange.Full : clipKind == 1 ? new ClipRange(0.15, 0.75) : new ClipRange(0.7, 0.3);
            _samples.Clip = clip;
            var count = _samples.Count;
            var clipped = _samples.GetClippedSampleCount(out var start, out var end);
            var walked = 1;
            for (var i = start; i != end && walked <= count; i = (i + 1) % count) walked++;
            Assert.That(clipped, Is.EqualTo(walked));
            Assert.That(clipped, Is.LessThanOrEqualTo(count));
            Assert.That(_spline.Native.SampleParameters[start], Is.LessThanOrEqualTo(clip.From + 1e-12));
            Assert.That(_spline.Native.SampleParameters[end], Is.GreaterThanOrEqualTo(clip.To - 1e-12));
            if (start + 1 < count) Assert.That(_spline.Native.SampleParameters[start + 1], Is.GreaterThan(clip.From));
            if (end > 0) Assert.That(_spline.Native.SampleParameters[end - 1], Is.LessThan(clip.To));
            if (clipKind == 0) Assert.That(clipped, Is.EqualTo(count));
        }

        [Test]
        public void EmptyAndSinglePointCollectionsAnswerSafely()
        {
            Assert.That(_samples.GetClippedSampleCount(out var start, out var end), Is.EqualTo(0));
            Assert.That(start, Is.EqualTo(0));
            Assert.That(end, Is.EqualTo(0));
            _samples.GetSamplingValues(0.5, out var index, out var lerp);
            Assert.That(index, Is.EqualTo(0));
            Assert.That(lerp, Is.EqualTo(0.0));
            var buffer = new CurveSample[4];
            buffer[0].Percent = 7.0;
            _samples.Evaluate(buffer, 0.1, 0.9);
            Assert.That(buffer[0].Percent, Is.EqualTo(0.0));
            var positions = new float3[2];
            _samples.EvaluatePositions(positions);
            _spline.SetPoints(new[] { new ControlPoint(new float3(1f, 2f, 3f)) });
            _spline.GetSamples(_samples);
            var clipped = _samples.GetClippedSampleCount(out start, out end);
            Assert.That(clipped, Is.EqualTo(_samples.Count));
            Assert.That(start, Is.EqualTo(0));
            Assert.That(end, Is.EqualTo(0));
            _samples.Evaluate(buffer);
            _samples.EvaluatePositions(positions);
        }

        [Test]
        public void EvaluatePositionAtPointMatchesEvaluateAtPoint([Values(SplineType.Bezier, SplineType.CatmullRom, SplineType.BSpline, SplineType.Linear)] SplineType type, [Values] bool closed, [Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode)
        {
            _spline.Type = type;
            _spline.Closed = closed;
            _spline.SampleMode = mode;
            var native = _spline.Native;
            for (var i = -1; i <= _spline.PointCount + 1; i++)
            {
                Assert.That(math.distance(_spline.EvaluateAtPoint(i).Position, _spline.EvaluatePositionAtPoint(i)), Is.LessThan(PositionTolerance), $"point={i}");
                Assert.That(math.distance(native.EvaluateAtPoint(i).Position, native.EvaluatePositionAtPoint(i)), Is.LessThan(PositionTolerance), $"point={i}");
            }
        }

        [Test]
        public void SetPointTangentsStoresBothAndRelaxesTheMode()
        {
            var tangentIn = new float3(-1f, 0.5f, 0.2f);
            _spline.SetPointTangents(3, tangentIn, -tangentIn, SplineSpace.Local);
            var point = _spline.GetPoint(3, SplineSpace.Local);
            Assert.That(point.TangentIn, Is.EqualTo(tangentIn));
            Assert.That(point.TangentOut, Is.EqualTo(-tangentIn));
            Assert.That(point.Mode, Is.EqualTo(TangentMode.Broken));

            var mirrored = _spline.GetPoint(4, SplineSpace.Local);
            mirrored.Mode = TangentMode.Mirrored;
            _spline.SetPoint(4, mirrored, SplineSpace.Local);
            _spline.SetPointTangents(4, tangentIn, -tangentIn, SplineSpace.Local);
            Assert.That(_spline.GetPoint(4, SplineSpace.Local).Mode, Is.EqualTo(TangentMode.Mirrored));
            _spline.SetPointTangents(4, tangentIn, -3f * tangentIn, SplineSpace.Local);
            point = _spline.GetPoint(4, SplineSpace.Local);
            Assert.That(point.Mode, Is.EqualTo(TangentMode.Free));
            Assert.That(point.TangentIn, Is.EqualTo(tangentIn));
            Assert.That(point.TangentOut, Is.EqualTo(-3f * tangentIn));
            _spline.SetPointTangents(4, tangentIn, new float3(0.3f, 2f, 0f), SplineSpace.Local);
            point = _spline.GetPoint(4, SplineSpace.Local);
            Assert.That(point.Mode, Is.EqualTo(TangentMode.Broken));
            Assert.That(point.TangentIn, Is.EqualTo(tangentIn));
            Assert.That(point.TangentOut, Is.EqualTo(new float3(0.3f, 2f, 0f)));

            var free = _spline.GetPoint(5, SplineSpace.Local);
            free.Mode = TangentMode.Free;
            _spline.SetPoint(5, free, SplineSpace.Local);
            _spline.SetPointTangents(5, tangentIn, -0.25f * tangentIn, SplineSpace.Local);
            Assert.That(_spline.GetPoint(5, SplineSpace.Local).Mode, Is.EqualTo(TangentMode.Free));

            var worldIn = new float3(2f, 0f, 1f);
            var worldOut = new float3(-1f, 1f, 0f);
            _spline.SetPointTangents(2, worldIn, worldOut);
            point = _spline.GetPoint(2);
            Assert.That(math.distance(point.TangentIn, worldIn), Is.LessThan(1e-4f));
            Assert.That(math.distance(point.TangentOut, worldOut), Is.LessThan(1e-4f));
            _spline.SetPointTangents(-1, worldIn, worldOut);
            _spline.SetPointTangents(_spline.PointCount, worldIn, worldOut);
        }

        [Test]
        public void GetPointsArrayAllocatesANewArrayEveryCall([Values] SplineSpace space)
        {
            var first = _spline.GetPointsArray(space);
            var second = _spline.GetPointsArray(space);
            Assert.That(first, Is.Not.SameAs(second));
            Assert.That(first.Length, Is.EqualTo(_spline.PointCount));
            var expected = new ControlPoint[_spline.PointCount];
            _spline.GetPoints(expected, space);
            for (var i = 0; i < expected.Length; i++) Assert.That(first[i], Is.EqualTo(expected[i]));
        }

        [Test]
        public void ModifierKeysCanBeEditedOneAtATime()
        {
            var group = new OffsetModifier();
            group.Changed = false;
            var a = new OffsetKey(new ModifierRegion(0.0, 0.5), new float2(1f, 0f));
            var b = new OffsetKey(new ModifierRegion(0.2, 0.6), new float2(2f, 0f));
            var c = new OffsetKey(new ModifierRegion(0.4, 0.9), new float2(3f, 0f));
            Assert.That(group.AddKey(a), Is.EqualTo(0));
            Assert.That(group.Changed, Is.True);
            Assert.That(group.AddKey(b), Is.EqualTo(1));
            Assert.That(group.AddKey(c), Is.EqualTo(2));
            Assert.That(group.KeyCount, Is.EqualTo(3));
            Assert.That(group.Keys.Length, Is.EqualTo(3));
            Assert.That(group.GetKey(1).Offset, Is.EqualTo(b.Offset));
            group.Changed = false;
            var edited = b;
            edited.Offset = new float2(5f, 6f);
            group.SetKey(1, edited);
            Assert.That(group.Changed, Is.True);
            Assert.That(group.Keys[1].Offset, Is.EqualTo(new float2(5f, 6f)));
            group.RemoveKey(0);
            Assert.That(group.KeyCount, Is.EqualTo(2));
            Assert.That(group.GetKey(0).Offset, Is.EqualTo(new float2(5f, 6f)));
            Assert.That(group.GetKey(1).Offset, Is.EqualTo(c.Offset));
            group.Changed = false;
            group.RemoveKey(5);
            group.SetKey(-1, a);
            Assert.That(group.Changed, Is.False);
            Assert.That(group.GetKey(9).Offset, Is.EqualTo(default(float2)));
            group.RemoveKey(1);
            group.RemoveKey(0);
            Assert.That(group.KeyCount, Is.EqualTo(0));
            Assert.That(group.Keys, Is.Not.Null);
        }
    }
}
