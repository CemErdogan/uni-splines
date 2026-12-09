using System.Diagnostics;
using NUnit.Framework;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace UniSplines.Tests
{
    public class FollowerBenchmarks : EntitiesTestBase
    {
        [TestCase(10000)]
        [TestCase(100000)]
        public void BenchmarkFollowerWorldUpdate(int count)
        {
            var splines = new Entity[10];
            for (var i = 0; i < splines.Length; i++) splines[i] = CreateBakedSpline(CreateContainer(RandomPoints((uint)(71 + i), 12), SplineType.CatmullRom, i % 2 == 1));
            var archetype = Manager.CreateArchetype(typeof(SplineFollow), typeof(LocalTransform));
            using var entities = Manager.CreateEntity(archetype, count, Allocator.Temp);
            for (var i = 0; i < count; i++)
            {
                Manager.SetComponentData(entities[i], new SplineFollow { Spline = splines[i % splines.Length], Speed = 1f + (i % 50) * 0.5f, Wrap = (FollowWrap)(i % 3), Direction = 1, ClipTo = 1.0, Distance = i % 37 });
                Manager.SetComponentData(entities[i], LocalTransform.Identity);
            }
            for (var i = 0; i < 3; i++) UpdateAndComplete();
            var times = new double[15];
            for (var i = 0; i < times.Length; i++)
            {
                var start = Stopwatch.GetTimestamp();
                UpdateAndComplete();
                times[i] = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            }
            System.Array.Sort(times);
            UnityEngine.Debug.Log($"[perf] entities_followers_{count}_world_update {times[times.Length / 2]:F3} ms");
            Assert.That(Manager.GetComponentData<SplineFollow>(entities[0]).Distance, Is.GreaterThan(0.0));
        }

        void UpdateAndComplete()
        {
            Step();
            Manager.CompleteAllTrackedJobs();
        }
    }
}
