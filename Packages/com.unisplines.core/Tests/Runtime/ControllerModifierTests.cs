using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class ControllerModifierTests
    {
        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        SplinePlacement Create(bool instances, SplineContainer spline, int count)
        {
            SplinePlacement placement;
            if (instances)
            {
                var component = _scene.Create("Instances").AddComponent<SplineInstances>();
                var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
                component.Mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(primitive);
                placement = component;
            }
            else
            {
                var component = _scene.Create("Objects").AddComponent<SplineObjects>();
                component.Prefabs = new[] { _scene.Create("Prefab") };
                placement = component;
            }
            placement.Count = count;
            placement.ApplyScale = true;
            placement.Spline = spline;
            return placement;
        }

        static void AssertMatchesModifiedSamples(SplinePlacement placement, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var sample = placement.Evaluate(i / (double)(count - 1));
                placement.ModifySample(ref sample);
                var pose = placement.GetPose(i);
                ControllerTestScene.AssertClose(sample.Position, pose.Position, 1e-4f);
                Assert.That(pose.Scale.x, Is.EqualTo(sample.Size).Within(1e-4f), $"object {i}");
                var forward = math.mul(pose.Rotation, new float3(0f, 0f, 1f));
                Assert.That(math.dot(forward, sample.Forward), Is.GreaterThan(0.9999f), $"object {i}");
                if (placement is SplineInstances instances) ControllerTestScene.AssertClose(pose.Position, instances.Matrices[i].c3.xyz, 1e-5f);
            }
        }

        [Test]
        public void PlacementAppliesTheUserModifiers([Values] bool instances)
        {
            var spline = _scene.Line(10f);
            var placement = Create(instances, spline, 11);
            placement.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.3, 0.7), new float2(0f, 2f)) };
            placement.SizeModifier.Keys = new[] { new SizeKey(new ModifierRegion(0.0, 0.5, 0.2f, 0.8f), 0.5f) };
            placement.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.6, 1.0), new float3(0f, 30f, 0f)) };
            placement.RebuildImmediate();
            Assert.That(placement.GetPose(5).Position.y, Is.EqualTo(2f).Within(1e-4f));
            Assert.That(placement.GetPose(1).Position.y, Is.EqualTo(0f).Within(1e-4f));
            AssertMatchesModifiedSamples(placement, 11);
        }

        [Test]
        public void ModifierRegionsUseTheClipRange([Values] bool instances)
        {
            var spline = _scene.Wave(8);
            var placement = Create(instances, spline, 9);
            placement.Uniform = false;
            placement.SetClipRange(0.25, 0.75);
            placement.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.0, 0.5, 0.3f, 0.7f), new float2(1f, 0.5f)) };
            placement.RebuildImmediate();
            AssertMatchesModifiedSamples(placement, 9);
        }

        [Test]
        public void ModifySampleBeforeTheTickStillRebuildsThePlacement()
        {
            var spline = _scene.Line(10f);
            var placement = Create(false, spline, 11);
            placement.RebuildImmediate();
            placement.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(0f, 3f)) };
            var sample = placement.Evaluate(0.5);
            placement.ModifySample(ref sample);
            Assert.That(sample.Position.y, Is.EqualTo(3f).Within(1e-4f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(placement.GetPose(5).Position.y, Is.EqualTo(3f).Within(1e-4f));
        }

        [Test]
        public void ChangingKeysRebuildsThePlacement([Values] bool instances)
        {
            var spline = _scene.Line(10f);
            var placement = Create(instances, spline, 11);
            placement.RebuildImmediate();
            Assert.That(placement.GetPose(5).Position.y, Is.EqualTo(0f).Within(1e-4f));
            placement.OffsetModifier.Keys = new[] { new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(0f, 3f)) };
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(placement.GetPose(5).Position.y, Is.EqualTo(3f).Within(1e-4f));
            placement.OffsetModifier.Blend = 0.5f;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(placement.GetPose(5).Position.y, Is.EqualTo(1.5f).Within(1e-4f));
            placement.OffsetModifier.Keys = System.Array.Empty<OffsetKey>();
            var target = _scene.Create("Target").transform;
            target.position = new Vector3(5f, 0f, 10f);
            placement.RotationModifier.Keys = new[] { new RotationKey(new ModifierRegion(0.0, 1.0), target) };
            SplineSystem.Step(UpdateMode.Update);
            var toTarget = math.normalize((float3)target.position - placement.GetPose(0).Position);
            Assert.That(math.dot(math.mul(placement.GetPose(0).Rotation, new float3(0f, 0f, 1f)), toTarget), Is.GreaterThan(0.999f));
            target.position = new Vector3(5f, 0f, -10f);
            SplineSystem.Step(UpdateMode.Update);
            toTarget = math.normalize((float3)target.position - placement.GetPose(0).Position);
            Assert.That(math.dot(math.mul(placement.GetPose(0).Rotation, new float3(0f, 0f, 1f)), toTarget), Is.GreaterThan(0.999f));
        }
    }
}
