using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class ControllerObjectsUndoTests
    {
        readonly List<Object> _objects = new List<Object>();
        SplineContainer _spline;
        GameObject _item;

        [SetUp]
        public void SetUp()
        {
            Undo.ClearAll();
            _spline = Track(new GameObject("Spline")).AddComponent<SplineContainer>();
            _spline.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(10f, 0f, 0f)) }, SplineSpace.Local);
            _spline.RebuildImmediate();
            _item = Track(new GameObject("Item"));
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearAll();
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
            if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
        }

        const string TempFolder = "Assets/UniSplinesObjectsUndoTemp";

        GameObject Track(GameObject gameObject)
        {
            _objects.Add(gameObject);
            return gameObject;
        }

        SplineObjects CreateObjects(int count)
        {
            var objects = Track(new GameObject("Objects")).AddComponent<SplineObjects>();
            objects.Prefabs = new[] { _item };
            objects.Count = count;
            objects.Spline = _spline;
            objects.RebuildImmediate();
            return objects;
        }

        [Test]
        public void UndoAndRedoOfCountKeepChildrenTracked()
        {
            var objects = CreateObjects(5);
            Assert.That(objects.transform.childCount, Is.EqualTo(5));
            Undo.IncrementCurrentGroup();
            var serialized = new SerializedObject(objects);
            serialized.FindProperty("_count").intValue = 10;
            serialized.ApplyModifiedProperties();
            objects.RebuildImmediate();
            Assert.That(objects.transform.childCount, Is.EqualTo(10));
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Undo.PerformUndo();
            objects.RebuildImmediate();
            Assert.That(objects.Count, Is.EqualTo(5));
            Assert.That(objects.ObjectCount, Is.EqualTo(5));
            Assert.That(objects.transform.childCount, Is.EqualTo(5));
            Undo.PerformRedo();
            objects.RebuildImmediate();
            Assert.That(objects.Count, Is.EqualTo(10));
            Assert.That(objects.ObjectCount, Is.EqualTo(10));
            Assert.That(objects.transform.childCount, Is.EqualTo(10));
        }

        static void SetCount(SplineObjects objects, int count)
        {
            Undo.IncrementCurrentGroup();
            var serialized = new SerializedObject(objects);
            serialized.FindProperty("_count").intValue = count;
            serialized.ApplyModifiedProperties();
            objects.RebuildImmediate();
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
        }

        static GameObject[] Children(SplineObjects objects, int count)
        {
            var children = new GameObject[count];
            for (var i = 0; i < count; i++) children[i] = objects.transform.GetChild(i).gameObject;
            return children;
        }

        static void AssertKept(GameObject[] kept, SplineObjects objects)
        {
            for (var i = 0; i < kept.Length; i++)
            {
                Assert.That(kept[i] != null, Is.True);
                Assert.That(objects.transform.GetChild(i).gameObject, Is.SameAs(kept[i]));
                Assert.That(objects.GetObject(i), Is.SameAs(kept[i].transform));
            }
        }

        [Test]
        public void UndoOfCountIncreaseKeepsTheEarlierObjects()
        {
            var objects = CreateObjects(5);
            var kept = Children(objects, 5);
            SetCount(objects, 8);
            Assert.That(objects.transform.childCount, Is.EqualTo(8));
            Undo.PerformUndo();
            objects.RebuildImmediate();
            objects.RebuildImmediate();
            Assert.That(objects.transform.childCount, Is.EqualTo(5));
            Assert.That(objects.ObjectCount, Is.EqualTo(5));
            AssertKept(kept, objects);
        }

        [Test]
        public void PrefabInstanceKeepsItsOwnObjectsThroughUndoAndCountChanges()
        {
            AssetDatabase.CreateFolder("Assets", "UniSplinesObjectsUndoTemp");
            var item = PrefabUtility.SaveAsPrefabAsset(_item, TempFolder + "/Item.prefab");
            var source = CreateObjects(3);
            source.Prefabs = new[] { item };
            source.RebuildImmediate();
            var asset = PrefabUtility.SaveAsPrefabAsset(source.gameObject, TempFolder + "/Objects.prefab");
            var instance = Track((GameObject)PrefabUtility.InstantiatePrefab(asset));
            var objects = instance.GetComponent<SplineObjects>();
            objects.Spline = _spline;
            objects.RebuildImmediate();
            Assert.That(instance.transform.childCount, Is.EqualTo(3));
            var kept = Children(objects, 3);
            SetCount(objects, 6);
            Assert.That(instance.transform.childCount, Is.EqualTo(6));
            Undo.PerformUndo();
            objects.RebuildImmediate();
            objects.RebuildImmediate();
            Assert.That(instance.transform.childCount, Is.EqualTo(3));
            AssertKept(kept, objects);
            objects.Count = 1;
            objects.RebuildImmediate();
            objects.RebuildImmediate();
            Assert.That(instance.transform.childCount, Is.EqualTo(1));
            Assert.That(PrefabUtility.IsPartOfPrefabInstance(kept[0]), Is.True);
            objects.Count = 3;
            objects.RebuildImmediate();
            objects.RebuildImmediate();
            Assert.That(objects.ObjectCount, Is.EqualTo(3));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
