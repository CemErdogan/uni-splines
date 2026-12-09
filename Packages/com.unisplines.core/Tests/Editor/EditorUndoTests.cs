using System.Collections.Generic;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Tests
{
    public class EditorUndoTests
    {
        readonly List<Object> _objects = new List<Object>();
        GameObject _gameObject;
        SplineContainer _spline;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("Spline");
            _gameObject.transform.position = new Vector3(1f, 2f, 3f);
            _spline = _gameObject.AddComponent<SplineContainer>();
            var points = new ControlPoint[4];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, 0f, 0f));
            _spline.SetPoints(points);
            Undo.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearAll();
            Object.DestroyImmediate(_gameObject);
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        SplineContainer CreateSpline(string name, float z)
        {
            var spline = Create(name).AddComponent<SplineContainer>();
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, z)), new ControlPoint(new float3(3f, 1f, z)), new ControlPoint(new float3(6f, 0f, z + 2f)) }, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        SplineNode Bind(SplineContainer spline, int index)
        {
            var node = Create("Node").AddComponent<SplineNode>();
            node.transform.position = spline.GetPoint(index).Position;
            node.AddConnection(spline, index);
            return node;
        }

        static void AssertBound(SplineNode node, SplineContainer spline, int index)
        {
            Assert.That(spline != null, Is.True);
            var found = false;
            for (var k = 0; k < node.ConnectionCount; k++) found |= node.GetConnection(k).Spline == spline && node.GetConnection(k).PointIndex == index;
            Assert.That(found, Is.True, "node lost its connection");
            Assert.That(spline.GetNode(index), Is.SameAs(node));
        }

        [Test]
        public void UndoOfMergeWithDestroyRestoresNodeBindings()
        {
            var other = CreateSpline("Merged", 5f);
            var node = Bind(other, 1);
            var child = Bind(other, 2);
            child.transform.SetParent(other.transform, true);
            Undo.ClearAll();
            Assert.That(PointEdit.Merge(_spline, other, SplineOps.Endpoint.End, SplineOps.Endpoint.Start, false, true), Is.True);
            Assert.That(other == null, Is.True);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            var restored = GameObject.Find("Merged");
            Assert.That(restored, Is.Not.Null);
            _objects.Add(restored);
            var restoredSpline = restored.GetComponent<SplineContainer>();
            AssertBound(node, restoredSpline, 1);
            AssertBound(restoredSpline.GetNode(2), restoredSpline, 2);
            Undo.PerformRedo();
            Assert.That(restoredSpline == null, Is.True);
            Assert.That(node.ConnectionCount, Is.EqualTo(0));
        }

        [Test]
        public void UndoOfBakeThatRemovesTheSplineRestoresNodeBindings()
        {
            var spline = CreateSpline("Removed", 5f);
            var splineObject = spline.gameObject;
            var node = Bind(spline, 2);
            var tube = Create("Tube").AddComponent<SplineTube>();
            tube.Spline = spline;
            tube.RebuildImmediate();
            Undo.ClearAll();
            Undo.IncrementCurrentGroup();
            _objects.AddRange(MeshBaker.Bake(new List<SplineMeshGenerator> { tube }, new BakeOptions { Format = BakeFormat.Scene, RemoveSpline = true }, null));
            Assert.That(spline == null, Is.True);
            Undo.PerformUndo();
            AssertBound(node, splineObject.GetComponent<SplineContainer>(), 2);
        }

        [Test]
        public void UndoRestoresSerializedAndNativePoints()
        {
            var before = _spline.GetPoint(1);
            SplineUndo.Record(_spline, "Move Point");
            _spline.SetPointPosition(1, new float3(5f, 6f, 7f));
            SplineUndo.Finish(_spline);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Undo.PerformUndo();
            AssertClose(before.Position, _spline.GetPoint(1).Position);
            AssertClose(before.Position, _spline.Native.EvaluateAtPoint(1).Position);
            AssertSerializedMatchesNative();
            Undo.PerformRedo();
            AssertClose(new float3(5f, 6f, 7f), _spline.GetPoint(1).Position);
            AssertClose(new float3(5f, 6f, 7f), _spline.Native.EvaluateAtPoint(1).Position);
            AssertSerializedMatchesNative();
        }

        static void AssertClose(float3 expected, float3 actual)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(1e-4f), $"expected {expected} actual {actual}");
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
                Assert.That(element.FindPropertyRelative("Position.z").floatValue, Is.EqualTo(native[i].Position.z));
            }
        }
    }
}
