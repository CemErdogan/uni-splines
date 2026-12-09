using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class PlacementRuleEditTests
    {
        GameObject _root;
        GameObject _prefab;
        SineRule _rule;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Root");
            _prefab = new GameObject("Prefab");
            _rule = ScriptableObject.CreateInstance<SineRule>();
            _rule.Frequency = 0.25f;
            _rule.Amplitude = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_prefab);
            Object.DestroyImmediate(_rule);
        }

        T Add<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(_root.transform);
            return child.AddComponent<T>();
        }

        [Test]
        public void EditingARuleAssetInTheInspectorRebuildsItsPlacements()
        {
            var spline = Add<SplineContainer>("Line");
            spline.Type = SplineType.Linear;
            spline.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(10f, 0f, 0f)) }, SplineSpace.Local);
            var instances = Add<SplineInstances>("Instances");
            instances.Count = 5;
            instances.OffsetRule = _rule;
            instances.Spline = spline;
            var objects = Add<SplineObjects>("Objects");
            objects.Prefabs = new[] { _prefab };
            objects.Count = 5;
            objects.ScaleRule = _rule;
            objects.Spline = spline;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.GetPose(4).Position.y, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(objects.GetPose(4).Scale.y, Is.EqualTo(2f).Within(1e-4f));
            var builds = instances.BuildCount;
            var serialized = new SerializedObject(_rule);
            serialized.FindProperty("_amplitude").floatValue = 3f;
            serialized.ApplyModifiedProperties();
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.BuildCount, Is.EqualTo(builds + 1));
            Assert.That(instances.GetPose(4).Position.y, Is.EqualTo(3f).Within(1e-4f));
            Assert.That(objects.GetPose(4).Scale.y, Is.EqualTo(4f).Within(1e-4f));
            _rule.Amplitude = 0.5f;
            _rule.NotifyChanged();
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(objects.GetPose(4).Scale.y, Is.EqualTo(1.5f).Within(1e-4f));
        }
    }
}
