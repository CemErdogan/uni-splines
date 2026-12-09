using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public class AllocationTests
    {
        NativeSpline _spline;
        NativeArray<double> _parameters;
        NativeArray<double> _percents;
        NativeArray<float3> _positions;
        NativeArray<CurveSample> _samples;
        ControlPoint _pointA;
        ControlPoint _pointB;
        int _toggle;

        [SetUp]
        public void SetUp()
        {
            _spline = TestSplines.Create(TestSplines.RandomPoints(51, 32), SplineType.CatmullRom, false);
            _parameters = new NativeArray<double>(256, Allocator.Persistent);
            for (var i = 0; i < _parameters.Length; i++) _parameters[i] = i / 255.0;
            _positions = new NativeArray<float3>(256, Allocator.Persistent);
            _percents = new NativeArray<double>(256, Allocator.Persistent);
            _samples = new NativeArray<CurveSample>(256, Allocator.Persistent);
            _pointA = _spline.Points[10];
            _pointB = _pointA;
            _pointB.Position += 1f;
        }

        [TearDown]
        public void TearDown()
        {
            _spline.Dispose();
            _parameters.Dispose();
            _positions.Dispose();
            _percents.Dispose();
            _samples.Dispose();
        }

        static void AssertNoAllocation(NUnit.Framework.TestDelegate call)
        {
            call();
            call();
            NoAllocation.Assert(call);
        }

        [Test]
        public void EvaluateDoesNotAllocate()
        {
            AssertNoAllocation(() => _spline.Evaluate(0.37, out _));
        }

        [Test]
        public void EvaluatePositionDoesNotAllocate()
        {
            AssertNoAllocation(() => _spline.EvaluatePosition(0.37));
        }

        [Test]
        public void EvaluateAtPointDoesNotAllocate()
        {
            AssertNoAllocation(() => _spline.EvaluateAtPoint(3));
        }

        [Test]
        public void BatchEvaluateDoesNotAllocate()
        {
            AssertNoAllocation(() => _spline.Evaluate(_parameters, _samples));
        }

        [Test]
        public void BatchEvaluatePositionDoesNotAllocate()
        {
            AssertNoAllocation(() => _spline.EvaluatePositions(_parameters, _positions));
        }

        [Test]
        public void DistanceQueriesDoNotAllocate()
        {
            AssertNoAllocation(() => _spline.GetPercent(3.7));
            AssertNoAllocation(() => _spline.GetDistance(0.37));
            AssertNoAllocation(() => _spline.Travel(0.37, 1.5f, out _));
            AssertNoAllocation(() => _spline.Travel(0.37, -1.5f));
            AssertNoAllocation(() => _spline.CalculateLength(0.1, 0.6));
        }

        [Test]
        public void DistanceBatchesDoNotAllocate()
        {
            AssertNoAllocation(() => _spline.GetPercents(_parameters, _percents));
            AssertNoAllocation(() => _spline.EvaluateAtDistance(_parameters, _samples));
            AssertNoAllocation(() => _spline.EvaluatePositionsAtDistance(_parameters, _positions));
        }

        [Test]
        public void UniformEvaluateDoesNotAllocate([Values(false, true)] bool refine)
        {
            var spline = _spline;
            spline.SampleMode = SampleMode.Uniform;
            spline.RefineArcLength = refine;
            AssertNoAllocation(() => _spline.Evaluate(0.37, out _));
            AssertNoAllocation(() => _spline.EvaluatePosition(0.37));
            AssertNoAllocation(() => _spline.Evaluate(_parameters, _samples));
            AssertNoAllocation(() => _spline.EvaluateAtPoint(4));
        }

        [Test]
        public void CachedQueriesDoNotAllocate([Values] SampleMode mode)
        {
            var spline = _spline;
            spline.SampleMode = mode;
            spline.SetTransform(TestSplines.Matrix(1));
            spline.Rebuild();
            AssertNoAllocation(() => _spline.EvaluateCached(0.37, out _));
            AssertNoAllocation(() => _spline.EvaluateCached(0.37));
            AssertNoAllocation(() => _spline.EvaluateCached(_parameters, _samples));
            AssertNoAllocation(() => _spline.GetSample(7, out _));
            AssertNoAllocation(() => _spline.EvaluateUniform(0.1, 0.9, _samples));
            AssertNoAllocation(() => _spline.BakedSamples.Length.GetHashCode());
        }

        [Test]
        public void WorldPointsDoNotAllocate()
        {
            var spline = _spline;
            spline.SetTransform(TestSplines.Matrix(2));
            AssertNoAllocation(() => _spline.GetPointWorld(4));
            AssertNoAllocation(() =>
            {
                _spline.SetPointWorld(4, _spline.GetPointWorld(4));
                _spline.Rebuild();
            });
        }

        [Test]
        public void SetTransformAndRebuildDoesNotAllocate([Values(false, true)] bool shapeChanges)
        {
            var first = TestSplines.Matrix(1);
            var second = shapeChanges ? TestSplines.Matrix(2) : float4x4.TRS(new float3(4f, 5f, 6f), quaternion.Euler(1f, 2f, 3f), new float3(0.5f, 2f, 3.5f));
            var version = _spline.Version;
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                _spline.SetTransform(_toggle == 0 ? first : second);
                _spline.Rebuild();
            });
            Assert.That(_spline.Version, Is.GreaterThanOrEqualTo(version + 3));
        }

        [Test]
        public void SetPointAndRebuildWithSamplesDoesNotAllocate([Values] SampleMode mode, [Values(false, true)] bool transformed)
        {
            var spline = _spline;
            spline.SampleMode = mode;
            if (transformed) spline.SetTransform(TestSplines.Matrix(0));
            spline.Rebuild();
            Assert.That(spline.SampleCount, Is.GreaterThan(0));
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                _spline.SetPoint(10, _toggle == 0 ? _pointA : _pointB);
                _spline.Rebuild();
            });
        }

        [Test]
        public void SetPointAndRebuildDoesNotAllocate()
        {
            var version = _spline.Version;
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                _spline.SetPoint(10, _toggle == 0 ? _pointA : _pointB);
                _spline.Rebuild();
            });
            Assert.That(_spline.Version, Is.GreaterThanOrEqualTo(version + 3));
        }

        [Test]
        public void MinimalTwistDoesNotAllocate([Values(false, true)] bool transformed, [Values(false, true)] bool bakeSamples)
        {
            var spline = _spline;
            spline.FrameMode = FrameMode.MinimalTwist;
            spline.BakeSamples = bakeSamples;
            if (transformed) spline.SetTransform(TestSplines.Matrix(0));
            spline.Rebuild();
            AssertNoAllocation(() => _spline.Evaluate(0.37, out _));
            AssertNoAllocation(() => _spline.EvaluateAtPoint(4));
            AssertNoAllocation(() => _spline.Evaluate(_parameters, _samples));
            AssertNoAllocation(() => _spline.EvaluateCached(_parameters, _samples));
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                _spline.SetPoint(10, _toggle == 0 ? _pointA : _pointB);
                _spline.Rebuild();
            });
        }

        [Test]
        public void ProjectionQueriesDoNotAllocate([Values] SampleMode mode)
        {
            var spline = _spline;
            spline.SampleMode = mode;
            spline.SetTransform(TestSplines.Matrix(1));
            spline.Rebuild();
            var query = new float3(3f, -4f, 5f);
            using var nearest = new NativeArray<NearestPoint>(_positions.Length, Allocator.Persistent);
            var results = nearest;
            AssertNoAllocation(() => _spline.Project(query));
            AssertNoAllocation(() => _spline.Project(query, 0.2, 0.7));
            AssertNoAllocation(() => _spline.ProjectPoint(query));
            AssertNoAllocation(() => _spline.Project(query, out CurveSample _));
            AssertNoAllocation(() => _spline.ProjectNear(query, 0.4));
            AssertNoAllocation(() => _spline.ProjectPointNear(query, 0.4, 0.1, 0.9));
            AssertNoAllocation(() => _spline.ProjectNear(query, 0.4, out CurveSample _));
            AssertNoAllocation(() => _spline.Project(_positions, results));
            AssertNoAllocation(() => _spline.ProjectCached(query));
            AssertNoAllocation(() => _spline.ProjectPointCached(query, 0.3, 0.6));
            AssertNoAllocation(() => _spline.ProjectCached(query, out CurveSample _));
            AssertNoAllocation(() => _spline.ProjectCached(_positions, results));
        }

        [Test]
        public void RangeQueriesDoNotAllocate([Values] SampleMode mode)
        {
            _spline.SampleMode = mode;
            _spline.Rebuild();
            AssertNoAllocation(() => _spline.Evaluate(_samples));
            AssertNoAllocation(() => _spline.Evaluate(_samples.AsSpan(), 0.2, 0.8));
            AssertNoAllocation(() => _spline.EvaluatePositions(_positions));
            AssertNoAllocation(() => _spline.EvaluatePositions(_positions.AsSpan(), 0.9, 0.1));
            AssertNoAllocation(() => _spline.EvaluatePositionAtPoint(4));
        }
    }
}
