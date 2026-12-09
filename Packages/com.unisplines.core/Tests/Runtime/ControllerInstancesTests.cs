using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class ControllerInstancesTests
    {
        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        Material CreateMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) Assert.Ignore("No lit shader available.");
            var material = _scene.Track(new Material(shader));
            material.enableInstancing = true;
            return material;
        }

        Mesh CreateMesh()
        {
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        static void Configure(SplinePlacement placement, SplineContainer spline, int count)
        {
            placement.Count = count;
            placement.RandomizeOffset = true;
            placement.MinOffset = new float3(-1f, 0f, -0.5f);
            placement.MaxOffset = new float3(1f, 2f, 0.5f);
            placement.RandomizeRotation = true;
            placement.MaxRotation = new float3(10f, 90f, 0f);
            placement.RandomizeScale = true;
            placement.UniformScale = false;
            placement.MinScale = new float3(0.5f);
            placement.MaxScale = new float3(1.5f);
            placement.ApplyScale = true;
            placement.Seed = 9;
            placement.EvaluateOffset = 0.05;
            placement.Spline = spline;
            placement.RebuildImmediate();
        }

        SplineInstances CreateInstances(SplineContainer spline, int count)
        {
            var instances = _scene.Create("Instances").AddComponent<SplineInstances>();
            instances.Mesh = CreateMesh();
            instances.Material = CreateMaterial();
            Configure(instances, spline, count);
            return instances;
        }

        [Test]
        public void MatricesMatchObjectPoses()
        {
            var spline = _scene.Wave(10, true);
            var instances = CreateInstances(spline, 50);
            var objects = _scene.Create("Objects").AddComponent<SplineObjects>();
            objects.Prefabs = new[] { _scene.Create("Prefab") };
            Configure(objects, spline, 50);
            Assert.That(instances.InstanceCount, Is.EqualTo(50));
            var matrices = instances.Matrices;
            for (var i = 0; i < 50; i++)
            {
                var expected = objects.GetPose(i).Matrix;
                var actual = matrices[i];
                Assert.That(math.distance(expected.c0, actual.c0) + math.distance(expected.c1, actual.c1) + math.distance(expected.c2, actual.c2) + math.distance(expected.c3, actual.c3), Is.LessThan(1e-5f), $"instance {i}");
                var world = (float4x4)objects.GetObject(i).localToWorldMatrix;
                Assert.That(math.distance(world.c3, actual.c3), Is.LessThan(1e-3f));
                Assert.That(math.distance(world.c0, actual.c0), Is.LessThan(1e-3f));
            }
        }

        [Test]
        public void HiddenInstancesAreSkippedAndBoundsContainAll()
        {
            var spline = _scene.Line(10f);
            var instances = CreateInstances(spline, 8);
            instances.Positioning = Positioning.Clip;
            instances.MinObjectDistance = 2f;
            instances.MaxObjectDistance = 2f;
            instances.EvaluateOffset = 0.0;
            instances.RebuildImmediate();
            Assert.That(instances.InstanceCount, Is.EqualTo(6));
            var bounds = instances.Bounds;
            var matrices = instances.Matrices;
            for (var i = 0; i < matrices.Length; i++)
            {
                var corner = math.transform(matrices[i], new float3(0.5f, 0.5f, 0.5f));
                var center = matrices[i].c3.xyz;
                Assert.That(bounds.Contains(center), Is.True);
                Assert.That(bounds.SqrDistance(corner), Is.LessThan(1e-6f));
            }
        }

        [Test]
        public void LargeCountsAreDrawnInBatches()
        {
            var spline = _scene.Wave(20);
            var instances = CreateInstances(spline, 2500);
            instances.EvaluateOffset = 0.0;
            instances.RebuildImmediate();
            Assert.That(instances.InstanceCount, Is.EqualTo(2500));
            var before = instances.DrawCount;
            instances.Draw(null);
            Assert.That(instances.DrawCount - before, Is.EqualTo(3));
            instances.Material.enableInstancing = false;
            instances.Draw(null);
            Assert.That(instances.DrawCount - before, Is.EqualTo(3));
        }

        [Test]
        public void CameraRenderDrawsOncePerCamera()
        {
            var spline = _scene.Wave(20);
            var instances = CreateInstances(spline, 2500);
            instances.EvaluateOffset = 0.0;
            instances.RebuildImmediate();
            var target = _scene.Track(new RenderTexture(64, 64, 16));
            var camera = _scene.Create("Camera").AddComponent<Camera>();
            camera.targetTexture = target;
            camera.transform.position = new Vector3(20f, 5f, -40f);
            var before = instances.DrawCount;
            camera.Render();
            Assert.That(instances.DrawCount - before, Is.EqualTo(3));
        }

        [Test]
        public void NothingIsRecomputedWhenNothingChanged()
        {
            var spline = _scene.Wave(8);
            var instances = CreateInstances(spline, 100);
            SplineSystem.Step(UpdateMode.Update);
            var builds = instances.BuildCount;
            for (var i = 0; i < 5; i++) SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.BuildCount, Is.EqualTo(builds));
            instances.EvaluateOffset = 0.3;
            instances.EvaluateOffset = 0.3;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.BuildCount, Is.EqualTo(builds + 1));
            spline.SetPointPosition(2, new float3(4f, 3f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(instances.BuildCount, Is.EqualTo(builds + 2));
        }

        [Test]
        public void DrawingAndAnimatingDoNotAllocate()
        {
            var spline = _scene.Wave(12, true);
            var instances = CreateInstances(spline, 3000);
            ControllerTestScene.AssertNoAllocation(() =>
            {
                instances.Draw(null);
                SplineSystem.Step(UpdateMode.Update);
            });
            var offset = 0.0;
            ControllerTestScene.AssertNoAllocation(() =>
            {
                offset += 0.01;
                instances.EvaluateOffset = offset;
                SplineSystem.Step(UpdateMode.Update);
                instances.Draw(null);
            });
        }
    }
}
