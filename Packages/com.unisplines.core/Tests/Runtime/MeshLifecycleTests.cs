using System.Collections;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class MeshLifecycleTests : MeshFixture
    {
        [UnityTest]
        public IEnumerator RebuildsOncePerChangeAndNeverWhenIdle()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(6));
            var tube = CreateGenerator<SplineTube>(spline);
            yield return null;
            yield return null;
            var builds = tube.GenerateCount;
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(tube.GenerateCount, Is.EqualTo(builds));
            spline.SetPointPosition(2, new float3(4f, 3f, 0f), SplineSpace.Local);
            yield return null;
            Assert.That(tube.GenerateCount, Is.EqualTo(builds + 1));
            yield return null;
            Assert.That(tube.GenerateCount, Is.EqualTo(builds + 1));
            tube.SetClipRange(0.1, 0.9);
            yield return null;
            Assert.That(tube.GenerateCount, Is.EqualTo(builds + 2));
            tube.Sides = 5;
            tube.Size = 2f;
            yield return null;
            Assert.That(tube.GenerateCount, Is.EqualTo(builds + 3));
            tube.Sides = 5;
            yield return null;
            Assert.That(tube.GenerateCount, Is.EqualTo(builds + 3));
        }

        [Test]
        public void MultithreadedAndSingleThreadedBuffersAreIdentical([Values(0, 1, 2)] int kind)
        {
            var points = new ControlPoint[60];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i, math.sin(i * 0.4f), math.cos(i * 0.25f)));
            var spline = CreateSpline(points, SplineType.CatmullRom, 10);
            SplineMeshGenerator generator = kind == 0 ? CreateGenerator<SplineTube>(spline) : kind == 1 ? CreateGenerator<SplinePathMesh>(spline) : CreateGenerator<SplineLine>(spline);
            if (generator is SplineTube tube) tube.CapMode = TubeCapMode.Round;
            if (generator is SplinePathMesh path) path.Slices = 3;
            generator.NormalMethod = NormalMethod.Recalculate;
            generator.Multithreaded = false;
            generator.RebuildImmediate();
            var single = generator.Vertices.ToArray();
            var singleIndices = generator.Mesh.GetIndices(0);
            generator.Multithreaded = true;
            generator.RebuildImmediate();
            var parallel = generator.Vertices.ToArray();
            var parallelIndices = generator.Mesh.GetIndices(0);
            Assert.That(parallel.Length, Is.EqualTo(single.Length));
            Assert.That(parallelIndices, Is.EqualTo(singleIndices));
            for (var i = 0; i < single.Length; i++)
            {
                Assert.That(math.all(parallel[i].Position == single[i].Position) && math.all(parallel[i].Normal == single[i].Normal) && math.all(parallel[i].Tangent == single[i].Tangent) && parallel[i].Color == single[i].Color && math.all(parallel[i].Uv == single[i].Uv), Is.True, $"vertex {i}");
            }
        }

        [Test]
        public void ColorAndSampleColorMultiplyIntoVertexColors()
        {
            var points = MeshTestUtility.Wave(4);
            for (var i = 0; i < points.Length; i++) points[i].Color = new Color(1f, 0.5f, 0.25f, 1f);
            var tube = CreateGenerator<SplineTube>(CreateSpline(points));
            tube.Color = new Color(0.5f, 1f, 1f, 0.5f);
            tube.RebuildImmediate();
            var colors = tube.Mesh.colors32;
            for (var i = 0; i < colors.Length; i++)
            {
                Assert.That(colors[i].r, Is.EqualTo(128).Within(1));
                Assert.That(colors[i].g, Is.EqualTo(128).Within(1));
                Assert.That(colors[i].b, Is.EqualTo(64).Within(1));
                Assert.That(colors[i].a, Is.EqualTo(128).Within(1));
            }
        }

        [UnityTest]
        public IEnumerator BoundsFollowAMovedSpline()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            var tube = CreateGenerator<SplineTube>(spline);
            yield return null;
            spline.transform.position = new Vector3(0f, 50f, 0f);
            yield return null;
            yield return null;
            var bounds = tube.GetComponent<MeshRenderer>().bounds;
            Assert.That(bounds.center.y, Is.GreaterThan(45f));
            var vertices = tube.Mesh.vertices;
            for (var i = 0; i < vertices.Length; i++) Assert.That(tube.Mesh.bounds.Contains(vertices[i]) || Vector3.Distance(tube.Mesh.bounds.ClosestPoint(vertices[i]), vertices[i]) < 1e-3f, Is.True);
        }

        [Test]
        public void GeneratorTransformIsHonoured()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            var tube = CreateGenerator<SplineTube>(spline);
            tube.transform.position = new Vector3(3f, -2f, 7f);
            tube.transform.rotation = Quaternion.Euler(10f, 40f, -20f);
            tube.RebuildImmediate();
            var vertices = tube.Mesh.vertices;
            var normals = tube.Mesh.normals;
            tube.GetSample(2, out var sample);
            var columns = tube.Sides + 1;
            for (var j = 0; j < columns; j++)
            {
                float3 world = tube.transform.TransformPoint(vertices[2 * columns + j]);
                Assert.That(math.distance(world, sample.Position), Is.EqualTo(sample.Size * 0.5f).Within(1e-3f));
                float3 normal = tube.transform.TransformDirection(normals[2 * columns + j]);
                Assert.That(math.distance(normal, math.normalize(world - sample.Position)), Is.LessThan(1e-3f));
            }
        }

        [UnityTest]
        public IEnumerator ColliderUpdatesRespectTheIntervalAndSkipUnchangedMeshes()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            var tube = CreateObject("Tube").AddComponent<SplineTube>();
            var collider = tube.gameObject.AddComponent<MeshCollider>();
            tube.ColliderUpdateInterval = 0.2f;
            tube.Spline = spline;
            tube.RebuildImmediate();
            Assert.That(tube.ColliderUpdateCount, Is.EqualTo(1));
            Assert.That(collider.sharedMesh, Is.SameAs(tube.Mesh));
            for (var i = 0; i < 10; i++) yield return null;
            Assert.That(tube.ColliderUpdateCount, Is.EqualTo(1));
            var start = Time.realtimeSinceStartupAsDouble;
            var frames = 0;
            while (Time.realtimeSinceStartupAsDouble - start < 0.7 && frames < 2000)
            {
                spline.SetPointPosition(2, new float3(4f, 10f + frames % 3, 0f), SplineSpace.Local);
                frames++;
                yield return null;
            }
            var elapsed = Time.realtimeSinceStartupAsDouble - start;
            var updates = tube.ColliderUpdateCount - 1;
            Assert.That(updates, Is.GreaterThanOrEqualTo(1));
            Assert.That(updates, Is.LessThanOrEqualTo((int)(elapsed / 0.2) + 1));
            Assert.That(frames, Is.GreaterThan(updates));
            spline.transform.position = new Vector3(0f, 100f, 0f);
            var waited = 0;
            while (waited < 2000 && Time.realtimeSinceStartupAsDouble - start < elapsed + 0.5)
            {
                waited++;
                yield return null;
            }
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(4f, 200f, 0f), Vector3.down, out var hit, 500f), Is.True);
            Assert.That(hit.point.y, Is.GreaterThan(90f));
            var settled = tube.ColliderUpdateCount;
            for (var i = 0; i < 10; i++) yield return null;
            Assert.That(tube.ColliderUpdateCount, Is.EqualTo(settled));
        }

        [UnityTest]
        public IEnumerator DisableAndDestroyReleaseTheMeshAndBuffers()
        {
            var live = SplineMeshGenerator.LiveBufferCount;
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            var tube = CreateGenerator<SplineTube>(spline);
            var line = CreateGenerator<SplineLine>(spline);
            var path = CreateGenerator<SplinePathMesh>(spline);
            Assert.That(SplineMeshGenerator.LiveBufferCount, Is.EqualTo(live + 3));
            var mesh = tube.Mesh;
            tube.enabled = false;
            yield return null;
            Assert.That(mesh == null, Is.True);
            Assert.That(tube.HasBuffers, Is.False);
            Assert.That(tube.GetComponent<MeshFilter>().sharedMesh, Is.Null);
            tube.enabled = true;
            yield return null;
            Assert.That(tube.Mesh, Is.Not.Null);
            Assert.That(tube.VertexCount, Is.GreaterThan(0));
            var lineMesh = line.Mesh;
            Object.DestroyImmediate(line);
            Object.DestroyImmediate(path.gameObject);
            yield return null;
            Assert.That(lineMesh == null, Is.True);
            Assert.That(SplineMeshGenerator.LiveBufferCount, Is.EqualTo(live + 1));
            Object.DestroyImmediate(tube.gameObject);
            Assert.That(SplineMeshGenerator.LiveBufferCount, Is.EqualTo(live));
        }

        [UnityTest]
        public IEnumerator SixtyFramesOfTwentyRebuildingGeneratorsDoNotAllocate()
        {
            var splines = new SplineContainer[4];
            for (var i = 0; i < splines.Length; i++) splines[i] = CreateSpline(MeshTestUtility.Wave(12));
            var generators = new SplineMeshGenerator[20];
            for (var i = 0; i < generators.Length; i++)
            {
                var spline = splines[i % splines.Length];
                generators[i] = (i % 3) switch
                {
                    0 => CreateGenerator<SplineTube>(spline),
                    1 => CreateGenerator<SplinePathMesh>(spline),
                    _ => CreateGenerator<SplineLine>(spline)
                };
                generators[i].Multithreaded = i % 2 == 0;
                generators[i].NormalMethod = i % 4 == 1 ? NormalMethod.Recalculate : NormalMethod.SplineNormals;
                generators[i].DoubleSided = i % 5 == 0;
                if (generators[i] is SplineTube tube) tube.CapMode = (TubeCapMode)(i % 3);
            }
            var colliderTube = CreateObject("Collider").AddComponent<SplineTube>();
            colliderTube.gameObject.AddComponent<MeshCollider>();
            colliderTube.ColliderUpdateInterval = 0f;
            colliderTube.Spline = splines[1];
            var probe = CreateObject("Probe").AddComponent<PhaseProbe>();
            var frame = 0;
            var buildsBefore = 0;
            var allocateOnce = false;
            var sanity = 0;
            object garbage = null;
            var window = new FrameAllocationWindow();
            probe.OnUpdate = () =>
            {
                frame++;
                window.Begin();
                if (allocateOnce) garbage = new object[16];
                for (var k = 0; k < splines.Length; k++) splines[k].SetPointPosition(frame % 12, new float3((frame % 12) * 2f, 1f + frame * 0.01f, k), SplineSpace.Local);
                generators[frame % generators.Length].SetClipRange(0.0, 0.5 + (frame % 5) * 0.1);
                SplineSystem.Step(UpdateMode.Update);
                var blocks = window.End();
                if (allocateOnce)
                {
                    allocateOnce = false;
                    sanity = blocks;
                }
            };
            for (var i = 0; i < 30; i++) yield return null;
            allocateOnce = true;
            yield return null;
            Assert.That(sanity, Is.GreaterThan(0));
            Assert.That(garbage, Is.Not.Null);
            for (var i = 0; i < generators.Length; i++) buildsBefore += generators[i].GenerateCount;
            yield return window.Measure();
            probe.OnUpdate = null;
            var builds = -buildsBefore;
            for (var i = 0; i < generators.Length; i++) builds += generators[i].GenerateCount;
            Debug.Log($"[perf] playmode-mesh-generator-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames, {builds} rebuilds");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(builds, Is.GreaterThanOrEqualTo(window.MeasuredFrames * generators.Length));
            Assert.That(colliderTube.ColliderUpdateCount, Is.GreaterThan(60));
            window.AssertNoAllocation();
        }

        [UnityTest]
        public IEnumerator GeneratorOnTheSplineObjectFollowsItsTransform()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            var tube = spline.gameObject.AddComponent<SplineTube>();
            tube.Spline = spline;
            tube.RebuildImmediate();
            var local = tube.Mesh.vertices[7];
            spline.transform.position = new Vector3(5f, 6f, 7f);
            spline.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            yield return null;
            yield return null;
            Assert.That(Vector3.Distance(tube.Mesh.vertices[7], local), Is.LessThan(1e-3f));
        }
    }
}
