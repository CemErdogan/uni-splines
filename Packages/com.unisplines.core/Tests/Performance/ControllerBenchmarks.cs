using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.PerformanceTesting;
using UnityEngine;

namespace UniSplines.Tests.Performance
{
    public class ControllerBenchmarks
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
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

        SplineContainer CreateSpline(int pointCount, bool closed = false)
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.Closed = closed;
            spline.SetPoints(BenchmarkSplines.Points(pointCount), SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        [Test, Performance]
        public void ParticleJob()
        {
            const int count = 10000;
            const int steps = 20;
            var spline = CreateSpline(32);
            var system = Create("Particles").AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.maxParticles = count;
            main.startLifetime = 100f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
            var particles = system.gameObject.AddComponent<SplineParticles>();
            particles.MotionType = MotionType.FollowForward;
            particles.Spline = spline;
            particles.RebuildImmediate();
            system.Simulate(0.1f, true, true, false);
            Assert.That(system.particleCount, Is.EqualTo(count));
            var withMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < steps; i++) system.Simulate(0.001f, true, false, false);
            });
            particles.enabled = false;
            var withoutMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < steps; i++) system.Simulate(0.001f, true, false, false);
            });
            BenchmarkSplines.Report("particles-10000-simulate-with-controller", withMs * 1000.0 / steps, "us/step");
            BenchmarkSplines.Report("particles-10000-simulate-without-controller", withoutMs * 1000.0 / steps, "us/step");
            BenchmarkSplines.Report("particles-10000-job", (withMs - withoutMs) * 1e6 / (steps * count), "ns/particle");
        }

        [Test, Performance]
        public void ObjectPoses([Values(1000, 10000)] int count)
        {
            var spline = CreateSpline(64, true);
            var prefab = Create("Prefab");
            var objects = Create("Objects").AddComponent<SplineObjects>();
            objects.Prefabs = new[] { prefab };
            objects.Count = count;
            objects.RandomizeOffset = true;
            objects.MaxOffset = new float3(1f, 1f, 0f);
            objects.Spline = spline;
            objects.RebuildImmediate();
            Assert.That(objects.ObjectCount, Is.EqualTo(count));
            var offset = 0.0;
            var computeMs = BenchmarkSplines.Median(() =>
            {
                offset += 0.001;
                objects.EvaluateOffset = offset;
                objects.UpdatePoses();
            });
            var jobMs = BenchmarkSplines.Median(() => objects.ApplyPoses());
            var loopMs = BenchmarkSplines.Median(() =>
            {
                for (var i = 0; i < count; i++)
                {
                    var pose = objects.GetPose(i);
                    var target = objects.GetObject(i);
                    target.SetPositionAndRotation(pose.Position, pose.Rotation);
                    target.localScale = pose.Scale;
                }
            });
            var buildMs = BenchmarkSplines.Median(() =>
            {
                offset += 0.001;
                objects.EvaluateOffset = offset;
                objects.RebuildImmediate();
            });
            BenchmarkSplines.Report($"objects-{count}-compute", computeMs * 1000.0, "us");
            BenchmarkSplines.Report($"objects-{count}-write-transform-job", jobMs * 1000.0, "us");
            BenchmarkSplines.Report($"objects-{count}-write-main-thread-loop", loopMs * 1000.0, "us");
            BenchmarkSplines.Report($"objects-{count}-rebuild-total", buildMs * 1000.0, "us");
        }

        [Test, Performance]
        public void InstanceFill([Values(10000, 100000)] int count, [Values] bool randomScale)
        {
            var spline = CreateSpline(64, true);
            var instances = Create("Instances").AddComponent<SplineInstances>();
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _objects.Add(primitive);
            instances.Mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            instances.Count = count;
            instances.RandomizeScale = randomScale;
            instances.MinScale = new float3(0.5f);
            instances.Spline = spline;
            instances.RebuildImmediate();
            Assert.That(instances.InstanceCount, Is.EqualTo(count));
            var offset = 0.0;
            var ms = BenchmarkSplines.Median(() =>
            {
                offset += 0.001;
                instances.EvaluateOffset = offset;
                instances.RebuildImmediate();
            });
            var distances = new Unity.Collections.NativeArray<double>(count, Unity.Collections.Allocator.Persistent);
            var samples = new Unity.Collections.NativeArray<CurveSample>(count, Unity.Collections.Allocator.Persistent);
            var length = spline.Length;
            for (var i = 0; i < count; i++) distances[i] = length * i / count;
            var evaluateMs = BenchmarkSplines.Median(() => spline.EvaluateAtDistance(distances, samples));
            distances.Dispose();
            samples.Dispose();
            var name = randomScale ? $"instances-{count}" : $"instances-{count}-default";
            BenchmarkSplines.Report($"{name}-batch-evaluate-at-distance-only", evaluateMs * 1e6 / count, "ns/sample");
            BenchmarkSplines.Report($"{name}-fill", ms * 1000.0, "us");
            BenchmarkSplines.Report($"{name}-fill-per-instance", ms * 1e6 / count, "ns/instance");
        }

        [Test, Performance]
        public void MorphBlend([Values(100, 1000)] int count)
        {
            var spline = CreateSpline(count, true);
            var morph = spline.gameObject.AddComponent<SplineBlend>();
            morph.AddChannel("Base");
            var points = BenchmarkSplines.Points(count);
            for (var i = 0; i < count; i++) points[i].Position.y += 2f;
            spline.SetPoints(points, SplineSpace.Local);
            morph.AddChannel("Raised");
            morph.SetInterpolation(1, MorphInterpolation.Spherical);
            var toggle = 0;
            var blendMs = BenchmarkSplines.Median(() =>
            {
                toggle++;
                morph.SetWeight(1, (toggle % 10) * 0.1f);
                morph.Apply();
            });
            var totalMs = BenchmarkSplines.Median(() =>
            {
                toggle++;
                morph.SetWeight(1, (toggle % 10) * 0.1f);
                morph.Apply();
                spline.RebuildImmediate();
            });
            BenchmarkSplines.Report($"morph-{count}-blend-and-set-points", blendMs * 1000.0, "us");
            BenchmarkSplines.Report($"morph-{count}-blend-including-rebuild", totalMs * 1000.0, "us");
        }
    }
}
