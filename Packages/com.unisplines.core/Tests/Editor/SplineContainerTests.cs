using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Tests
{
    public class SplineContainerTests
    {
        GameObject _gameObject;
        SplineContainer _spline;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("Spline");
            _gameObject.transform.SetPositionAndRotation(new Vector3(3f, -2f, 5f), Quaternion.Euler(20f, 60f, -35f));
            _gameObject.transform.localScale = new Vector3(2f, 1.5f, 0.5f);
            _spline = _gameObject.AddComponent<SplineContainer>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        static ControlPoint[] Points(int count)
        {
            var points = TestSplines.RandomPoints(91, count);
            for (var i = 0; i < points.Length; i++) points[i].Mode = TangentMode.Mirrored;
            return points;
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-3f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        void AssertSerializedMatchesNative()
        {
            var serialized = new SerializedObject(_spline).FindProperty("_points");
            var native = _spline.Native.Points;
            Assert.That(serialized.arraySize, Is.EqualTo(native.Length));
            for (var i = 0; i < native.Length; i++)
            {
                var element = serialized.GetArrayElementAtIndex(i);
                var position = new float3(element.FindPropertyRelative("Position.x").floatValue, element.FindPropertyRelative("Position.y").floatValue, element.FindPropertyRelative("Position.z").floatValue);
                Assert.That(position, Is.EqualTo(native[i].Position));
                Assert.That(element.FindPropertyRelative("Size").floatValue, Is.EqualTo(native[i].Size));
            }
        }

        [Test]
        public void EditModeKeepsSerializedArrayAndNativeSplineInSync()
        {
            _spline.SetPoints(Points(6), SplineSpace.Local);
            AssertSerializedMatchesNative();
            _spline.SetPointPosition(2, new float3(9f, 8f, 7f), SplineSpace.Local);
            AssertSerializedMatchesNative();
            _spline.SetPointSize(3, 4.5f, SplineSpace.Local);
            AssertSerializedMatchesNative();
            _spline.AddPoint(new ControlPoint(new float3(1f, 2f, 3f)));
            AssertSerializedMatchesNative();
            _spline.InsertPoint(1, new ControlPoint(new float3(-1f, 0f, 2f)));
            AssertSerializedMatchesNative();
            _spline.RemovePoint(4);
            AssertSerializedMatchesNative();
            Assert.That(_spline.PointCount, Is.EqualTo(7));
        }

        [Test]
        public void UndoOfRecordedPointChangeRestoresNativeSpline()
        {
            _spline.SetPoints(Points(5), SplineSpace.Local);
            Undo.IncrementCurrentGroup();
            var original = _spline.GetPoint(2, SplineSpace.Local);
            var before = _spline.EvaluatePosition(0.5);
            Undo.RecordObject(_spline, "Move point");
            _spline.SetPointPosition(2, original.Position + new float3(5f, 5f, 5f), SplineSpace.Local);
            Undo.FlushUndoRecordObjects();
            Assert.That(math.distance(before, _spline.EvaluatePosition(0.5)), Is.GreaterThan(0.1f));
            Undo.PerformUndo();
            _spline.RebuildImmediate();
            Assert.That(_spline.GetPoint(2, SplineSpace.Local).Position, Is.EqualTo(original.Position));
            AssertClose(before, _spline.EvaluatePosition(0.5), 1e-5f);
            AssertSerializedMatchesNative();
        }

        [Test]
        public void PointRoundTripsInBothSpaces([Values] SplineSpace containerSpace)
        {
            _spline.Space = containerSpace;
            _spline.SetPoints(Points(5));
            var world = new ControlPoint(new float3(4f, -1f, 2f)) { Size = 2f, Normal = math.normalize(new float3(0.2f, 1f, 0.1f)) };
            world.SetTangentOut(new float3(1f, 0.5f, -0.25f));
            _spline.SetPoint(1, world, SplineSpace.World);
            var back = _spline.GetPoint(1, SplineSpace.World);
            AssertClose(world.Position, back.Position);
            AssertClose(world.TangentOut, back.TangentOut);
            AssertClose(world.TangentIn, back.TangentIn);
            Assert.That(back.Size, Is.EqualTo(world.Size).Within(1e-4f));
            var local = _spline.GetPoint(1, SplineSpace.Local);
            AssertClose(_gameObject.transform.InverseTransformPoint(world.Position), local.Position);
            _spline.SetPoint(1, local, SplineSpace.Local);
            AssertClose(world.Position, _spline.GetPoint(1, SplineSpace.World).Position);
            AssertClose(world.Position, _spline.EvaluateAtPoint(1).Position);
        }

        [Test]
        public void PerFieldSettersRoundTrip([Values] SplineSpace space)
        {
            _spline.SetPoints(Points(4));
            _spline.SetPointPosition(1, new float3(1f, 2f, 3f), space);
            AssertClose(new float3(1f, 2f, 3f), _spline.GetPointPosition(1, space));
            _spline.SetPointTangentIn(1, new float3(0.5f, 0f, 0f), space);
            AssertClose(new float3(0.5f, 0f, 0f), _spline.GetPointTangentIn(1, space));
            AssertClose(new float3(-0.5f, 0f, 0f), _spline.GetPointTangentOut(1, space));
            _spline.SetPointTangentOut(2, new float3(0f, 0f, 1f), space);
            AssertClose(new float3(0f, 0f, 1f), _spline.GetPointTangentOut(2, space));
            _spline.SetPointSize(2, 3f, space);
            Assert.That(_spline.GetPointSize(2, space), Is.EqualTo(3f).Within(1e-4f));
            _spline.SetPointNormal(2, new float3(0f, 1f, 0f), SplineSpace.Local);
            AssertClose(new float3(0f, 1f, 0f), _spline.GetPointNormal(2, SplineSpace.Local));
            _spline.SetPointColor(3, Color.red);
            Assert.That(_spline.GetPointColor(3), Is.EqualTo(Color.red));
        }

        [Test]
        public void SpaceChangeKeepsWorldShape()
        {
            _spline.SetPoints(Points(6));
            var before = _spline.EvaluatePosition(0.37);
            _spline.Space = SplineSpace.World;
            AssertClose(before, _spline.EvaluatePosition(0.37));
            _gameObject.transform.position += Vector3.one;
            _spline.RebuildImmediate();
            AssertClose(before, _spline.EvaluatePosition(0.37));
            _spline.Space = SplineSpace.Local;
            AssertClose(before, _spline.EvaluatePosition(0.37));
            AssertSerializedMatchesNative();
        }

        [Test]
        public void LocalSpaceFollowsTransformAfterRebuild()
        {
            _spline.SetPoints(Points(4), SplineSpace.Local);
            var local = _spline.GetPoint(0, SplineSpace.Local).Position;
            _gameObject.transform.SetPositionAndRotation(new Vector3(-7f, 1f, 2f), Quaternion.Euler(0f, 90f, 0f));
            _spline.RebuildImmediate();
            AssertClose(_gameObject.transform.TransformPoint(local), _spline.EvaluatePosition(0.0));
        }

        [Test]
        public void PointPercentsAndIndices()
        {
            _spline.SetPoints(Points(5));
            for (var i = 0; i < 5; i++) Assert.That(_spline.GetPointPercent(i), Is.EqualTo(i / 4.0).Within(1e-12));
            Assert.That(_spline.PercentToPointIndex(0.3), Is.EqualTo(1));
            Assert.That(_spline.PercentToPointIndex(0.3, Direction.Backward), Is.EqualTo(2));
            Assert.That(_spline.PercentToPointIndex(0.5), Is.EqualTo(2));
            Assert.That(_spline.PercentToPointIndex(0.5, Direction.Backward), Is.EqualTo(2));
            Assert.That(_spline.PercentToPointIndex(1.0), Is.EqualTo(4));
            Assert.That(_spline.PercentToPointIndex(2.0, Direction.Backward), Is.EqualTo(4));
            _spline.Closed = true;
            Assert.That(_spline.GetPointPercent(2), Is.EqualTo(0.4).Within(1e-12));
            Assert.That(_spline.PercentToPointIndex(0.9), Is.EqualTo(4));
            Assert.That(_spline.PercentToPointIndex(0.9, Direction.Backward), Is.EqualTo(0));
            _spline.SampleMode = SampleMode.Uniform;
            var distances = _spline.Native.SegmentDistances;
            for (var i = 0; i < 5; i++)
            {
                var percent = _spline.GetPointPercent(i);
                Assert.That(percent, Is.EqualTo(distances[i] / distances[5]).Within(1e-12));
                Assert.That(_spline.PercentToPointIndex(percent), Is.EqualTo(i));
                Assert.That(_spline.PercentToPointIndex(percent + 1e-4), Is.EqualTo(i));
                Assert.That(_spline.PercentToPointIndex(percent + 1e-4, Direction.Backward), Is.EqualTo((i + 1) % 5));
                AssertClose(_spline.GetPointPosition(i), _spline.EvaluatePosition(percent));
            }
        }

        [Test]
        public void EaseCurvesChangeInterpolation()
        {
            var a = new ControlPoint(new float3(0f, 0f, 0f)) { Size = 1f };
            var b = new ControlPoint(new float3(10f, 0f, 0f)) { Size = 3f };
            _spline.Space = SplineSpace.World;
            _spline.Type = SplineType.Linear;
            _spline.SetPoints(new[] { a, b });
            Assert.That(_spline.Evaluate(0.25).Size, Is.EqualTo(1.5f).Within(1e-4f));
            var curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            _spline.ValueEase = curve;
            Assert.That(_spline.Evaluate(0.25).Size, Is.EqualTo(1f + 2f * curve.Evaluate(0.25f)).Within(2e-3f));
            Assert.That(_spline.Evaluate(0.25).Size, Is.Not.EqualTo(1.5f).Within(0.05f));
            _spline.ValueEase = null;
            Assert.That(_spline.Evaluate(0.25).Size, Is.EqualTo(1.5f).Within(1e-4f));
        }

        [Test]
        public void DisabledContainerReturnsDefaultsAndKeepsPoints()
        {
            _spline.SetPoints(Points(4), SplineSpace.Local);
            var position = _spline.GetPoint(1, SplineSpace.Local).Position;
            _gameObject.SetActive(false);
            Assert.That(_spline.Native.IsCreated, Is.False);
            Assert.That(_spline.Evaluate(0.5).Position, Is.EqualTo(float3.zero));
            Assert.That(_spline.Length, Is.EqualTo(0f));
            Assert.That(_spline.Travel(0.2, 5f), Is.EqualTo(0.2));
            Assert.That(_spline.RaycastAll(new RaycastHit[2], new double[2], ~0), Is.EqualTo(0));
            Assert.That(_spline.PointCount, Is.EqualTo(4));
            Assert.That(_spline.GetPoint(1, SplineSpace.Local).Position, Is.EqualTo(position));
            _spline.SetPointPosition(1, new float3(1f, 1f, 1f), SplineSpace.Local);
            _spline.RebuildImmediate();
            _gameObject.SetActive(true);
            Assert.That(_spline.Native.IsCreated, Is.True);
            Assert.That(_spline.GetPoint(1, SplineSpace.Local).Position, Is.EqualTo(new float3(1f, 1f, 1f)));
        }

        [Test]
        public void VersionIsMonotonicAcrossEnableCycles()
        {
            _spline.SetPoints(Points(4));
            _spline.RebuildImmediate();
            var version = _spline.Version;
            _spline.RebuildImmediate();
            Assert.That(_spline.Version, Is.EqualTo(version));
            _spline.SetPointPosition(1, new float3(5f, 5f, 5f));
            Assert.That(_spline.Version, Is.EqualTo(version));
            _spline.Evaluate(0.5);
            Assert.That(_spline.Version, Is.EqualTo(version + 1));
            _spline.enabled = false;
            _spline.enabled = true;
            Assert.That(_spline.Version, Is.GreaterThan(version + 1));
        }

        [Test]
        public void GetPointsFillsSpanAndList([Values] SplineSpace space)
        {
            var points = Points(6);
            _spline.SetPoints(points, space);
            var span = new ControlPoint[4];
            Assert.That(_spline.GetPoints(span, space), Is.EqualTo(4));
            for (var i = 0; i < 4; i++) AssertClose(points[i].Position, span[i].Position);
            using var list = new NativeList<ControlPoint>(0, Allocator.Temp);
            _spline.GetPoints(list, space);
            Assert.That(list.Length, Is.EqualTo(6));
            for (var i = 0; i < 6; i++) AssertClose(points[i].Position, list[i].Position);
        }
    }
}
