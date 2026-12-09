using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class SplineContainerSampleTests
    {
        GameObject _gameObject;
        SplineContainer _spline;
        SampleBuffer _samples;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("Spline");
            _gameObject.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(10f, 40f, 0f));
            _spline = _gameObject.AddComponent<SplineContainer>();
            _spline.SetPoints(TestSplines.RandomPoints(93, 8), SplineSpace.Local);
            _samples = new SampleBuffer();
        }

        [TearDown]
        public void TearDown()
        {
            _samples.Dispose();
            Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void ClipAndUnclipRoundTrip()
        {
            var range = new ClipRange(0.2, 0.6);
            Assert.That(range.Wraps, Is.False);
            Assert.That(range.Span, Is.EqualTo(0.4).Within(1e-12));
            Assert.That(range.Unclip(0.0), Is.EqualTo(0.2).Within(1e-12));
            Assert.That(range.Unclip(0.5), Is.EqualTo(0.4).Within(1e-12));
            Assert.That(range.Unclip(1.0), Is.EqualTo(0.6).Within(1e-12));
            Assert.That(range.Clip(0.4), Is.EqualTo(0.5).Within(1e-12));
            Assert.That(range.Clip(0.1), Is.EqualTo(0.0));
            Assert.That(range.Clip(0.9), Is.EqualTo(1.0));
            for (var i = 0; i <= 10; i++) Assert.That(range.Clip(range.Unclip(i / 10.0)), Is.EqualTo(i / 10.0).Within(1e-12));
            Assert.That(ClipRange.Full.Clip(0.37), Is.EqualTo(0.37).Within(1e-12));
            Assert.That(new ClipRange(0.5, 0.5).Clip(0.7), Is.EqualTo(0.0));
        }

        [Test]
        public void WrappedRangeCrossesTheSeam()
        {
            var range = new ClipRange(0.8, 0.2);
            Assert.That(range.Wraps, Is.True);
            Assert.That(range.Span, Is.EqualTo(0.4).Within(1e-12));
            Assert.That(range.Unclip(0.0), Is.EqualTo(0.8).Within(1e-12));
            Assert.That(range.Unclip(0.25), Is.EqualTo(0.9).Within(1e-12));
            Assert.That(range.Unclip(0.75), Is.EqualTo(0.1).Within(1e-12));
            Assert.That(range.Unclip(1.0), Is.EqualTo(0.2).Within(1e-12));
            Assert.That(range.Clip(0.9), Is.EqualTo(0.25).Within(1e-12));
            Assert.That(range.Clip(0.1), Is.EqualTo(0.75).Within(1e-12));
            Assert.That(range.Clip(0.0), Is.EqualTo(0.5).Within(1e-12));
            Assert.That(range.Clip(0.3), Is.EqualTo(1.0));
            Assert.That(range.Clip(0.7), Is.EqualTo(0.0));
            for (var i = 0; i <= 10; i++) Assert.That(range.Clip(range.Unclip(i / 10.0)), Is.EqualTo(i / 10.0).Within(1e-9));
        }

        [Test]
        public void SampleBufferAgreesWithCachedQueries([Values] SampleMode mode, [Values] bool closed)
        {
            _spline.SampleMode = mode;
            _spline.Closed = closed;
            _spline.GetSamples(_samples);
            Assert.That(_samples.Count, Is.EqualTo(_spline.Native.SampleCount));
            Assert.That(_samples.Closed, Is.EqualTo(closed));
            var length = _spline.Length;
            Assert.That(_samples.Length, Is.EqualTo(length).Within(length * 1e-5f));
            for (var i = 0; i <= 200; i++)
            {
                var t = i / 200.0;
                var expected = _spline.Evaluate(t, EvaluateMode.Cached);
                var actual = _samples.Evaluate(t);
                Assert.That(math.distance(expected.Position, actual.Position), Is.LessThan(1e-4f), $"t={t}");
                Assert.That(math.dot(expected.Forward, actual.Forward), Is.GreaterThan(0.9999f));
                Assert.That(actual.Size, Is.EqualTo(expected.Size).Within(1e-4f));
                Assert.That(actual.Percent, Is.EqualTo(t).Within(1e-12));
                Assert.That(math.distance(actual.Position, _samples.EvaluatePosition(t)), Is.LessThan(1e-5f));
            }
            for (var i = 0; i < _samples.Count; i += 7)
            {
                var sample = _samples.GetSample(i);
                Assert.That(math.distance(sample.Position, _spline.Native.BakedSamples[i].Position), Is.LessThan(1e-6f));
            }
            Assert.That(_samples.CalculateLength(0.2, 0.7), Is.EqualTo(_spline.CalculateLength(0.2, 0.7)).Within(length * 5e-3f));
            var traveled = _samples.Travel(0.1, length * 0.3f, out var moved);
            Assert.That(moved, Is.EqualTo(length * 0.3f).Within(length * 1e-4f));
            Assert.That(_samples.CalculateLength(0.1, traveled), Is.EqualTo(length * 0.3f).Within(length * 1e-4f));
            Assert.That(math.distance(_samples.EvaluatePosition(traveled), _spline.EvaluatePosition(_spline.Travel(0.1, length * 0.3f))), Is.LessThan(length * 5e-3f));
            var back = _samples.Travel(traveled, length * 0.3f, out var movedBack, Direction.Backward);
            Assert.That(back, Is.EqualTo(0.1).Within(1e-6));
            Assert.That(movedBack, Is.EqualTo(length * 0.3f).Within(length * 1e-4f));
        }

        [Test]
        public void SampleBufferProjectFindsNearestChordPoint([Values] bool closed)
        {
            _spline.Closed = closed;
            _spline.GetSamples(_samples);
            var random = new Unity.Mathematics.Random(5);
            for (var q = 0; q < 50; q++)
            {
                var query = random.NextFloat3(-15f, 15f);
                var projected = _samples.Project(query);
                var best = float.MaxValue;
                for (var i = 0; i + 1 < _samples.Count; i++)
                {
                    var a = _samples.GetSample(i).Position;
                    var b = _samples.GetSample(i + 1).Position;
                    for (var k = 0; k <= 64; k++) best = math.min(best, math.distance(query, math.lerp(a, b, k / 64f)));
                }
                var distance = math.distance(query, projected.Position);
                Assert.That(distance, Is.LessThanOrEqualTo(best + 1e-4f));
                Assert.That(math.distance(_samples.EvaluatePosition(projected.Percent), projected.Position), Is.LessThan(1e-3f));
            }
        }

        [Test]
        public void ClippedCollectionMapsToTheRange()
        {
            _spline.GetSamples(_samples);
            _samples.Clip = new ClipRange(0.2, 0.6);
            Assert.That(math.distance(_samples.Evaluate(0.0).Position, _spline.Evaluate(0.2, EvaluateMode.Cached).Position), Is.LessThan(1e-4f));
            Assert.That(math.distance(_samples.Evaluate(0.5).Position, _spline.Evaluate(0.4, EvaluateMode.Cached).Position), Is.LessThan(1e-4f));
            Assert.That(math.distance(_samples.Evaluate(1.0).Position, _spline.Evaluate(0.6, EvaluateMode.Cached).Position), Is.LessThan(1e-4f));
            var length = _spline.CalculateLength(0.2, 0.6);
            Assert.That(_samples.Length, Is.EqualTo(length).Within(length * 5e-3f));
            Assert.That(_samples.Travel(0.0, 1e6f), Is.EqualTo(1.0).Within(1e-9));
            Assert.That(_samples.Travel(1.0, 1e6f, Direction.Backward), Is.EqualTo(0.0).Within(1e-9));
            var projected = _samples.Project(_spline.Evaluate(0.4, EvaluateMode.Cached).Position);
            Assert.That(projected.Percent, Is.EqualTo(0.5).Within(1e-4));
        }

        [Test]
        public void WrappedClipOnClosedSpline()
        {
            _spline.Closed = true;
            _spline.GetSamples(_samples);
            _samples.Clip = new ClipRange(0.8, 0.2);
            Assert.That(_samples.Loops, Is.False);
            Assert.That(math.distance(_samples.Evaluate(0.5).Position, _spline.Evaluate(0.0, EvaluateMode.Cached).Position), Is.LessThan(1e-4f));
            Assert.That(math.distance(_samples.Evaluate(0.25).Position, _spline.Evaluate(0.9, EvaluateMode.Cached).Position), Is.LessThan(1e-4f));
            Assert.That(math.distance(_samples.Evaluate(0.75).Position, _spline.Evaluate(0.1, EvaluateMode.Cached).Position), Is.LessThan(1e-4f));
            var length = _spline.CalculateLength(0.8, 1.0) + _spline.CalculateLength(0.0, 0.2);
            Assert.That(_samples.Length, Is.EqualTo(length).Within(length * 5e-3f));
            var across = _samples.Travel(0.25, _spline.CalculateLength(0.9, 1.0) + _spline.CalculateLength(0.0, 0.1));
            Assert.That(across, Is.EqualTo(0.75).Within(5e-3));
            var projected = _samples.Project(_spline.EvaluatePosition(0.05));
            Assert.That(projected.Percent, Is.EqualTo(0.625).Within(2e-3));
        }

        [Test]
        public void FullClosedCollectionLoops()
        {
            _spline.Closed = true;
            _spline.GetSamples(_samples);
            Assert.That(_samples.Loops, Is.True);
            var length = _samples.Length;
            var percent = _samples.Travel(0.9, length * 0.2f, out var moved);
            Assert.That(percent, Is.EqualTo(_samples.Travel(0.9 - 1.0, length * 0.2f)).Within(1e-9));
            Assert.That(moved, Is.EqualTo(length * 0.2f).Within(1e-4f));
            Assert.That(math.distance(_samples.Evaluate(1.25).Position, _samples.Evaluate(0.25).Position), Is.LessThan(1e-5f));
            Assert.That(_samples.CalculateLength(0.9, 1.0) + _samples.CalculateLength(0.0, percent), Is.EqualTo(length * 0.2f).Within(length * 1e-4f));
        }
    }
}
