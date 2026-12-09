using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class SplineSystemBookkeepingTests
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

        GameObject CreateRegistered()
        {
            var gameObject = new GameObject("Registered");
            _objects.Add(gameObject);
            var points = new ControlPoint[6];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, math.sin(i * 0.9f) * 2f, 0f));
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.SetPoints(points, SplineSpace.Local);
            spline.RebuildImmediate();
            gameObject.AddComponent<SplineLength>().Spline = spline;
            gameObject.AddComponent<SplineBlend>();
            gameObject.AddComponent<SplineNode>();
            return gameObject;
        }

        static void AssertFollowsTransform(GameObject gameObject)
        {
            var spline = gameObject.GetComponent<SplineContainer>();
            var version = spline.Version;
            gameObject.transform.position += new Vector3(3f, 0f, 0f);
            SplineSystem.Step(UpdateMode.All);
            Assert.That(spline.Version, Is.GreaterThan(version));
        }

        [Test]
        public void InstantiatedCopyRegistersOnItsOwn()
        {
            var original = CreateRegistered();
            var copy = Object.Instantiate(original);
            _objects.Add(copy);
            AssertFollowsTransform(copy);
            Object.DestroyImmediate(original);
            AssertFollowsTransform(copy);
            Object.DestroyImmediate(copy);
        }

        [Test]
        public void ComponentsDisableCleanlyAfterAssemblyReloadTeardown()
        {
            var gameObject = CreateRegistered();
#if UNITY_EDITOR
            var live = SplineContainer.LiveNativeCount;
#endif
            SplineSystem.Drain();
            gameObject.SetActive(false);
#if UNITY_EDITOR
            Assert.That(SplineContainer.LiveNativeCount, Is.EqualTo(live - 1));
#endif
            gameObject.SetActive(true);
            AssertFollowsTransform(gameObject);
        }

        [Test]
        public void SubsystemRegistrationKeepsLiveRegistrations()
        {
            var first = CreateRegistered();
            var second = CreateRegistered();
#if UNITY_EDITOR
            var live = SplineContainer.LiveNativeCount;
#endif
            SplineSystem.Initialize();
#if UNITY_EDITOR
            SplineContainer.LiveNativeCount = live;
#endif
            AssertFollowsTransform(first);
            AssertFollowsTransform(second);
            first.SetActive(false);
            AssertFollowsTransform(second);
            second.SetActive(false);
            first.SetActive(true);
            AssertFollowsTransform(first);
        }
    }
}
