using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public class SplineQueryTests : EntitiesTestBase
    {
        [Test]
        public void ExampleJobQueriesSpline()
        {
            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(World, typeof(NearestOnSplineSystem));
            var container = CreateContainer(RandomPoints(53, 7), SplineType.CatmullRom, false);
            var spline = CreateBakedSpline(container);
            var random = new Random(59);
            var entities = new Entity[64];
            var positions = new float3[entities.Length];
            for (var i = 0; i < entities.Length; i++)
            {
                positions[i] = random.NextFloat3(new float3(-5f, -5f, -5f), new float3(30f, 5f, 5f));
                entities[i] = Manager.CreateEntity(typeof(NearestOnSpline), typeof(LocalTransform));
                Manager.SetComponentData(entities[i], LocalTransform.FromPosition(positions[i]));
                Manager.SetComponentData(entities[i], new NearestOnSpline { Spline = spline, LookAhead = 2f });
            }
            Step();
            var native = SplineOf(spline);
            for (var i = 0; i < entities.Length; i++)
            {
                var result = Manager.GetComponentData<NearestOnSpline>(entities[i]);
                var percent = native.Project(positions[i]);
                var nearest = math.distance(positions[i], native.EvaluatePosition(percent));
                Assert.That(math.distance(positions[i], native.EvaluatePosition(result.Percent)), Is.EqualTo(nearest).Within(1e-4f));
                Assert.That(math.distance(result.Target, native.EvaluatePosition(native.Travel(result.Percent, 2f))), Is.LessThan(1e-4f));
            }
        }

        [Test]
        public void HelpersReturnDefaultsWithoutSpline()
        {
            var empty = default(SplineRef);
            Assert.That(empty.IsCreated, Is.False);
            Assert.That(empty.Length, Is.EqualTo(0f));
            Assert.That(empty.EvaluatePosition(0.5), Is.EqualTo(float3.zero));
            Assert.That(empty.Travel(0.25, 3f), Is.EqualTo(0.25));
            Assert.That(empty.Project(new float3(1f, 2f, 3f)), Is.EqualTo(0.0));
        }

        [Test]
        public void HelpersMatchNativeSpline()
        {
            var container = CreateContainer(RandomPoints(61, 6), SplineType.Bezier, false);
            var native = container.Native;
            var handle = new SplineRef { Spline = native };
            Assert.That(handle.Length, Is.EqualTo(native.Length));
            var position = new float3(7f, 1f, 2f);
            handle.Project(position, out var sample);
            Assert.That(sample.Percent, Is.EqualTo(native.Project(position)).Within(1e-9));
            var atDistance = handle.EvaluateAtDistance(5.0);
            Assert.That(math.distance(atDistance.Position, native.EvaluatePosition(native.GetPercent(5.0))), Is.LessThan(1e-4f));
            Assert.That(handle.GetDistance(handle.GetPercent(5.0)), Is.EqualTo(5.0).Within(1e-4));
            Assert.That(math.distance(handle.Evaluate(0.4).Position, native.EvaluatePosition(0.4)), Is.EqualTo(0f));
            handle.ProjectNear(position, sample.Percent, out var near);
            Assert.That(math.distance(near.Position, sample.Position), Is.LessThan(1e-4f));
            Assert.That(handle.Travel(0.1, 3f), Is.EqualTo(native.Travel(0.1, 3f)));
        }

        [Test]
        public void HelpersDoNotAllocate()
        {
            var container = CreateContainer(RandomPoints(73, 6), SplineType.CatmullRom, false);
            _handle = new SplineRef { Spline = container.Native };
            TestDelegate queries = RunQueries;
            RunQueries();
            NoAllocation.Assert(queries);
        }

        SplineRef _handle;
        double _sink;

        void RunQueries()
        {
            var position = new float3(5f, 1f, 0f);
            _handle.Project(position, out var sample);
            _handle.ProjectNear(position, 0.4, out var near);
            _sink = _handle.Length + _handle.Evaluate(0.3).Size + _handle.EvaluatePosition(0.2).x + _handle.EvaluateAtDistance(4.0).Size
                + _handle.GetDistance(0.5) + _handle.GetPercent(3.0) + _handle.Travel(0.1, 2f) + _handle.Project(position)
                + sample.Size + near.Size;
        }
    }
}
