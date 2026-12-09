using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class SplineContainerSystemTests
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            SplineSystem.ParallelRebuildCost = SplineSystem.DefaultParallelRebuildCost;
            for (var i = 0; i < _objects.Count; i++) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

        SplineContainer Create(ControlPoint[] points)
        {
            var gameObject = new GameObject("Spline");
            _objects.Add(gameObject);
            gameObject.transform.SetPositionAndRotation(new Vector3(2f, 1f, -3f), Quaternion.Euler(15f, 30f, 45f));
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.SetPoints(points, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        [UnityTest]
        public IEnumerator EditorUpdateRebuildsWithoutQuery()
        {
            var points = TestSplines.RandomPoints(97, 6);
            var spline = Create(points);
            var version = spline.Version;
            spline.SetPointPosition(2, new float3(4f, 4f, 4f));
            yield return null;
            yield return null;
            Assert.That(spline.Version, Is.GreaterThan(version));
            version = spline.Version;
            spline.transform.position = new Vector3(20f, 0f, 0f);
            yield return null;
            yield return null;
            Assert.That(spline.Version, Is.GreaterThan(version));
            Assert.That(math.distance((float3)spline.transform.TransformPoint(points[0].Position), spline.EvaluatePosition(0.0)), Is.LessThan(1e-3f));
        }

        [Test]
        public void JobRebuildMatchesDirectRebuild([Values] SampleMode mode, [Values] bool movesEveryPoint)
        {
            var points = TestSplines.RandomPoints(98, 40);
            var direct = new SplineContainer[3];
            var jobs = new SplineContainer[3];
            for (var i = 0; i < 3; i++)
            {
                direct[i] = Create(points);
                jobs[i] = Create(points);
                direct[i].SampleMode = mode;
                jobs[i].SampleMode = mode;
                direct[i].RebuildImmediate();
                jobs[i].RebuildImmediate();
            }
            var moved = TestSplines.RandomPoints(99, 40);
            for (var i = 0; i < 3; i++)
            {
                if (movesEveryPoint) direct[i].SetPoints(moved, SplineSpace.Local);
                else direct[i].SetPoint(17, moved[17], SplineSpace.Local);
            }
            SplineSystem.ParallelRebuildCost = int.MaxValue;
            var parallel = SplineSystem.ParallelRebuildCount;
            SplineSystem.Step(UpdateMode.All);
            Assert.That(SplineSystem.ParallelRebuildCount, Is.EqualTo(parallel));
            for (var i = 0; i < 3; i++)
            {
                if (movesEveryPoint) jobs[i].SetPoints(moved, SplineSpace.Local);
                else jobs[i].SetPoint(17, moved[17], SplineSpace.Local);
            }
            SplineSystem.ParallelRebuildCost = 0;
            SplineSystem.Step(UpdateMode.All);
            Assert.That(SplineSystem.ParallelRebuildCount, Is.EqualTo(parallel + 3));
            for (var i = 0; i < 3; i++)
            {
                Assert.That(jobs[i].IsDirty, Is.False);
                Assert.That(jobs[i].Version, Is.EqualTo(direct[i].Version));
                var expected = direct[i].Native;
                var actual = jobs[i].Native;
                Assert.That(actual.Length, Is.EqualTo(expected.Length).Within(expected.Length * 1e-6f));
                Assert.That(actual.SampleCount, Is.EqualTo(expected.SampleCount));
                for (var k = 0; k < expected.SampleCount; k += 5)
                {
                    Assert.That(math.distance(actual.BakedSamples[k].PositionSize, expected.BakedSamples[k].PositionSize), Is.LessThan(1e-4f));
                    Assert.That(math.distance(actual.BakedSamples[k].ForwardDistance, expected.BakedSamples[k].ForwardDistance), Is.LessThan(expected.Length * 1e-6f + 1e-5f));
                }
                for (var k = 0; k <= 20; k++) Assert.That(math.distance(actual.EvaluatePosition(k / 20.0), expected.EvaluatePosition(k / 20.0)), Is.LessThan(1e-4f));
            }
        }
    }
}
