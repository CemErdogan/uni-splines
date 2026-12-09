using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class ControllerParticlesTests
    {
        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        ParticleSystem CreateSystem(int max, float rate, float speed, ParticleSystemSimulationSpace space)
        {
            var system = _scene.Create("Particles").AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = 7;
            var main = system.main;
            main.playOnAwake = false;
            main.startLifetime = 2f;
            main.startSpeed = speed;
            main.maxParticles = max;
            main.simulationSpace = space;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.rateOverTime = rate;
            var shape = system.shape;
            shape.enabled = false;
            system.transform.SetPositionAndRotation(new Vector3(3f, 1f, -2f), Quaternion.Euler(10f, 40f, 20f));
            return system;
        }

        SplineParticles Attach(ParticleSystem system, SplineContainer spline, EmitPoint emit, MotionType motion)
        {
            var particles = system.gameObject.AddComponent<SplineParticles>();
            particles.EmitPoint = emit;
            particles.MotionType = motion;
            particles.Spline = spline;
            particles.RebuildImmediate();
            return particles;
        }

        SplineContainer FineWave()
        {
            var spline = _scene.Wave(6);
            spline.SampleRate = 40;
            spline.RebuildImmediate();
            return spline;
        }

        static float3 WorldPosition(ParticleSystem system, in ParticleSystem.Particle particle)
        {
            return system.main.simulationSpace == ParticleSystemSimulationSpace.Local ? system.transform.TransformPoint(particle.position) : particle.position;
        }

        static float3 WorldVelocity(ParticleSystem system, in ParticleSystem.Particle particle)
        {
            return system.main.simulationSpace == ParticleSystemSimulationSpace.Local ? system.transform.TransformDirection(particle.velocity) : particle.velocity;
        }

        static ParticleSystem.Particle[] Read(ParticleSystem system)
        {
            var particles = new ParticleSystem.Particle[system.particleCount];
            system.GetParticles(particles);
            return particles;
        }

        [Test]
        public void FollowModesKeepParticlesOnTheSplineAndMoveTheRightWay([Values(MotionType.FollowForward, MotionType.FollowBackward)] MotionType motion, [Values(ParticleSystemSimulationSpace.Local, ParticleSystemSimulationSpace.World)] ParticleSystemSimulationSpace space)
        {
            var spline = FineWave();
            var system = CreateSystem(200, 40f, 1f, space);
            var controller = Attach(system, spline, EmitPoint.Random, motion);
            system.Simulate(1f, true, true, false);
            var first = Read(system);
            Assert.That(first.Length, Is.GreaterThan(20));
            Assert.That(controller.ScheduleCount, Is.GreaterThan(0));
            var percents = new Dictionary<uint, double>();
            for (var i = 0; i < first.Length; i++)
            {
                var position = WorldPosition(system, first[i]);
                var nearest = spline.Project(position);
                Assert.That(math.distance(nearest.Position, position), Is.LessThan(0.02f));
                percents[first[i].randomSeed] = nearest.Percent;
            }
            system.Simulate(0.2f, true, false, false);
            var second = Read(system);
            var compared = 0;
            for (var i = 0; i < second.Length; i++)
            {
                var position = WorldPosition(system, second[i]);
                var nearest = spline.Project(position);
                Assert.That(math.distance(nearest.Position, position), Is.LessThan(0.02f));
                if (!percents.TryGetValue(second[i].randomSeed, out var before)) continue;
                compared++;
                var moved = nearest.Percent - before;
                if (motion == MotionType.FollowForward) Assert.That(moved, Is.GreaterThan(0.0));
                else Assert.That(moved, Is.LessThan(0.0));
                var direction = math.normalizesafe(WorldVelocity(system, second[i]));
                var forward = motion == MotionType.FollowForward ? nearest.Forward : -nearest.Forward;
                Assert.That(math.dot(direction, forward), Is.GreaterThan(0.95f));
            }
            Assert.That(compared, Is.GreaterThan(10));
        }

        [Test]
        public void EmitPointsPlaceNewParticles([Values] EmitPoint emit)
        {
            var spline = FineWave();
            var ordered = emit == EmitPoint.Ordered;
            var system = CreateSystem(ordered ? 10 : 100, ordered ? 0f : 50f, 0f, ParticleSystemSimulationSpace.Local);
            if (ordered)
            {
                var emission = system.emission;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
            }
            Attach(system, spline, emit, MotionType.UseParticleSystem);
            system.Simulate(1f, true, true, false);
            var particles = Read(system);
            Assert.That(particles.Length, Is.GreaterThanOrEqualTo(10));
            var length = spline.Length;
            var minimum = 1.0;
            var maximum = 0.0;
            for (var i = 0; i < particles.Length; i++)
            {
                var position = WorldPosition(system, particles[i]);
                var nearest = spline.Project(position);
                Assert.That(math.distance(nearest.Position, position), Is.LessThan(0.02f));
                var along = spline.GetDistance(nearest.Percent) / length;
                minimum = math.min(minimum, along);
                maximum = math.max(maximum, along);
                if (emit == EmitPoint.Beginning) Assert.That(along, Is.LessThan(1e-3));
                if (emit == EmitPoint.Ending) Assert.That(along, Is.GreaterThan(1.0 - 1e-3));
                if (ordered) Assert.That(along, Is.EqualTo(i / 9.0).Within(2e-3));
            }
            if (emit == EmitPoint.Random)
            {
                Assert.That(minimum, Is.LessThan(0.15));
                Assert.That(maximum, Is.GreaterThan(0.85));
            }
        }

        [Test]
        public void ByNormalSetsVelocityAlongTheSampleUp([Values(ParticleSystemSimulationSpace.Local, ParticleSystemSimulationSpace.World)] ParticleSystemSimulationSpace space, [Values(MotionType.ByNormal, MotionType.ByNormalRandomized)] MotionType motion)
        {
            var spline = _scene.Line(10f);
            var system = CreateSystem(100, 50f, 2f, space);
            Attach(system, spline, EmitPoint.Random, motion);
            system.Simulate(0.5f, true, true, false);
            var particles = Read(system);
            Assert.That(particles.Length, Is.GreaterThan(10));
            var distinct = false;
            var firstDirection = math.normalizesafe(WorldVelocity(system, particles[0]));
            for (var i = 0; i < particles.Length; i++)
            {
                var velocity = WorldVelocity(system, particles[i]);
                Assert.That(math.length(velocity), Is.EqualTo(2f).Within(1e-3f));
                Assert.That(math.abs(velocity.x), Is.LessThan(1e-3f));
                if (motion == MotionType.ByNormal) ControllerTestScene.AssertClose(new float3(0f, 2f, 0f), velocity);
                if (math.dot(math.normalizesafe(velocity), firstDirection) < 0.9f) distinct = true;
            }
            Assert.That(distinct, Is.EqualTo(motion == MotionType.ByNormalRandomized));
        }

        [Test]
        public void SampleSizeAndColourMultiplyNewParticles()
        {
            var spline = _scene.Line(10f);
            spline.SetPointSize(1, 3f);
            spline.SetPointColor(1, new Color(1f, 0f, 0f, 1f));
            spline.RebuildImmediate();
            var system = CreateSystem(50, 0f, 0f, ParticleSystemSimulationSpace.World);
            var emission = system.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var controller = Attach(system, spline, EmitPoint.Ending, MotionType.UseParticleSystem);
            controller.ApplySampleSize = true;
            controller.ApplySampleColor = true;
            system.Simulate(0.1f, true, true, false);
            system.Simulate(0.1f, true, false, false);
            var particles = Read(system);
            Assert.That(particles.Length, Is.EqualTo(1));
            Assert.That(particles[0].startSize, Is.EqualTo(3f).Within(1e-3f));
            var color = particles[0].startColor;
            Assert.That(color.r, Is.EqualTo(255));
            Assert.That(color.g, Is.EqualTo(0));
        }

        [Test]
        public void ThreeDimensionalStartSizeIsScaledOnEveryAxis()
        {
            var spline = _scene.Line(10f);
            spline.SetPointSize(1, 2f);
            spline.RebuildImmediate();
            var system = CreateSystem(10, 0f, 0f, ParticleSystemSimulationSpace.World);
            var main = system.main;
            main.startSize3D = true;
            main.startSizeX = 1f;
            main.startSizeY = 2f;
            main.startSizeZ = 3f;
            var emission = system.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var controller = Attach(system, spline, EmitPoint.Ending, MotionType.UseParticleSystem);
            controller.ApplySampleSize = true;
            system.Simulate(0.1f, true, true, false);
            var particles = Read(system);
            Assert.That(particles.Length, Is.EqualTo(1));
            ControllerTestScene.AssertClose(new float3(2f, 4f, 6f), particles[0].startSize3D);
        }

        static Matrix4x4 LocalSpaceRenderMatrix(ParticleSystem system)
        {
            var transform = system.transform;
            var scaling = system.main.scalingMode;
            if (scaling == ParticleSystemScalingMode.Hierarchy) return transform.localToWorldMatrix;
            return Matrix4x4.TRS(transform.position, transform.rotation, scaling == ParticleSystemScalingMode.Local ? transform.localScale : Vector3.one);
        }

        ParticleSystem CreateScaledLocalSystem(int max, float rate, float speed, ParticleSystemScalingMode scaling)
        {
            var system = CreateSystem(max, rate, speed, ParticleSystemSimulationSpace.Local);
            var main = system.main;
            main.scalingMode = scaling;
            var parent = _scene.Create("Parent").transform;
            parent.SetPositionAndRotation(new Vector3(-1f, 2f, 0.5f), Quaternion.Euler(0f, 25f, 0f));
            parent.localScale = Vector3.one * 2f;
            system.transform.SetParent(parent, true);
            system.transform.localScale = Vector3.one * 0.75f;
            return system;
        }

        [Test]
        public void LocalSpaceRenderMatrixMatchesTheRenderer([Values] ParticleSystemScalingMode scaling)
        {
            var system = CreateScaledLocalSystem(10, 0f, 0f, scaling);
            var main = system.main;
            main.startSize = 0.01f;
            var local = new Vector3(3f, 1f, 2f);
            system.Simulate(0.01f, true, true, false);
            system.Emit(new ParticleSystem.EmitParams { position = local, applyShapeToPosition = false }, 1);
            system.Simulate(0.01f, true, false, false);
            system.Simulate(0.01f, true, false, false);
            ControllerTestScene.AssertClose(LocalSpaceRenderMatrix(system).MultiplyPoint3x4(local), system.GetComponent<ParticleSystemRenderer>().bounds.center, 0.02f);
        }

        [Test]
        public void LocalSpaceUnderAScaledParentFollowsTheScalingMode([Values] ParticleSystemScalingMode scaling)
        {
            var spline = FineWave();
            var system = CreateScaledLocalSystem(100, 40f, 1f, scaling);
            Attach(system, spline, EmitPoint.Random, MotionType.FollowForward);
            system.Simulate(1f, true, true, false);
            var particles = Read(system);
            Assert.That(particles.Length, Is.GreaterThan(10));
            var renderMatrix = LocalSpaceRenderMatrix(system);
            for (var i = 0; i < particles.Length; i++)
            {
                var position = (float3)renderMatrix.MultiplyPoint3x4(particles[i].position);
                Assert.That(math.distance(spline.Project(position).Position, position), Is.LessThan(0.02f), $"particle {i}");
            }
        }

        [UnityTest]
        public IEnumerator PlayingSystemFollowsAnEditedSpline()
        {
            var spline = FineWave();
            var system = CreateSystem(300, 100f, 1f, ParticleSystemSimulationSpace.World);
            var controller = Attach(system, spline, EmitPoint.Random, MotionType.FollowForward);
            system.Simulate(0.2f, true, true, false);
            system.Play();
            var scheduled = controller.ScheduleCount;
            for (var frame = 0; frame < 10; frame++)
            {
                spline.SetPointPosition(3, new float3(6f, frame * 0.3f, 1f));
                yield return null;
            }
            yield return null;
            Assert.That(controller.ScheduleCount - scheduled, Is.GreaterThan(5));
            var particles = Read(system);
            Assert.That(particles.Length, Is.GreaterThan(5));
            for (var i = 0; i < particles.Length; i++)
            {
                var position = (float3)particles[i].position;
                Assert.That(math.distance(spline.Project(position).Position, position), Is.LessThan(0.05f));
            }
        }

        [UnityTest]
        public IEnumerator FiveThousandParticlesDoNotAllocate()
        {
            var spline = _scene.Wave(12, true);
            var system = CreateSystem(5000, 5000f, 1f, ParticleSystemSimulationSpace.World);
            var controller = Attach(system, spline, EmitPoint.Random, MotionType.FollowForward);
            system.Simulate(1.5f, true, true, false);
            Assert.That(system.particleCount, Is.EqualTo(5000));
            ControllerTestScene.AssertNoAllocation(() => system.Simulate(0.016f, true, false, false));
            var probe = _scene.Create("Probe").AddComponent<PhaseProbe>();
            var window = new FrameAllocationWindow();
            var schedules = controller.ScheduleCount;
            probe.OnUpdate = () =>
            {
                window.Begin();
                system.Simulate(0.016f, true, false, false);
                SplineSystem.Step(UpdateMode.Update);
                window.End();
            };
            yield return window.Measure();
            probe.OnUpdate = null;
            Debug.Log($"[perf] playmode-particles-5000-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(controller.ScheduleCount - schedules, Is.GreaterThanOrEqualTo(window.MeasuredFrames));
            window.AssertNoAllocation();
        }
    }
}
