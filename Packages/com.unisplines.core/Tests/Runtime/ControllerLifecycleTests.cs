using System.Collections;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class ControllerLifecycleTests
    {
        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        static void Toggle(Behaviour behaviour)
        {
            behaviour.enabled = false;
            behaviour.enabled = true;
            SplineSystem.Step(UpdateMode.Update);
        }

        [Test]
        public void InstancesComeBackAfterReEnable()
        {
            var instances = _scene.Create("Instances").AddComponent<SplineInstances>();
            instances.Count = 6;
            instances.Spline = _scene.Line(10f);
            instances.RebuildImmediate();
            Assert.That(instances.InstanceCount, Is.EqualTo(6));
            Toggle(instances);
            Assert.That(instances.InstanceCount, Is.EqualTo(6));
        }

        [Test]
        public void ObjectsComeBackAfterReEnable()
        {
            var objects = _scene.Create("Objects").AddComponent<SplineObjects>();
            objects.Prefabs = new[] { _scene.Create("Prefab") };
            objects.Count = 4;
            objects.Spline = _scene.Line(10f);
            objects.RebuildImmediate();
            Assert.That(objects.ObjectCount, Is.EqualTo(4));
            Toggle(objects);
            Assert.That(objects.ObjectCount, Is.EqualTo(4));
        }

        [Test]
        public void EachEnableBuildsOnce([Values] bool buildOnEnable)
        {
            var spline = _scene.Wave(5);
            var rule = _scene.Track(ScriptableObject.CreateInstance<ControllerTestRule>());
            var objects = _scene.Create("Objects").AddComponent<SplineObjects>();
            objects.Prefabs = new[] { _scene.Create("Prefab") };
            objects.Count = 4;
            objects.RotationRule = rule;
            var particles = _scene.Create("Particles").AddComponent<ParticleSystem>().gameObject.AddComponent<SplineParticles>();
            var users = new SplineConsumer[]
            {
                objects,
                _scene.Create("Chain").AddComponent<SplineBoxColliders>(),
                _scene.Create("Edge").AddComponent<SplineEdgeCollider2D>(),
                _scene.Create("Polygon").AddComponent<SplinePolygonCollider2D>(),
                particles,
                _scene.Create("Length").AddComponent<SplineLength>()
            };
            for (var i = 0; i < users.Length; i++)
            {
                users[i].Spline = spline;
                users[i].BuildOnEnable = buildOnEnable;
                users[i].RebuildImmediate();
            }
            SplineSystem.Step(UpdateMode.Update);
            var calls = rule.Calls;
            for (var i = 0; i < users.Length; i++)
            {
                users[i].enabled = false;
                users[i].enabled = true;
                Assert.That(users[i].IsDirty, Is.EqualTo(!buildOnEnable), users[i].GetType().Name);
            }
            SplineSystem.Step(UpdateMode.Update);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(rule.Calls - calls, Is.EqualTo(4));
            Assert.That(objects.ObjectCount, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator ColliderChainsComeBackAfterReEnable([Values] bool capsules)
        {
            var holder = _scene.Create("Chain");
            var chain = capsules ? (SplineConsumer)holder.AddComponent<SplineCapsuleColliders>() : holder.AddComponent<SplineBoxColliders>();
            chain.Spline = _scene.Wave(5);
            chain.RebuildImmediate();
            var expected = ColliderCount(chain);
            Assert.That(expected, Is.GreaterThan(0));
            Toggle(chain);
            Assert.That(ColliderCount(chain), Is.EqualTo(expected));
            yield return null;
            var active = 0;
            for (var i = 0; i < holder.transform.childCount; i++)
            {
                if (holder.transform.GetChild(i).gameObject.activeSelf) active++;
            }
            Assert.That(active, Is.EqualTo(expected));
        }

        static int ColliderCount(SplineConsumer chain)
        {
            return chain is SplineBoxColliders boxes ? boxes.ColliderCount : ((SplineCapsuleColliders)chain).ColliderCount;
        }

        [UnityTest]
        public IEnumerator Colliders2DApplyAThrottledEditAfterReEnable()
        {
            var spline = _scene.Wave(5);
            var edge = _scene.Create("Edge").AddComponent<SplineEdgeCollider2D>();
            edge.UpdateInterval = 0.2f;
            edge.Spline = spline;
            edge.RebuildImmediate();
            var polygon = _scene.Create("Polygon").AddComponent<SplinePolygonCollider2D>();
            polygon.UpdateInterval = 0.2f;
            polygon.Spline = spline;
            polygon.RebuildImmediate();
            spline.SetPointPosition(4, new float3(20f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(MaxX(edge.Collider.points), Is.LessThan(10f));
            Toggle(edge);
            Toggle(polygon);
            yield return new WaitForSeconds(0.3f);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(MaxX(edge.Collider.points), Is.EqualTo(20f).Within(1e-2f));
            Assert.That(MaxX(polygon.Collider.GetPath(0)), Is.GreaterThan(19.4f));
        }

        static float MaxX(Vector2[] points)
        {
            var max = float.MinValue;
            for (var i = 0; i < points.Length; i++) max = math.max(max, points[i].x);
            return max;
        }

        [Test]
        public void ParticlesFollowThePathAfterReEnable()
        {
            var spline = _scene.Wave(6);
            spline.SampleRate = 40;
            spline.RebuildImmediate();
            var system = _scene.Create("Particles").AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = 7;
            var main = system.main;
            main.playOnAwake = false;
            main.startLifetime = 2f;
            main.startSpeed = 1f;
            main.maxParticles = 100;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.rateOverTime = 40f;
            var shape = system.shape;
            shape.enabled = false;
            system.transform.position = new Vector3(0f, 10f, 0f);
            var particles = system.gameObject.AddComponent<SplineParticles>();
            particles.MotionType = MotionType.FollowForward;
            particles.Spline = spline;
            particles.RebuildImmediate();
            Toggle(particles);
            system.Simulate(1f, true, true, false);
            var buffer = new ParticleSystem.Particle[system.particleCount];
            system.GetParticles(buffer);
            Assert.That(buffer.Length, Is.GreaterThan(10));
            for (var i = 0; i < buffer.Length; i++)
            {
                var position = (float3)buffer[i].position;
                Assert.That(math.distance(spline.Project(position).Position, position), Is.LessThan(0.02f));
            }
        }
    }
}
