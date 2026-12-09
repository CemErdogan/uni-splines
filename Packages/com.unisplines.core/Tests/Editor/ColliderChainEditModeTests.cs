using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class ColliderChainEditModeTests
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

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        static int ActiveChildren(Transform parent)
        {
            var count = 0;
            for (var i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).gameObject.activeSelf) count++;
            }
            return count;
        }

        [Test]
        public void HierarchyTogglesKeepOneSetOfColliders()
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            var points = new ControlPoint[5];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, math.sin(i), 0f));
            spline.SetPoints(points);
            spline.RebuildImmediate();
            var parent = Create("Parent");
            var holder = new GameObject("Chain");
            holder.transform.SetParent(parent.transform, false);
            var chain = holder.AddComponent<SplineBoxColliders>();
            chain.Spline = spline;
            chain.RebuildImmediate();
            var expected = chain.ColliderCount;
            Assert.That(expected, Is.GreaterThan(1));
            var created = SplineBoxColliders.CreatedCount;
            for (var i = 0; i < 3; i++)
            {
                parent.SetActive(false);
                parent.SetActive(true);
                holder.SetActive(false);
                holder.SetActive(true);
                chain.RebuildImmediate();
                Assert.That(holder.transform.childCount, Is.EqualTo(expected));
                Assert.That(ActiveChildren(holder.transform), Is.EqualTo(expected));
                Assert.That(chain.ColliderCount, Is.EqualTo(expected));
            }
            Assert.That(SplineBoxColliders.CreatedCount, Is.EqualTo(created));
            chain.enabled = false;
            Assert.That(ActiveChildren(holder.transform), Is.EqualTo(0));
            chain.enabled = true;
            chain.RebuildImmediate();
            Assert.That(holder.transform.childCount, Is.EqualTo(expected));
            Assert.That(ActiveChildren(holder.transform), Is.EqualTo(expected));
        }
    }
}
