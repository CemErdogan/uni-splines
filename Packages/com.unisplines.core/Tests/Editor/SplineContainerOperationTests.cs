using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public class SplineContainerOperationTests
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        SplineContainer Create(ControlPoint[] points, SplineType type, bool closed = false)
        {
            var gameObject = new GameObject("Spline");
            _objects.Add(gameObject);
            gameObject.transform.SetPositionAndRotation(new Vector3(2f, -1f, 3f), Quaternion.Euler(10f, 30f, 0f));
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.Type = type;
            spline.Closed = closed;
            spline.SetPoints(points, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        static ControlPoint[] BezierPoints(int count, bool ring = false)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2f * math.PI / count;
                var position = ring ? new float3(math.cos(angle) * 6f, math.sin(i * 1.3f), math.sin(angle) * 6f) : new float3(i * 3f, math.sin(i * 0.9f) * 2f, math.cos(i * 0.4f));
                points[i] = new ControlPoint(position) { Mode = TangentMode.Broken, Size = 1f + i * 0.1f };
                points[i].TangentOut = ring ? new float3(-math.sin(angle), 0.2f, math.cos(angle)) * 2f : new float3(1f, 0.5f * (i % 3 - 1), 0.3f);
                points[i].TangentIn = -points[i].TangentOut * 0.8f;
            }
            return points;
        }

        static ControlPoint[] Wave(int count)
        {
            var points = TestSplines.RandomPoints(311, count);
            for (var i = 0; i < count; i++) points[i].Position = new float3(i * 2f, points[i].Position.y, points[i].Position.z);
            return points;
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-3f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        static float3[] Shape(SplineContainer spline, int count, bool reversed = false)
        {
            var positions = new float3[count + 1];
            for (var i = 0; i <= count; i++) positions[i] = spline.EvaluatePosition(reversed ? 1.0 - (double)i / count : (double)i / count);
            return positions;
        }

        static void AssertSerializedMatchesNative(SplineContainer spline)
        {
            var serialized = new SerializedObject(spline).FindProperty("_points");
            var native = spline.Native.Points;
            Assert.That(serialized.arraySize, Is.EqualTo(native.Length));
            for (var i = 0; i < native.Length; i++)
            {
                var element = serialized.GetArrayElementAtIndex(i);
                var position = new float3(element.FindPropertyRelative("Position.x").floatValue, element.FindPropertyRelative("Position.y").floatValue, element.FindPropertyRelative("Position.z").floatValue);
                Assert.That(position, Is.EqualTo(native[i].Position));
            }
        }

        [Test]
        public void ReversePreservesShape([Values(SplineType.Bezier, SplineType.CatmullRom, SplineType.Linear)] SplineType type, [Values] bool closed)
        {
            var spline = Create(BezierPoints(7, closed), type, closed);
            var before = Shape(spline, 40);
            var first = spline.GetPoint(0);
            var last = spline.GetPoint(6);
            spline.Reverse();
            Assert.That(spline.PointCount, Is.EqualTo(7));
            AssertClose(last.Position, spline.GetPoint(0).Position);
            AssertClose(first.Position, spline.GetPoint(6).Position);
            AssertSerializedMatchesNative(spline);
            if (closed)
            {
                for (var i = 0; i < 7; i++) AssertClose(spline.EvaluatePosition(spline.GetPointPercent(i)), spline.GetPoint(i).Position);
                return;
            }
            var after = Shape(spline, 40, true);
            for (var i = 0; i < before.Length; i++) AssertClose(before[i], after[i], 2e-3f);
        }

        [Test]
        public void CloseWeldsADuplicatedEndPoint()
        {
            var points = BezierPoints(5);
            var withDuplicate = new ControlPoint[6];
            points.CopyTo(withDuplicate, 0);
            withDuplicate[5] = points[0];
            withDuplicate[5].TangentIn = new float3(0f, 0f, -2f);
            var spline = Create(withDuplicate, SplineType.Bezier);
            Assert.That(spline.Close(), Is.True);
            Assert.That(spline.Closed, Is.True);
            Assert.That(spline.PointCount, Is.EqualTo(5));
            Assert.That(spline.GetPoint(0, SplineSpace.Local).TangentIn, Is.EqualTo(new float3(0f, 0f, -2f)));
            AssertSerializedMatchesNative(spline);
            Assert.That(spline.Close(), Is.True);
            Assert.That(spline.PointCount, Is.EqualTo(5));
            var open = Create(BezierPoints(4), SplineType.Bezier);
            Assert.That(open.Close(), Is.True);
            Assert.That(open.PointCount, Is.EqualTo(4));
            var tiny = Create(BezierPoints(2), SplineType.Bezier);
            Assert.That(tiny.Close(), Is.False);
            Assert.That(tiny.Closed, Is.False);
        }

        [Test]
        public void BreakOpensAtAChosenPointAndKeepsTheShape()
        {
            var spline = Create(BezierPoints(6, true), SplineType.Bezier, true);
            var before = new float3[6];
            for (var i = 0; i < 6; i++) before[i] = spline.EvaluatePosition((i + 0.5) / 6.0);
            var pointTwo = spline.GetPoint(2).Position;
            spline.Break(2);
            Assert.That(spline.Closed, Is.False);
            Assert.That(spline.PointCount, Is.EqualTo(7));
            AssertClose(pointTwo, spline.GetPoint(0).Position);
            AssertClose(pointTwo, spline.GetPoint(6).Position);
            for (var i = 0; i < 6; i++) AssertClose(before[(i + 2) % 6], spline.EvaluatePosition((i + 0.5) / 6.0));
            AssertSerializedMatchesNative(spline);
            var count = spline.PointCount;
            spline.Break();
            Assert.That(spline.PointCount, Is.EqualTo(count));
            var ring = Create(BezierPoints(5, true), SplineType.Bezier, true);
            var first = ring.GetPoint(0).Position;
            ring.Break();
            AssertClose(first, ring.GetPoint(0).Position);
            AssertClose(first, ring.GetPoint(5).Position);
        }

        [Test]
        public void ConvertToBezierKeepsTheCatmullRomShape([Values] bool closed)
        {
            var spline = Create(Wave(8), SplineType.CatmullRom, closed);
            var before = Shape(spline, 64);
            spline.ConvertToBezier();
            Assert.That(spline.Type, Is.EqualTo(SplineType.Bezier));
            var after = Shape(spline, 64);
            for (var i = 0; i < before.Length; i++) AssertClose(before[i], after[i], 2e-3f);
            var version = spline.Version;
            spline.ConvertToBezier();
            spline.RebuildImmediate();
            Assert.That(spline.Version, Is.EqualTo(version));
        }

        [Test]
        public void SplitMovesTheSecondPartIntoTheDestination([Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode)
        {
            var spline = Create(BezierPoints(6), SplineType.Bezier);
            spline.SampleMode = mode;
            var destinationObject = new GameObject("Destination");
            _objects.Add(destinationObject);
            destinationObject.transform.position = new Vector3(-5f, 0f, 1f);
            var destination = destinationObject.AddComponent<SplineContainer>();
            var splitPoint = spline.EvaluatePosition(0.37);
            var end = spline.EvaluatePosition(1.0);
            var start = spline.EvaluatePosition(0.0);
            var length = spline.Length;
            var firstLength = spline.CalculateLength(0.0, 0.37);
            spline.Split(0.37, destination);
            AssertClose(start, spline.EvaluatePosition(0.0));
            AssertClose(splitPoint, spline.EvaluatePosition(1.0));
            AssertClose(splitPoint, destination.EvaluatePosition(0.0));
            AssertClose(end, destination.EvaluatePosition(1.0));
            Assert.That(destination.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(spline.Length, Is.EqualTo(firstLength).Within(firstLength * 1e-3f));
            Assert.That(spline.Length + destination.Length, Is.EqualTo(length).Within(length * 1e-3f));
            AssertSerializedMatchesNative(spline);
            AssertSerializedMatchesNative(destination);
        }

        [TestCase(0.0)]
        [TestCase(1.0)]
        public void SplitAtAnEndOfAnOpenSplineChangesNothing(double percent)
        {
            var spline = Create(BezierPoints(4), SplineType.Bezier);
            var destination = Create(BezierPoints(3), SplineType.CatmullRom);
            var before = spline.GetPointsArray();
            var destinationBefore = destination.GetPointsArray();
            spline.Split(percent, destination);
            Assert.That(spline.PointCount, Is.EqualTo(4));
            Assert.That(destination.PointCount, Is.EqualTo(3));
            Assert.That(destination.Type, Is.EqualTo(SplineType.CatmullRom));
            for (var i = 0; i < before.Length; i++) AssertClose(before[i].Position, spline.GetPointPosition(i));
            for (var i = 0; i < destinationBefore.Length; i++) AssertClose(destinationBefore[i].Position, destination.GetPointPosition(i));
        }

        [Test]
        public void SplitOnAClosedSplineOpensItAtThePercent([Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode)
        {
            var spline = Create(BezierPoints(6, true), SplineType.Bezier, true);
            spline.SampleMode = mode;
            var splitPoint = spline.EvaluatePosition(0.61);
            var length = spline.Length;
            spline.Split(0.61, null);
            Assert.That(spline.Closed, Is.False);
            Assert.That(spline.PointCount, Is.EqualTo(8));
            AssertClose(splitPoint, spline.EvaluatePosition(0.0));
            AssertClose(splitPoint, spline.EvaluatePosition(1.0));
            Assert.That(spline.Length, Is.EqualTo(length).Within(length * 1e-3f));
        }

        [Test]
        public void MergeJoinsTheChosenEnds([Values] SplineOps.Endpoint thisEnd, [Values] SplineOps.Endpoint otherEnd, [Values] bool weld)
        {
            var spline = Create(BezierPoints(4), SplineType.Bezier);
            var otherPoints = BezierPoints(3);
            for (var i = 0; i < otherPoints.Length; i++) otherPoints[i].Position += new float3(0f, 10f, 0f);
            var other = Create(otherPoints, SplineType.Bezier);
            other.transform.position = new Vector3(7f, 1f, -2f);
            var thisEndPoint = spline.GetPoint(thisEnd == SplineOps.Endpoint.End ? 3 : 0).Position;
            var otherFar = other.GetPoint(otherEnd == SplineOps.Endpoint.End ? 0 : 2).Position;
            spline.Merge(other, thisEnd, otherEnd, weld);
            Assert.That(spline.PointCount, Is.EqualTo(weld ? 6 : 7));
            var far = thisEnd == SplineOps.Endpoint.End ? spline.GetPoint(spline.PointCount - 1).Position : spline.GetPoint(0).Position;
            AssertClose(otherFar, far);
            if (!weld)
            {
                var joint = thisEnd == SplineOps.Endpoint.End ? spline.GetPoint(3).Position : spline.GetPoint(3).Position;
                AssertClose(thisEndPoint, joint);
            }
            Assert.That(other.PointCount, Is.EqualTo(3));
            AssertSerializedMatchesNative(spline);
        }

        [Test]
        public void OperationsWorkWithUndo()
        {
            var spline = Create(BezierPoints(6), SplineType.CatmullRom);
            var original = new ControlPoint[spline.PointCount];
            spline.GetPoints(original, SplineSpace.Local);
            var before = Shape(spline, 20);
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(spline, "Reverse");
            spline.Reverse();
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(spline, "Convert");
            spline.ConvertToBezier();
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(spline, "Close");
            spline.Close();
            Undo.FlushUndoRecordObjects();
            Assert.That(spline.Closed, Is.True);
            Undo.PerformUndo();
            Undo.PerformUndo();
            Undo.PerformUndo();
            spline.RebuildImmediate();
            Assert.That(spline.Closed, Is.False);
            Assert.That(spline.Type, Is.EqualTo(SplineType.CatmullRom));
            Assert.That(spline.PointCount, Is.EqualTo(original.Length));
            for (var i = 0; i < original.Length; i++) Assert.That(spline.GetPoint(i, SplineSpace.Local).Position, Is.EqualTo(original[i].Position));
            var after = Shape(spline, 20);
            for (var i = 0; i < before.Length; i++) AssertClose(before[i], after[i], 1e-5f);
            AssertSerializedMatchesNative(spline);
        }

        [Test]
        public void ProjectWrappersAgreeWithTheCore()
        {
            var spline = Create(Wave(12), SplineType.CatmullRom);
            var native = spline.Native;
            var random = new Unity.Mathematics.Random(5);
            var positions = new NativeArray<float3>(32, Allocator.Temp);
            var results = new NativeArray<NearestPoint>(32, Allocator.Temp);
            var expected = new NativeArray<NearestPoint>(32, Allocator.Temp);
            for (var i = 0; i < positions.Length; i++) positions[i] = random.NextFloat3(-4f, 24f);
            for (var i = 0; i < positions.Length; i++)
            {
                native.Project(positions[i], out var core, 0.1, 0.8);
                var wrapped = spline.Project(positions[i], 0.1, 0.8);
                Assert.That(wrapped.Percent, Is.EqualTo(core.Percent));
                AssertClose(core.Position, wrapped.Position, 1e-6f);
                native.ProjectCached(positions[i], out var cached);
                spline.Project(positions[i], out var cachedWrapped, 0.0, 1.0, EvaluateMode.Cached);
                Assert.That(cachedWrapped.Percent, Is.EqualTo(cached.Percent));
                native.ProjectNear(positions[i], 0.5, out var near);
                Assert.That(spline.ProjectNear(positions[i], 0.5).Percent, Is.EqualTo(near.Percent));
            }
            native.Project(positions, expected);
            spline.Project(positions, results);
            for (var i = 0; i < positions.Length; i++) Assert.That(results[i].Percent, Is.EqualTo(expected[i].Percent));
            native.ProjectCached(positions, expected, 0.2, 0.6);
            spline.Project(positions.AsReadOnlySpan(), results.AsSpan(), 0.2, 0.6, EvaluateMode.Cached);
            for (var i = 0; i < positions.Length; i++) Assert.That(results[i].Percent, Is.EqualTo(expected[i].Percent));
            var onCurve = spline.EvaluatePosition(0.42);
            Assert.That(spline.Project(onCurve).Percent, Is.EqualTo(0.42).Within(1e-4));
            spline.enabled = false;
            Assert.That(spline.Project(onCurve).Percent, Is.EqualTo(0.0));
            spline.Project(positions, results);
            Assert.That(results[3].Percent, Is.EqualTo(0.0));
            spline.enabled = true;
        }

        [Test]
        public void FrameModeIsPushedAndRebuilds()
        {
            var spline = Create(Wave(8), SplineType.CatmullRom);
            Assert.That(spline.FrameMode, Is.EqualTo(FrameMode.Interpolated));
            var version = spline.Version;
            spline.FrameMode = FrameMode.MinimalTwist;
            Assert.That(spline.Native.FrameMode, Is.EqualTo(FrameMode.MinimalTwist));
            Assert.That(spline.Version, Is.GreaterThan(version));
            version = spline.Version;
            spline.FrameMode = FrameMode.MinimalTwist;
            spline.RebuildImmediate();
            Assert.That(spline.Version, Is.EqualTo(version));
            spline.enabled = false;
            spline.enabled = true;
            Assert.That(spline.Native.FrameMode, Is.EqualTo(FrameMode.MinimalTwist));
            Assert.That(new SerializedObject(spline).FindProperty("_frameMode").enumValueIndex, Is.EqualTo((int)FrameMode.MinimalTwist));
        }

        [Test]
        public void SameCountOperationsAndProjectionDoNotAllocate()
        {
            var spline = Create(Wave(12), SplineType.Bezier);
            var positions = new NativeArray<float3>(16, Allocator.Persistent);
            var results = new NativeArray<NearestPoint>(16, Allocator.Persistent);
            try
            {
                var target = new float3(3f, 1f, 0f);
                NUnit.Framework.TestDelegate reverse = () => spline.Reverse();
                NUnit.Framework.TestDelegate project = () =>
                {
                    spline.Project(target);
                    spline.Project(target, out _, 0.2, 0.9, EvaluateMode.Cached);
                    spline.ProjectNear(target, 0.3);
                    spline.Project(positions, results);
                };
                reverse();
                project();
                NoAllocation.Assert(reverse);
                NoAllocation.Assert(project);
            }
            finally
            {
                positions.Dispose();
                results.Dispose();
            }
        }
    }
}
