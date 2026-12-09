using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class SplineConsumerAllocationTests
    {
        GameObject _root;
        SplineContainer _spline;
        SplineContainer _other;
        SplineConsumerProbe _user;
        Transform _target;
        NativeArray<double> _percents;
        NativeArray<CurveSample> _samples;
        int _toggle;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Root");
            _spline = new GameObject("Spline").AddComponent<SplineContainer>();
            _spline.transform.SetParent(_root.transform);
            _other = new GameObject("Other").AddComponent<SplineContainer>();
            _other.transform.SetParent(_root.transform);
            var points = new ControlPoint[12];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, math.sin(i), math.cos(i * 0.5f)));
            _spline.Closed = true;
            _spline.SetPoints(points);
            _other.SetPoints(points);
            _target = new GameObject("Target").transform;
            _target.SetParent(_root.transform);
            _user = new GameObject("User").AddComponent<SplineConsumerProbe>();
            _user.transform.SetParent(_root.transform);
            _user.Spline = _spline;
            _user.SetClipRange(0.8, 0.4);
            _user.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.1, 0.5, 0.2f, 0.8f), new float2(1f, 2f)) };
            _user.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.2, 0.9), new float3(0f, 20f, 0f)), new RotationKey(new ModifierRegion(0.0, 1.0), _target) };
            _user.ColorModifier.Keys = new[] { new ColorKey(new ModifierRegion(0.0, 0.3), Color.red, ColorModifierMode.Add) };
            _user.SizeModifier.Keys = new[] { new SizeKey(new ModifierRegion(0.5, 0.7), 0.5f) };
            _user.RebuildImmediate();
            _percents = new NativeArray<double>(64, Allocator.Persistent);
            for (var i = 0; i < _percents.Length; i++) _percents[i] = i / 63.0;
            _samples = new NativeArray<CurveSample>(64, Allocator.Persistent);
        }

        [TearDown]
        public void TearDown()
        {
            _percents.Dispose();
            _samples.Dispose();
            Object.DestroyImmediate(_user.gameObject);
            Object.DestroyImmediate(_root);
        }

        static void AssertNoAllocation(NUnit.Framework.TestDelegate call)
        {
            call();
            call();
            NoAllocation.Assert(call);
        }

        [Test]
        public void QueriesDoNotAllocate([Values] EvaluateMode mode)
        {
            var position = new float3(3f, 1f, 0f);
            AssertNoAllocation(() => _user.Evaluate(0.3, mode));
            AssertNoAllocation(() => _user.Evaluate(0.3, out _, mode));
            AssertNoAllocation(() => _user.EvaluatePosition(0.3, mode));
            AssertNoAllocation(() => _user.Evaluate(_percents, _samples, mode));
            AssertNoAllocation(() => _user.Evaluate(_percents.AsReadOnlySpan(), _samples.AsSpan(), mode));
            AssertNoAllocation(() => _user.Project(position, mode));
            AssertNoAllocation(() => _user.Project(position, out _, mode));
            AssertNoAllocation(() => _user.CalculateLength(0.1, 0.9));
            AssertNoAllocation(() => _user.Travel(0.1, 3f));
            AssertNoAllocation(() => _user.Travel(0.9, 3f, out _, Direction.Backward));
            AssertNoAllocation(() => _user.ClipPercent(0.9));
            AssertNoAllocation(() => _user.UnclipPercent(0.5));
            AssertNoAllocation(() => _user.GetSample(5, out _));
            AssertNoAllocation(() => _ = _user.SampleCount);
            AssertNoAllocation(() =>
            {
                var sample = _user.Evaluate(0.4);
                _user.ModifySample(ref sample);
            });
        }

        [Test]
        public void BuildingAndSettingDoNotAllocate()
        {
            AssertNoAllocation(() => _user.RebuildImmediate());
            AssertNoAllocation(() =>
            {
                _user.Rebuild();
                SplineSystem.Step(UpdateMode.Update);
            });
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                _spline.SetPointPosition(3, new float3(6f, _toggle, 0f));
                _target.position = new Vector3(_toggle, 5f, 0f);
                SplineSystem.Step(UpdateMode.Update);
            });
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                _user.SetClipRange(0.1 * _toggle, 0.9);
                _user.ClipFrom = 0.2;
                _user.ClipTo = 0.7;
                _user.Clip = new ClipRange(0.7, 0.3);
                _user.AutoRebuild = _toggle == 0;
                _user.BuildOnAwake = _toggle == 1;
                _user.BuildOnEnable = _toggle == 0;
                _user.UpdateMethod = (UpdateMethod)(_toggle * 2);
                _user.OffsetModifier.Blend = 0.5f + _toggle * 0.25f;
                _user.SizeModifier.SetDirty();
                _user.RebuildImmediate();
            });
            AssertNoAllocation(() =>
            {
                _toggle ^= 1;
                _user.Spline = _toggle == 0 ? _spline : _other;
                _user.RebuildImmediate();
            });
            AssertNoAllocation(() =>
            {
                _ = _user.Spline;
                _ = _user.Clip;
                _ = _user.ClipFrom;
                _ = _user.ClipTo;
                _ = _user.UpdateMethod;
                _ = _user.AutoRebuild;
                _ = _user.BuildOnAwake;
                _ = _user.BuildOnEnable;
                _ = _user.OffsetModifier;
                _ = _user.RotationModifier;
                _ = _user.ColorModifier;
                _ = _user.SizeModifier;
            });
            Assert.That(_user.Builds, Is.GreaterThan(6));
        }
    }
}
