using System.Collections;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class ControllerObjectsTests
    {
        readonly ControllerTestScene _scene = new ControllerTestScene();
        GameObject _prefab;

        [SetUp]
        public void SetUp()
        {
            _prefab = _scene.Create("Prefab");
        }

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        SplineObjects CreateObjects(SplineContainer spline, int count)
        {
            var objects = _scene.Create("Objects").AddComponent<SplineObjects>();
            objects.Prefabs = new[] { _prefab };
            objects.Count = count;
            objects.Spline = spline;
            objects.RebuildImmediate();
            return objects;
        }

        static int ActiveCount(SplineObjects objects)
        {
            var active = 0;
            for (var i = 0; i < objects.ObjectCount; i++)
            {
                if (objects.GetObject(i).gameObject.activeSelf) active++;
            }
            return active;
        }

        [Test]
        public void SpawnMethodsProduceExpectedCounts()
        {
            var spline = _scene.Wave(6);
            var objects = CreateObjects(spline, 7);
            Assert.That(objects.ObjectCount, Is.EqualTo(7));
            Assert.That(objects.transform.childCount, Is.EqualTo(7));
            objects.Count = 3;
            objects.RebuildImmediate();
            Assert.That(objects.ObjectCount, Is.EqualTo(3));
            objects.SpawnMethod = SpawnMethod.PerPoint;
            objects.RebuildImmediate();
            Assert.That(objects.ObjectCount, Is.EqualTo(6));
            for (var i = 0; i < 6; i++) ControllerTestScene.AssertClose(spline.GetPointPosition(i), objects.GetObject(i).position);
            var children = _scene.Create("Children").AddComponent<SplineObjects>();
            for (var i = 0; i < 4; i++) new GameObject("Child").transform.SetParent(children.transform);
            children.ObjectMethod = ObjectMethod.GetChildren;
            children.Spline = spline;
            children.RebuildImmediate();
            Assert.That(children.ObjectCount, Is.EqualTo(4));
            ControllerTestScene.AssertClose(spline.EvaluatePosition(1.0), children.GetObject(3).position);
        }

        [Test]
        public void StretchSpreadsOverClipRangeAndClipUsesFixedSpacing()
        {
            var spline = _scene.Line(10f);
            var objects = CreateObjects(spline, 5);
            for (var i = 0; i < 5; i++) ControllerTestScene.AssertClose(new float3(2.5f * i, 0f, 0f), objects.GetObject(i).position);
            objects.SetClipRange(0.2, 0.8);
            objects.RebuildImmediate();
            for (var i = 0; i < 5; i++) ControllerTestScene.AssertClose(new float3(2f + 1.5f * i, 0f, 0f), objects.GetObject(i).position);
            objects.SetClipRange(0.0, 1.0);
            objects.Positioning = Positioning.Clip;
            objects.MinObjectDistance = 3f;
            objects.MaxObjectDistance = 3f;
            objects.RebuildImmediate();
            for (var i = 0; i < 4; i++)
            {
                ControllerTestScene.AssertClose(new float3(3f * i, 0f, 0f), objects.GetObject(i).position);
                Assert.That(objects.GetObject(i).gameObject.activeSelf, Is.True);
            }
            Assert.That(objects.GetObject(4).gameObject.activeSelf, Is.False);
            Assert.That(objects.GetPose(4).Visible, Is.False);
            objects.MaxObjectDistance = 5f;
            objects.RebuildImmediate();
            var previous = objects.GetObject(0).position.x;
            for (var i = 1; i < 5; i++)
            {
                if (!objects.GetObject(i).gameObject.activeSelf) continue;
                var gap = objects.GetObject(i).position.x - previous;
                Assert.That(gap, Is.InRange(3f - 1e-3f, 5f + 1e-3f));
                previous = objects.GetObject(i).position.x;
            }
        }

        [Test]
        public void UniformDistributionHasEqualArcSpacing()
        {
            var spline = _scene.Wave(8);
            var objects = CreateObjects(spline, 9);
            var length = spline.Length;
            var distances = new NativeArray<double>(9, Allocator.Temp);
            var samples = new NativeArray<CurveSample>(9, Allocator.Temp);
            for (var i = 0; i < 9; i++) distances[i] = length * i / 8.0;
            spline.EvaluateAtDistance(distances, samples);
            for (var i = 0; i < 9; i++) ControllerTestScene.AssertClose(samples[i].Position, objects.GetObject(i).position);
            objects.Uniform = false;
            objects.RebuildImmediate();
            for (var i = 0; i < 9; i++) ControllerTestScene.AssertClose(spline.EvaluatePosition(i / 8.0), objects.GetObject(i).position);
            distances.Dispose();
            samples.Dispose();
        }

        [Test]
        public void EvaluateOffsetSlidesObjects()
        {
            var spline = _scene.Line(10f);
            var objects = CreateObjects(spline, 5);
            objects.EvaluateOffset = 0.1;
            objects.RebuildImmediate();
            for (var i = 0; i < 4; i++) ControllerTestScene.AssertClose(new float3(1f + 2.5f * i, 0f, 0f), objects.GetObject(i).position);
            Assert.That(objects.GetObject(4).gameObject.activeSelf, Is.False);
            objects.EvaluateOffset = 0.25;
            objects.RebuildImmediate();
            ControllerTestScene.AssertClose(float3.zero, objects.GetObject(4).position);
            Assert.That(objects.GetObject(4).gameObject.activeSelf, Is.True);
            var loop = _scene.Wave(6, true);
            var ring = CreateObjects(loop, 6);
            var before = ring.GetObject(1).position;
            ring.EvaluateOffset = 1.0 / 6.0;
            ring.RebuildImmediate();
            ControllerTestScene.AssertClose(before, ring.GetObject(0).position, 1e-2f);
            Assert.That(ActiveCount(ring), Is.EqualTo(6));
        }

        [Test]
        public void RandomisationIsStableAndWithinBounds()
        {
            var spline = _scene.Line(20f);
            var first = CreateObjects(spline, 20);
            var second = CreateObjects(spline, 20);
            foreach (var objects in new[] { first, second })
            {
                objects.RandomizeOffset = true;
                objects.MinOffset = new float3(-1f, -2f, 0f);
                objects.MaxOffset = new float3(1f, 2f, 0f);
                objects.RandomizeRotation = true;
                objects.MinRotation = new float3(0f, 0f, -30f);
                objects.MaxRotation = new float3(0f, 0f, 30f);
                objects.RandomizeScale = true;
                objects.UniformScale = true;
                objects.MinScale = new float3(0.5f);
                objects.MaxScale = new float3(2f);
                objects.Seed = 42;
                objects.RebuildImmediate();
            }
            var distinctScale = false;
            for (var i = 0; i < 20; i++)
            {
                var a = first.GetPose(i);
                var b = second.GetPose(i);
                Assert.That(math.all(a.Position == b.Position), Is.True);
                Assert.That(math.all(a.Scale == b.Scale), Is.True);
                Assert.That(math.all(a.Rotation.value == b.Rotation.value), Is.True);
                var along = 20f * i / 19f;
                Assert.That(a.Position.x, Is.EqualTo(along).Within(1e-3f));
                Assert.That(a.Position.y, Is.InRange(-2.001f, 2.001f));
                Assert.That(a.Position.z, Is.InRange(-1.001f, 1.001f));
                Assert.That(a.Scale.x, Is.InRange(0.499f, 2.001f));
                Assert.That(a.Scale.y, Is.EqualTo(a.Scale.x));
                Assert.That(a.Scale.z, Is.EqualTo(a.Scale.x));
                var roll = math.degrees(math.atan2(math.mul(a.Rotation, math.up()).z, math.mul(a.Rotation, math.up()).y));
                Assert.That(math.abs(roll), Is.LessThanOrEqualTo(30.01f));
                if (math.abs(a.Scale.x - first.GetPose(0).Scale.x) > 1e-3f) distinctScale = true;
                ControllerTestScene.AssertClose(a.Position, first.GetObject(i).position);
            }
            Assert.That(distinctScale, Is.True);
            second.Seed = 43;
            second.RebuildImmediate();
            var differs = false;
            for (var i = 0; i < 20; i++)
            {
                if (math.any(first.GetPose(i).Position != second.GetPose(i).Position)) differs = true;
            }
            Assert.That(differs, Is.True);
        }

        [Test]
        public void ShellOffsetKeepsRadiusAndRotateByOffsetPointsUpOutward()
        {
            var spline = _scene.Line(10f);
            var objects = CreateObjects(spline, 12);
            objects.Offset = new float3(0f, 2f, 0f);
            objects.ShellOffset = true;
            objects.RotateByOffset = true;
            objects.RebuildImmediate();
            var distinct = false;
            for (var i = 0; i < 12; i++)
            {
                var pose = objects.GetPose(i);
                var radial = new float3(0f, pose.Position.y, pose.Position.z);
                Assert.That(math.length(radial), Is.EqualTo(2f).Within(1e-3f));
                ControllerTestScene.AssertClose(math.normalize(radial), math.mul(pose.Rotation, math.up()), 1e-3f);
                if (math.abs(pose.Position.y - objects.GetPose(0).Position.y) > 1e-2f) distinct = true;
            }
            Assert.That(distinct, Is.True);
        }

        [Test]
        public void RulesReplaceTheirComponent()
        {
            var spline = _scene.Line(10f);
            var objects = CreateObjects(spline, 5);
            var sine = _scene.Track(ScriptableObject.CreateInstance<SineRule>());
            sine.Amplitude = 2f;
            objects.Offset = new float3(0f, 5f, 0f);
            objects.OffsetRule = sine;
            objects.RebuildImmediate();
            for (var i = 0; i < 5; i++)
            {
                var pose = objects.GetPose(i);
                Assert.That(pose.Position.y, Is.EqualTo(2f * math.sin(2f * math.PI * i / 4f)).Within(1e-4f));
                Assert.That(pose.Position.y, Is.EqualTo(sine.GetOffset(i, 5).y).Within(1e-4f));
                ControllerTestScene.AssertClose(new float3(1f), pose.Scale);
            }
            objects.OffsetRule = null;
            objects.ScaleRule = sine;
            objects.RebuildImmediate();
            for (var i = 0; i < 5; i++)
            {
                var pose = objects.GetPose(i);
                Assert.That(pose.Position.y, Is.EqualTo(5f).Within(1e-4f));
                Assert.That(pose.Scale.y, Is.EqualTo(1f + 2f * math.sin(2f * math.PI * i / 4f)).Within(1e-4f));
                Assert.That(pose.Scale.x, Is.EqualTo(1f).Within(1e-4f));
                ControllerTestScene.AssertClose(sine.GetScale(i, 5), pose.Scale);
            }
            var custom = _scene.Track(ScriptableObject.CreateInstance<ControllerTestRule>());
            objects.ScaleRule = null;
            objects.RotationRule = custom;
            objects.RebuildImmediate();
            Assert.That(custom.Calls, Is.EqualTo(5));
            for (var i = 0; i < 5; i++)
            {
                var pose = objects.GetPose(i);
                var expected = math.mul(quaternion.LookRotationSafe(new float3(1f, 0f, 0f), math.up()), quaternion.RotateZ(math.radians(10f * i)));
                Assert.That(math.abs(math.dot(pose.Rotation.value, expected.value)), Is.EqualTo(1f).Within(1e-4f));
                Assert.That(pose.Position.y, Is.EqualTo(5f).Within(1e-4f));
            }
        }

        [UnityTest]
        public IEnumerator GetChildrenAdoptsAddedAndRemovedChildren()
        {
            var spline = _scene.Line(10f);
            var objects = _scene.Create("Children").AddComponent<SplineObjects>();
            for (var i = 0; i < 3; i++) new GameObject("Child").transform.SetParent(objects.transform);
            objects.ObjectMethod = ObjectMethod.GetChildren;
            objects.Spline = spline;
            yield return null;
            Assert.That(objects.ObjectCount, Is.EqualTo(3));
            ControllerTestScene.AssertClose(new float3(5f, 0f, 0f), objects.GetObject(1).position);
            new GameObject("Added").transform.SetParent(objects.transform);
            yield return null;
            Assert.That(objects.ObjectCount, Is.EqualTo(4));
            ControllerTestScene.AssertClose(new float3(10f, 0f, 0f), objects.GetObject(3).position);
            Object.DestroyImmediate(objects.GetObject(0).gameObject);
            yield return null;
            Assert.That(objects.ObjectCount, Is.EqualTo(3));
            ControllerTestScene.AssertClose(new float3(5f, 0f, 0f), objects.GetObject(1).position);
            var host = objects.transform;
            Object.DestroyImmediate(objects);
            Assert.That(host.childCount, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator DelayedSpawnSpreadsInstantiationAcrossFrames()
        {
            var spline = _scene.Line(10f);
            var objects = _scene.Create("Delayed").AddComponent<SplineObjects>();
            objects.Prefabs = new[] { _prefab };
            objects.Count = 5;
            objects.DelayedSpawn = true;
            objects.SpawnDelay = 0f;
            objects.Spline = spline;
            objects.RebuildImmediate();
            Assert.That(objects.ObjectCount, Is.EqualTo(0));
            Assert.That(objects.PendingSpawns, Is.EqualTo(5));
            var counts = new int[8];
            for (var i = 0; i < counts.Length; i++)
            {
                yield return null;
                counts[i] = objects.ObjectCount;
            }
            Assert.That(counts[0], Is.LessThan(5));
            for (var i = 1; i < counts.Length; i++) Assert.That(counts[i] - counts[i - 1], Is.LessThanOrEqualTo(1));
            Assert.That(objects.ObjectCount, Is.EqualTo(5));
            Assert.That(objects.PendingSpawns, Is.EqualTo(0));
            for (var i = 0; i < 5; i++) ControllerTestScene.AssertClose(new float3(2.5f * i, 0f, 0f), objects.GetObject(i).position);
        }

        [UnityTest]
        public IEnumerator SpawnedObjectsSurviveDisableAndAreDestroyedWithTheController()
        {
            var spline = _scene.Line(10f);
            var objects = CreateObjects(spline, 4);
            var first = objects.GetObject(0).gameObject;
            objects.enabled = false;
            yield return null;
            Assert.That(first != null, Is.True);
            objects.enabled = true;
            objects.RebuildImmediate();
            Assert.That(objects.ObjectCount, Is.EqualTo(4));
            Assert.That(objects.GetObject(0).gameObject, Is.SameAs(first));
            Assert.That(objects.transform.childCount, Is.EqualTo(4));
            objects.Prefabs = new[] { _prefab, _scene.Create("Other") };
            objects.RebuildImmediate();
            yield return null;
            Assert.That(first == null, Is.True);
            Assert.That(objects.transform.childCount, Is.EqualTo(4));
            Assert.That(objects.GetObject(1).name, Does.StartWith("Other"));
            var host = objects.gameObject;
            var adopted = new GameObject("Adopted");
            adopted.transform.SetParent(_scene.Create("Holder").transform);
            Object.Destroy(objects);
            yield return null;
            yield return null;
            Assert.That(host.transform.childCount, Is.EqualTo(0));
            Assert.That(adopted != null, Is.True);
            var children = _scene.Create("Children").AddComponent<SplineObjects>();
            var child = new GameObject("Child");
            child.transform.SetParent(children.transform);
            children.ObjectMethod = ObjectMethod.GetChildren;
            children.Spline = spline;
            children.RebuildImmediate();
            Object.Destroy(children);
            yield return null;
            Assert.That(child != null, Is.True);
        }

        [Test]
        public void AnimatingEvaluateOffsetDoesNotAllocate()
        {
            var spline = _scene.Wave(12, true);
            var objects = CreateObjects(spline, 1000);
            objects.RandomizeOffset = true;
            objects.MaxOffset = new float3(1f, 1f, 0f);
            objects.RebuildImmediate();
            var offset = 0.0;
            ControllerTestScene.AssertNoAllocation(() =>
            {
                offset += 0.001;
                objects.EvaluateOffset = offset;
                SplineSystem.Step(UpdateMode.Update);
            });
            var line = _scene.Line(10f);
            var clipped = CreateObjects(line, 200);
            ControllerTestScene.AssertNoAllocation(() =>
            {
                offset += 0.07;
                clipped.EvaluateOffset = offset;
                clipped.RebuildImmediate();
            });
        }
    }
}
