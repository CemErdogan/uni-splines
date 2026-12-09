using System.Collections.Generic;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UniSplines.Tests
{
    public class EditorPointEditTests
    {
        readonly List<GameObject> _objects = new List<GameObject>();
        SplineContainer _spline;

        [SetUp]
        public void SetUp()
        {
            _spline = CreateSpline("Spline", SplineType.Bezier);
            Undo.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearAll();
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        SplineContainer CreateSpline(string name, SplineType type)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            gameObject.transform.SetPositionAndRotation(new Vector3(2f, 1f, -3f), Quaternion.Euler(0f, 30f, 10f));
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.Type = type;
            var points = new ControlPoint[5];
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = new ControlPoint(new float3(i * 2f, math.sin(i), math.cos(i)));
                points[i].TangentOut = new float3(0.6f, 0.1f, 0f);
                points[i].TangentIn = -points[i].TangentOut;
            }
            spline.SetPoints(points, SplineSpace.Local);
            return spline;
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-4f)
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
                Assert.That(element.FindPropertyRelative("Position.x").floatValue, Is.EqualTo(native[i].Position.x));
                Assert.That(element.FindPropertyRelative("Position.y").floatValue, Is.EqualTo(native[i].Position.y));
                Assert.That(element.FindPropertyRelative("TangentOut.x").floatValue, Is.EqualTo(native[i].TangentOut.x));
            }
        }

        ControlPoint[] Snapshot()
        {
            var points = new ControlPoint[_spline.PointCount];
            _spline.GetPoints(points, SplineSpace.Local);
            return points;
        }

        void AssertPoints(ControlPoint[] expected)
        {
            Assert.That(_spline.PointCount, Is.EqualTo(expected.Length));
            for (var i = 0; i < expected.Length; i++)
            {
                AssertClose(expected[i].Position, _spline.GetPoint(i, SplineSpace.Local).Position);
                AssertClose(expected[i].TangentOut, _spline.GetPoint(i, SplineSpace.Local).TangentOut);
            }
            AssertSerializedMatchesNative();
            var native = _spline.Native;
            for (var i = 0; i < expected.Length; i++) AssertClose(_spline.GetPoint(i).Position, native.EvaluateAtPoint(i).Position, 1e-3f);
        }

        void UndoRedo(ControlPoint[] before, ControlPoint[] after)
        {
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Undo.PerformUndo();
            AssertPoints(before);
            Undo.PerformRedo();
            AssertPoints(after);
        }

        [Test]
        public void ModifyThroughGuiPathIsOneUndoStep()
        {
            var before = Snapshot();
            var points = PointEdit.Read(_spline, SplineSpace.World);
            var selection = new[] { 1, 3 };
            PointTransforms.Rotate(points, selection, SplineOps.Center(points, selection), quaternion.RotateY(0.7f), true, true);
            PointEdit.Modify(_spline, points, selection, SplineSpace.World, "Rotate Spline Points");
            var after = Snapshot();
            Assert.That(math.distance(before[1].Position, after[1].Position), Is.GreaterThan(0.1f));
            UndoRedo(before, after);
        }

        [Test]
        public void DeleteSelectionKeepsNodeBindingsAndUndoes()
        {
            var node = new GameObject("Node").AddComponent<SplineNode>();
            _objects.Add(node.gameObject);
            node.transform.position = _spline.GetPoint(4).Position;
            node.AddConnection(_spline, 4);
            Undo.ClearAll();
            var before = Snapshot();
            var selection = new PointSelection();
            selection.Add(1);
            selection.Add(2);
            PointEdit.Delete(_spline, selection);
            Assert.That(_spline.PointCount, Is.EqualTo(3));
            Assert.That(node.GetConnection(0).PointIndex, Is.EqualTo(2));
            Assert.That(selection.Count, Is.EqualTo(0));
            var after = Snapshot();
            UndoRedo(before, after);
            Undo.PerformUndo();
            Assert.That(node.GetConnection(0).PointIndex, Is.EqualTo(4));
        }

        [Test]
        public void AddPointAtStartAndEnd()
        {
            var before = Snapshot();
            var world = SplinePreferences.NewPoint(new Vector3(20f, 0f, 0f), Vector3.up);
            var index = PointEdit.Add(_spline, true, world, NewPointNormal.Default, false);
            Assert.That(index, Is.EqualTo(5));
            AssertClose(new float3(20f, 0f, 0f), _spline.GetPoint(5).Position);
            var after = Snapshot();
            UndoRedo(before, after);
            index = PointEdit.Add(_spline, false, SplinePreferences.NewPoint(new Vector3(-20f, 0f, 0f), Vector3.up), NewPointNormal.Calculate, true);
            Assert.That(index, Is.EqualTo(0));
            AssertClose(new float3(-20f, 0f, 0f), _spline.GetPoint(0).Position);
            Assert.That(_spline.GetNode(0), Is.Not.Null);
        }

        [Test]
        public void InsertOnSplineKeepsShapeAndRemapsNodes()
        {
            var node = new GameObject("Node").AddComponent<SplineNode>();
            _objects.Add(node.gameObject);
            node.transform.position = _spline.GetPoint(3).Position;
            node.AddConnection(_spline, 3);
            Undo.ClearAll();
            var before = Snapshot();
            var expected = SplineRayHit.Evaluate(_spline.Native.Segments[1], 0.4f);
            var index = PointEdit.InsertOnSpline(_spline, 1, 0.4f);
            Assert.That(index, Is.EqualTo(2));
            AssertClose(expected, _spline.GetPoint(2).Position, 1e-3f);
            Assert.That(node.GetConnection(0).PointIndex, Is.EqualTo(4));
            var after = Snapshot();
            UndoRedo(before, after);
        }

        [Test]
        public void PointOperationsAreUndoable()
        {
            var before = Snapshot();
            PointEdit.Flatten(_spline, ReadOnlySpan(), SplineOps.Axis.Y, SplineOps.FlattenTarget.Both);
            var y = _spline.GetPoint(0).Position.y;
            for (var i = 1; i < _spline.PointCount; i++) Assert.That(_spline.GetPoint(i).Position.y, Is.EqualTo(y).Within(1e-4f));
            UndoRedo(before, Snapshot());
            Undo.PerformUndo();
            PointEdit.ApplyNormals(_spline, new[] { 0, 2 }, NormalOperation.Down, float3.zero, new float3(0f, 0f, 1f), 0f);
            AssertClose(new float3(0f, -1f, 0f), math.normalize(_spline.GetPoint(2).Normal));
            AssertClose(new float3(0f, 1f, 0f), math.normalize(_spline.GetPoint(1).Normal), 0.25f);
            PointEdit.MoveTransformToSelection(_spline, new[] { 4 });
            var world = _spline.GetPoint(4).Position;
            AssertClose(world, _spline.transform.position);
            AssertClose(float3.zero, _spline.GetPoint(4, SplineSpace.Local).Position);
        }

        static System.ReadOnlySpan<int> ReadOnlySpan()
        {
            return System.ReadOnlySpan<int>.Empty;
        }

        [Test]
        public void SetTransformKeepsWorldPoints()
        {
            var world = new ControlPoint[_spline.PointCount];
            _spline.GetPoints(world);
            PointEdit.SetTransformKeepPoints(_spline, new Vector3(9f, 9f, 9f), Quaternion.Euler(40f, 0f, 0f), new Vector3(2f, 2f, 2f), "Move Spline Transform");
            for (var i = 0; i < world.Length; i++) AssertClose(world[i].Position, _spline.GetPoint(i).Position, 1e-3f);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Undo.PerformUndo();
            AssertClose(new float3(2f, 1f, -3f), _spline.transform.position);
            for (var i = 0; i < world.Length; i++) AssertClose(world[i].Position, _spline.GetPoint(i).Position, 1e-3f);
        }

        [Test]
        public void MirrorPreviewEqualsSplineOpsAndApplies()
        {
            using var preview = new ShapePreview();
            var tool = new MirrorTool { Axis = SplineOps.Axis.X, Center = _spline.transform.TransformPoint(new Vector3(4f, 0f, 0f)), WeldDistance = 0.01f };
            var local = Snapshot();
            var expected = new NativeList<ControlPoint>(16, Allocator.Temp);
            SplineOps.MirrorAcrossPlane(local, false, SplineOps.Axis.X, new float3(4f, 0f, 0f), false, 0.01f, expected);
            tool.Preview(_spline, preview);
            Assert.That(preview.Active, Is.True);
            Assert.That(preview.Points.Length, Is.EqualTo(expected.Length));
            for (var i = 0; i < expected.Length; i++) AssertClose(expected[i].Position, preview.Points[i].Position, 1e-3f);
            Assert.That(_spline.PointCount, Is.EqualTo(5));
            var before = Snapshot();
            preview.Apply(_spline, "Mirror Spline");
            Assert.That(preview.Active, Is.False);
            var after = Snapshot();
            Assert.That(after.Length, Is.EqualTo(expected.Length));
            for (var i = 0; i < expected.Length; i++) AssertClose(expected[i].Position, after[i].Position, 1e-3f);
            UndoRedo(before, after);
            expected.Dispose();
        }

        [Test]
        public void PrimitivePreviewAndApply()
        {
            using var preview = new ShapePreview();
            var settings = new PrimitiveSettings { Kind = PrimitiveKind.Polygon, Sides = 6, Radius = new Vector2(3f, 3f) };
            settings.Preview(_spline, preview);
            Assert.That(preview.Points.Length, Is.EqualTo(6));
            Assert.That(preview.Segments.Length, Is.EqualTo(6));
            preview.Apply(_spline, "Apply Primitive");
            Assert.That(_spline.PointCount, Is.EqualTo(6));
            Assert.That(_spline.Closed, Is.True);
            Assert.That(_spline.Type, Is.EqualTo(SplineType.Linear));
            Assert.That(math.length(_spline.GetPoint(0, SplineSpace.Local).Position), Is.EqualTo(3f).Within(1e-4f));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(_spline.PointCount, Is.EqualTo(5));
            Assert.That(_spline.Closed, Is.False);
            Assert.That(_spline.Type, Is.EqualTo(SplineType.Bezier));
        }

        [Test]
        public void TriggerHandlePercentFromRay()
        {
            var target = _spline.Evaluate(0.62);
            var origin = target.Position + new float3(0.3f, 8f, -6f);
            var ray = new Ray(origin, math.normalize(target.Position - origin));
            Assert.That(SplineRayHit.ProjectRay(_spline, ray, 16, out var percent, out var position), Is.True);
            Assert.That(percent, Is.EqualTo(0.62).Within(2e-3));
            AssertClose(target.Position, position, 1e-2f);
        }

        [Test]
        public void NodeFirstConnectionOptions()
        {
            var pointBefore = _spline.GetPoint(2);
            var snapAlign = new GameObject("A").AddComponent<SplineNode>();
            _objects.Add(snapAlign.gameObject);
            snapAlign.transform.position = new Vector3(50f, 0f, 0f);
            NodeConnect.Connect(snapAlign, _spline, 2, FirstConnection.SnapAndAlign);
            AssertClose(pointBefore.Position, snapAlign.transform.position);
            AssertClose(pointBefore.Position, _spline.GetPoint(2).Position);
            var sample = _spline.EvaluateAtPoint(2);
            AssertClose(sample.Forward, (float3)(snapAlign.transform.rotation * Vector3.forward), 1e-3f);
            snapAlign.Tick(UpdateMode.All);
            AssertClose(pointBefore.TangentOut, _spline.GetPoint(2).TangentOut, 1e-3f);
            AssertClose(pointBefore.Normal, _spline.GetPoint(2).Normal, 1e-3f);

            var other = _spline.GetPoint(0);
            var snap = new GameObject("B").AddComponent<SplineNode>();
            _objects.Add(snap.gameObject);
            snap.transform.SetPositionAndRotation(new Vector3(50f, 0f, 0f), Quaternion.Euler(0f, 45f, 0f));
            NodeConnect.Connect(snap, _spline, 0, FirstConnection.SnapNode);
            AssertClose(other.Position, snap.transform.position);
            Assert.That(Quaternion.Angle(snap.transform.rotation, Quaternion.Euler(0f, 45f, 0f)), Is.LessThan(1e-3f));

            var move = new GameObject("C").AddComponent<SplineNode>();
            _objects.Add(move.gameObject);
            move.transform.position = new Vector3(50f, 1f, 2f);
            NodeConnect.Connect(move, _spline, 4, FirstConnection.MovePoint);
            AssertClose(new float3(50f, 1f, 2f), _spline.GetPoint(4).Position);
            AssertClose(new float3(50f, 1f, 2f), move.transform.position);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(move.ConnectionCount, Is.EqualTo(0));
            Assert.That(math.distance(_spline.GetPoint(4).Position, new float3(50f, 1f, 2f)), Is.GreaterThan(1f));
        }

        [Test]
        public void DisabledSplineIsIgnoredSafely()
        {
            _spline.enabled = false;
            var ray = new Ray(new Vector3(0f, 10f, 0f), Vector3.down);
            Assert.That(SplineRayHit.ProjectRay(_spline, ray, 8, out _, out _), Is.False);
            Assert.DoesNotThrow(() => PointEdit.ApplyNormals(_spline, new[] { 0 }, NormalOperation.Calculate, float3.zero, new float3(0f, 0f, 1f), 0f));
            Assert.DoesNotThrow(() => PointEdit.DistributeEvenly(_spline, System.ReadOnlySpan<int>.Empty));
            Assert.DoesNotThrow(() => PointEdit.Add(_spline, true, SplinePreferences.NewPoint(Vector3.one, Vector3.up), NewPointNormal.Calculate, false));
            Assert.That(_spline.PointCount, Is.EqualTo(6));
            Assert.That(PointEdit.InsertOnSpline(_spline, 0, 0.5f), Is.EqualTo(1));
            Assert.That(_spline.PointCount, Is.EqualTo(7));
        }

        [Test]
        public void MergeIsOneUndoStepAndRefusesSelf()
        {
            var other = CreateSpline("Other", SplineType.Bezier);
            Undo.ClearAll();
            Assert.That(PointEdit.Merge(_spline, _spline, SplineOps.Endpoint.End, SplineOps.Endpoint.Start, true, true), Is.False);
            Assert.That(_spline != null, Is.True);
            var before = Snapshot();
            Assert.That(PointEdit.Merge(_spline, other, SplineOps.Endpoint.End, SplineOps.Endpoint.Start, false, true), Is.True);
            Assert.That(_spline.PointCount, Is.EqualTo(10));
            Assert.That(other == null, Is.True);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            AssertPoints(before);
            var restored = GameObject.Find("Other");
            Assert.That(restored, Is.Not.Null);
            _objects.Add(restored);
            Assert.That(restored.GetComponent<SplineContainer>().PointCount, Is.EqualTo(5));
        }

        [Test]
        public void SplitOpenSplineCreatesSecondSplineAndUndoes()
        {
            var before = Snapshot();
            var world = new ControlPoint[_spline.PointCount];
            _spline.GetPoints(world);
            var second = PointEdit.Split(_spline, 0.5);
            Assert.That(second, Is.Not.Null);
            _objects.Add(second.gameObject);
            Assert.That(_spline.PointCount + second.PointCount, Is.GreaterThanOrEqualTo(6));
            AssertClose(world[4].Position, second.GetPoint(second.PointCount - 1).Position, 1e-3f);
            AssertClose(_spline.GetPoint(_spline.PointCount - 1).Position, second.GetPoint(0).Position, 1e-3f);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            AssertPoints(before);
            Assert.That(second == null, Is.True);
        }

        [Test]
        public void MirrorApplyUsesPointsEditedAfterThePreview()
        {
            var mirror = SplineEditState.Mirror;
            var savedTool = SplineEditState.Tool;
            var savedAxis = mirror.Axis;
            var savedFlip = mirror.Flip;
            var savedWeld = mirror.WeldDistance;
            var savedCenter = mirror.Center;
            try
            {
                SplineEditState.Tool = SplineTool.Mirror;
                mirror.Axis = SplineOps.Axis.X;
                mirror.Flip = false;
                mirror.WeldDistance = 0.01f;
                mirror.Center = _spline.transform.TransformPoint(new Vector3(4f, 0f, 0f));
                SplineContainerEditor.ShowPreview(_spline, mirror);
                var points = PointEdit.Read(_spline, SplineSpace.Local);
                points[0].Position += new float3(0f, 3f, 0f);
                points[4].Position += new float3(0f, 3f, 0f);
                PointEdit.Modify(_spline, points, new[] { 0, 4 }, SplineSpace.Local, "Move Spline Points");
                var moved = Snapshot();
                var expected = new NativeList<ControlPoint>(16, Allocator.Temp);
                SplineOps.MirrorAcrossPlane(moved, false, SplineOps.Axis.X, new float3(4f, 0f, 0f), false, 0.01f, expected);
                SplineContainerEditor.ApplyPreview(_spline, "Mirror Spline");
                var after = Snapshot();
                Assert.That(after.Length, Is.EqualTo(expected.Length));
                for (var i = 0; i < expected.Length; i++) AssertClose(expected[i].Position, after[i].Position, 1e-3f);
                var found = false;
                for (var i = 0; i < after.Length; i++) found |= math.distance(after[i].Position, moved[0].Position) < 1e-3f || math.distance(after[i].Position, moved[4].Position) < 1e-3f;
                Assert.That(found, Is.True);
                expected.Dispose();
            }
            finally
            {
                SplineContainerEditor.Preview.Dispose();
                SplineEditState.Tool = savedTool;
                mirror.Axis = savedAxis;
                mirror.Flip = savedFlip;
                mirror.WeldDistance = savedWeld;
                mirror.Center = savedCenter;
            }
        }

        [Test]
        public void ShownMirrorPreviewFollowsPointsEditedAfterIt([Values(false, true)] bool undo)
        {
            var mirror = SplineEditState.Mirror;
            var savedTool = SplineEditState.Tool;
            var savedAxis = mirror.Axis;
            var savedFlip = mirror.Flip;
            var savedWeld = mirror.WeldDistance;
            var savedCenter = mirror.Center;
            var fresh = new ShapePreview();
            try
            {
                SplineEditState.Tool = SplineTool.Mirror;
                mirror.Axis = SplineOps.Axis.X;
                mirror.Flip = false;
                mirror.WeldDistance = 0.01f;
                mirror.Center = _spline.transform.TransformPoint(new Vector3(4f, 0f, 0f));
                if (undo)
                {
                    var moved = PointEdit.Read(_spline, SplineSpace.Local);
                    moved[0].Position += new float3(0f, 3f, 0f);
                    moved[4].Position += new float3(0f, 3f, 0f);
                    PointEdit.Modify(_spline, moved, new[] { 0, 4 }, SplineSpace.Local, "Move Spline Points");
                    Undo.FlushUndoRecordObjects();
                }
                SplineContainerEditor.ShowPreview(_spline, mirror);
                var built = SplineContainerEditor.ShownPreview(_spline).ToArray();
                if (undo)
                {
                    Undo.PerformUndo();
                }
                else
                {
                    var points = PointEdit.Read(_spline, SplineSpace.Local);
                    points[0].Position += new float3(0f, 3f, 0f);
                    points[4].Position += new float3(0f, 3f, 0f);
                    PointEdit.Modify(_spline, points, new[] { 0, 4 }, SplineSpace.Local, "Move Spline Points");
                }
                var shown = SplineContainerEditor.ShownPreview(_spline).ToArray();
                mirror.Preview(_spline, fresh);
                var expected = fresh.Segments.ToArray();
                Assert.That(shown.Length, Is.EqualTo(expected.Length));
                var changed = false;
                for (var i = 0; i < expected.Length; i++)
                {
                    Assert.That(math.distance(expected[i].C0, shown[i].C0) + math.distance(expected[i].C3, shown[i].C3), Is.LessThan(1e-4f));
                    changed |= math.distance(built[i].C0, shown[i].C0) + math.distance(built[i].C3, shown[i].C3) > 1e-3f;
                }
                Assert.That(changed, Is.True);
            }
            finally
            {
                fresh.Dispose();
                SplineContainerEditor.Preview.Dispose();
                SplineEditState.Tool = savedTool;
                mirror.Axis = savedAxis;
                mirror.Flip = savedFlip;
                mirror.WeldDistance = savedWeld;
                mirror.Center = savedCenter;
            }
        }

        [Test]
        public void SplitAtAnEndOfAnOpenSplineChangesNothing([Values(0.0, 1e-6, 1.0 - 1e-6, 1.0)] double percent, [Values] bool uniform)
        {
            var points = new ControlPoint[4];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, math.sin(i), 0f));
            _spline.SetPoints(points, SplineSpace.Local);
            if (uniform) _spline.SampleMode = SampleMode.Uniform;
            Undo.ClearAll();
            var before = Snapshot();
            var containers = Object.FindObjectsByType<SplineContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            var group = Undo.GetCurrentGroup();
            Assert.That(PointEdit.Split(_spline, percent), Is.Null);
            Assert.That(Object.FindObjectsByType<SplineContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(containers));
            Assert.That(Undo.GetCurrentGroup(), Is.EqualTo(group));
            AssertPoints(before);
        }

        [Test]
        public void UniformSplitAwayFromTheEndsStillSplits()
        {
            _spline.SampleMode = SampleMode.Uniform;
            var second = PointEdit.Split(_spline, 0.01);
            Assert.That(second, Is.Not.Null);
            _objects.Add(second.gameObject);
            Assert.That(_spline.PointCount, Is.EqualTo(2));
            Assert.That(second.PointCount, Is.EqualTo(5));
        }

        [Test]
        public void SplitCopiesTheSettingsThatShapeTheSecondHalf()
        {
            var spline = CreateSpline("Linear", SplineType.Linear);
            spline.LinearAverageDirection = true;
            spline.AdaptiveAngle = 12f;
            spline.RefineArcLength = true;
            spline.BakeSamples = false;
            spline.ValueEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            spline.NormalEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            spline.DrawThickness = 3f;
            var knots = new CurveSample[spline.PointCount];
            for (var i = 0; i < knots.Length; i++) knots[i] = spline.EvaluateAtPoint(i);
            var second = PointEdit.Split(spline, 0.5);
            Assert.That(second, Is.Not.Null);
            _objects.Add(second.gameObject);
            Assert.That(second.PointCount, Is.EqualTo(3));
            AssertClose(knots[3].Forward, second.EvaluateAtPoint(1).Forward, 1e-3f);
            Assert.That(second.LinearAverageDirection, Is.True);
            Assert.That(second.AdaptiveAngle, Is.EqualTo(12f));
            Assert.That(second.RefineArcLength, Is.True);
            Assert.That(second.BakeSamples, Is.False);
            Assert.That(second.DrawThickness, Is.EqualTo(3f));
            Assert.That(second.ValueEase, Is.Not.Null.And.Not.SameAs(spline.ValueEase));
            Assert.That(second.ValueEase.length, Is.EqualTo(spline.ValueEase.length));
            Assert.That(second.NormalEase, Is.Not.Null.And.Not.SameAs(spline.NormalEase));
            for (var i = 0; i < second.PointCount; i++) AssertClose(knots[2 + i].Position, second.EvaluateAtPoint(i).Position, 1e-3f);
        }

        [Test]
        public void SplitPutsTheNewSplineInTheSourceScene()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var spline = CreateSpline("Other Scene", SplineType.Bezier);
                SceneManager.MoveGameObjectToScene(spline.gameObject, scene);
                var second = PointEdit.Split(spline, 0.5);
                Assert.That(second, Is.Not.Null);
                _objects.Add(second.gameObject);
                Assert.That(second.gameObject.scene, Is.EqualTo(scene));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void SwapTangentsTogglesInversion()
        {
            var node = new GameObject("Node").AddComponent<SplineNode>();
            _objects.Add(node.gameObject);
            NodeConnect.Connect(node, _spline, 1, FirstConnection.SnapNode);
            Assert.That(node.GetConnection(0).InvertTangents, Is.False);
            NodeConnect.SwapTangents(node, 0);
            Assert.That(node.GetConnection(0).InvertTangents, Is.True);
            NodeConnect.Disconnect(node, 0);
            Assert.That(node.ConnectionCount, Is.EqualTo(0));
            Assert.That(_spline.GetNode(1), Is.Null);
        }
    }
}
