using System;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class SplineContainerAllocationTests
    {
        GameObject _gameObject;
        GameObject _colliderObject;
        SplineContainer _spline;
        SampleBuffer _samples;
        NativeArray<double> _parameters;
        NativeArray<double> _distances;
        NativeArray<CurveSample> _sampleBuffer;
        NativeArray<float3> _positions;
        NativeArray<ControlPoint> _pointBuffer;
        NativeList<ControlPoint> _pointList;
        ControlPoint[] _pointArray;
        RaycastHit[] _hits;
        double[] _hitPercents;
        int _toggle;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("Spline");
            _gameObject.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(10f, 40f, 0f));
            _spline = _gameObject.AddComponent<SplineContainer>();
            _pointArray = TestSplines.RandomPoints(95, 32);
            _spline.SetPoints(_pointArray, SplineSpace.Local);
            _colliderObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _colliderObject.transform.position = _spline.EvaluatePosition(0.5);
            Physics.SyncTransforms();
            _samples = new SampleBuffer();
            _parameters = new NativeArray<double>(128, Allocator.Persistent);
            _distances = new NativeArray<double>(128, Allocator.Persistent);
            for (var i = 0; i < _parameters.Length; i++)
            {
                _parameters[i] = i / 127.0;
                _distances[i] = i * 0.5;
            }
            _sampleBuffer = new NativeArray<CurveSample>(128, Allocator.Persistent);
            _positions = new NativeArray<float3>(128, Allocator.Persistent);
            _pointBuffer = new NativeArray<ControlPoint>(_pointArray, Allocator.Persistent);
            _pointList = new NativeList<ControlPoint>(64, Allocator.Persistent);
            _hits = new RaycastHit[8];
            _hitPercents = new double[8];
        }

        [TearDown]
        public void TearDown()
        {
            _samples.Dispose();
            _parameters.Dispose();
            _distances.Dispose();
            _sampleBuffer.Dispose();
            _positions.Dispose();
            _pointBuffer.Dispose();
            _pointList.Dispose();
            Object.DestroyImmediate(_colliderObject);
            Object.DestroyImmediate(_gameObject);
        }

        static void AssertNoAllocation(NUnit.Framework.TestDelegate call)
        {
            call();
            call();
            NoAllocation.Assert(call);
        }

        void MovePoint()
        {
            _toggle ^= 1;
            _spline.SetPointPosition(5, new float3(_toggle, 2f, 3f));
        }

        [Test]
        public void EvaluateDoesNotAllocate([Values] EvaluateMode mode)
        {
            AssertNoAllocation(() => _spline.Evaluate(0.37, mode));
            AssertNoAllocation(() => _spline.Evaluate(0.37, out _, mode));
            AssertNoAllocation(() => _spline.EvaluatePosition(0.37, mode));
            AssertNoAllocation(() => _spline.EvaluateAtPoint(3));
        }

        [Test]
        public void BatchQueriesDoNotAllocate([Values] EvaluateMode mode)
        {
            AssertNoAllocation(() => _spline.Evaluate(_parameters, _sampleBuffer, mode));
            AssertNoAllocation(() => _spline.Evaluate(_parameters.AsReadOnlySpan(), _sampleBuffer.AsSpan(), mode));
            AssertNoAllocation(() => _spline.EvaluatePositions(_parameters, _positions));
            AssertNoAllocation(() => _spline.EvaluateUniform(0.1, 0.9, _sampleBuffer));
            AssertNoAllocation(() => _spline.EvaluateAtDistance(_distances, _sampleBuffer));
            AssertNoAllocation(() => _spline.EvaluatePositionsAtDistance(_distances, _positions));
        }

        [Test]
        public void DistanceQueriesDoNotAllocate()
        {
            AssertNoAllocation(() => _spline.CalculateLength(0.1, 0.8));
            AssertNoAllocation(() => _ = _spline.Length);
            AssertNoAllocation(() => _spline.Travel(0.1, 3f));
            AssertNoAllocation(() => _spline.Travel(0.9, 3f, out _, Direction.Backward));
            AssertNoAllocation(() => _spline.GetPercent(4.0));
            AssertNoAllocation(() => _spline.GetDistance(0.4));
            AssertNoAllocation(() => _ = _spline.Native);
            AssertNoAllocation(() => _ = _spline.Version);
        }

        [Test]
        public void PointApiDoesNotAllocate([Values] SplineSpace space)
        {
            AssertNoAllocation(() => _spline.GetPoint(4, space));
            AssertNoAllocation(MovePoint);
            AssertNoAllocation(() => _spline.SetPoint(6, _pointArray[6], space));
            AssertNoAllocation(() => _spline.GetPoints(_pointBuffer.AsSpan(), space));
            AssertNoAllocation(() => _spline.GetPoints(_pointList, space));
            AssertNoAllocation(() => _spline.SetPoints(_pointBuffer, space));
            AssertNoAllocation(() => _spline.SetPoints(_pointArray, space));
            AssertNoAllocation(() => _spline.GetPointPercent(7));
            AssertNoAllocation(() => _spline.PercentToPointIndex(0.42, Direction.Backward));
            AssertNoAllocation(() => _spline.SetPointTangentIn(3, new float3(1f, 0f, 0f), space));
            AssertNoAllocation(() => _spline.GetPointSize(3, space));
        }

        [Test]
        public void ReadYourWritesDoesNotAllocate()
        {
            AssertNoAllocation(() =>
            {
                MovePoint();
                _spline.Evaluate(0.2);
            });
        }

        [Test]
        public void SampleBufferDoesNotAllocate()
        {
            AssertNoAllocation(() => _spline.GetSamples(_samples));
            _samples.Clip = new ClipRange(0.1, 0.8);
            AssertNoAllocation(() => _samples.Evaluate(0.4));
            AssertNoAllocation(() => _samples.EvaluatePosition(0.4));
            AssertNoAllocation(() => _samples.GetSample(10));
            AssertNoAllocation(() => _samples.Travel(0.2, 2f));
            AssertNoAllocation(() => _samples.CalculateLength(0.2, 0.9));
            AssertNoAllocation(() => _samples.Project(new float3(1f, 2f, 3f)));
        }

        [Test]
        public void RaycastDoesNotAllocate()
        {
            Assert.That(_spline.Raycast(out _, out _, ~0), Is.True);
            AssertNoAllocation(() => _spline.Raycast(out _, out _, ~0));
            AssertNoAllocation(() => _spline.RaycastAll(_hits, _hitPercents, ~0));
            AssertNoAllocation(() => _spline.RaycastAll(_hits.AsSpan(), _hitPercents.AsSpan(), ~0, 2.0, 0.2, 0.9));
        }

        [Test]
        public void RangeQueriesDoNotAllocate([Values] EvaluateMode mode)
        {
            AssertNoAllocation(() => _spline.Evaluate(_sampleBuffer, 0.1, 0.9, mode));
            AssertNoAllocation(() => _spline.Evaluate(_sampleBuffer.AsSpan(), mode: mode));
            AssertNoAllocation(() => _spline.EvaluatePositions(_positions, 0.3, 0.6, mode));
            AssertNoAllocation(() => _spline.EvaluatePositions(_positions.AsSpan(), mode: mode));
            AssertNoAllocation(() => _spline.EvaluatePositionAtPoint(5));
        }

        [Test]
        public void SetPointTangentsDoesNotAllocate([Values] SplineSpace space)
        {
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                _spline.SetPointTangents(4, new float3(_toggle, 1f, 0f), new float3(-1f, 0f, _toggle), space);
            });
        }

        [Test]
        public void SampleBufferRangeQueriesDoNotAllocate()
        {
            _spline.GetSamples(_samples);
            _samples.Clip = new ClipRange(0.7, 0.2);
            AssertNoAllocation(() => _samples.Evaluate(_sampleBuffer));
            AssertNoAllocation(() => _samples.Evaluate(_sampleBuffer.AsSpan(), 0.2, 0.6));
            AssertNoAllocation(() => _samples.EvaluatePositions(_positions));
            AssertNoAllocation(() => _samples.EvaluatePositions(_positions.AsSpan(), 0.4, 0.1));
            AssertNoAllocation(() => _samples.GetClippedSampleCount(out _, out _));
            AssertNoAllocation(() => _samples.GetSamplingValues(0.3, out _, out _));
        }

        [Test]
        public void ModifierKeyEditsDoNotAllocate()
        {
            var group = new SizeModifier();
            group.AddKey(new SizeKey(new ModifierRegion(0.1, 0.4), 2f));
            group.AddKey(new SizeKey(new ModifierRegion(0.5, 0.9), 3f));
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                group.SetKey(1, new SizeKey(new ModifierRegion(0.5, 0.9), _toggle));
            });
            AssertNoAllocation(() => group.GetKey(0));
            AssertNoAllocation(() => _ = group.KeyCount);
        }
    }
}
