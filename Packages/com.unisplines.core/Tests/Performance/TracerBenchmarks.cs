using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;

namespace UniSplines.Tests.Performance
{
    public class TracerBenchmarks
    {
        const int SplineCount = 10;
        const float Frame = 1f / 60f;

        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--) Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

        static ControlPoint[] Ring(int count, float radius)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2f * math.PI / count;
                points[i] = new ControlPoint(new float3(math.cos(angle) * radius, math.sin(i * 1.3f), math.sin(angle) * radius));
            }
            return points;
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        SplineContainer[] Splines(bool triggers)
        {
            var splines = new SplineContainer[SplineCount];
            for (var s = 0; s < SplineCount; s++)
            {
                splines[s] = Create("Spline").AddComponent<SplineContainer>();
                splines[s].Closed = true;
                splines[s].SetPoints(Ring(16, 10f + s));
                splines[s].RebuildImmediate();
                if (!triggers) continue;
                var group = splines[s].AddMarkerGroup("Main");
                for (var t = 0; t < 20; t++) group.AddTrigger(t * 0.05 + 0.01, TriggerType.Both);
            }
            return splines;
        }

        SplineMover[] Followers(int count, bool batched, bool triggers)
        {
            var splines = Splines(triggers);
            var followers = new SplineMover[count];
            var speedScale = Frame / math.max(Time.deltaTime, 1e-6f);
            for (var i = 0; i < count; i++)
            {
                var follower = Create("Follower").AddComponent<SplineMover>();
                follower.Spline = splines[i % SplineCount];
                follower.Speed = (4f + i % 13) * speedScale;
                follower.Wrap = FollowWrap.Loop;
                follower.StartPosition = (i * 0.0173) % 1.0;
                follower.UseTriggers = triggers;
                follower.ForceComponentPath = !batched;
                followers[i] = follower;
            }
            for (var i = 0; i < 3; i++) SplineSystem.Step(UpdateMode.Update);
            Assert.That(followers[0].IsBatched, Is.EqualTo(batched));
            return followers;
        }

        [Test, Performance]
        public void FollowersPerFrame([Values(1000, 10000)] int count, [Values] bool batched, [Values] bool triggers)
        {
            var followers = Followers(count, batched, triggers);
            var ms = BenchmarkSplines.Median(() => SplineSystem.Step(UpdateMode.Update));
            var name = $"tracer-followers-{count}-{(batched ? "batched" : "component")}{(triggers ? "-triggers" : "")}";
            BenchmarkSplines.Report(name, ms, "ms/frame");
            BenchmarkSplines.Report(name + "-each", ms * 1e6 / count, "ns/follower");
            BenchmarkSplines.ReportAlloc(name + "-frame", () => SplineSystem.Step(UpdateMode.Update), 5);
            if (!batched) return;
            var batchMs = BenchmarkSplines.Median(() => TracerBatch.Step(UpdateMode.Update));
            BenchmarkSplines.Report(name + "-batch-step-only", batchMs, "ms/frame");
            var sum = 0.0;
            var readMs = BenchmarkSplines.Median(() =>
            {
                SplineSystem.Step(UpdateMode.Update);
                for (var i = 0; i < followers.Length; i++) sum += followers[i].Result.Percent;
            });
            BenchmarkSplines.Report(name + "-read-all-results", readMs, "ms/frame");
            Assert.That(sum, Is.GreaterThan(0.0));
        }

        static Vector3 Near(SplineContainer spline, int index, int frame)
        {
            var sample = spline.Evaluate((index * 0.0173 + frame * 0.002) % 1.0);
            return sample.Position + sample.Up * (0.5f * math.sin(index + frame * 0.1f));
        }

        [Test, Performance]
        public void ProjectorsPerFrame()
        {
            var splines = Splines(false);
            const int count = 1000;
            var targets = new Transform[count];
            for (var i = 0; i < count; i++)
            {
                var projector = Create("Projector").AddComponent<SplineSnapper>();
                projector.Spline = splines[i % SplineCount];
                targets[i] = Create("Target").transform;
                targets[i].position = Near(splines[i % SplineCount], i, 0);
                projector.Target = targets[i];
                projector.ApplyTarget = Create("Applied").transform;
            }
            SplineSystem.Step(UpdateMode.Update);
            var frame = 0;
            var ms = BenchmarkSplines.Median(() =>
            {
                frame++;
                for (var i = 0; i < count; i++) targets[i].position = Near(splines[i % SplineCount], i, frame);
                SplineSystem.Step(UpdateMode.Update);
            });
            BenchmarkSplines.Report("tracer-projectors-1000", ms, "ms/frame");
            BenchmarkSplines.Report("tracer-projectors-1000-each", ms * 1e6 / count, "ns/projector");
        }
    }
}
