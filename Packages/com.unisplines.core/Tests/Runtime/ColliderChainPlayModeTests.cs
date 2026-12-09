using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class ColliderChainPlayModeTests
    {
        readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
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

        SplineContainer Wave(int sampleRate = 4)
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.SampleRate = sampleRate;
            var points = new ControlPoint[5];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, math.sin(i) * 1.5f, math.cos(i * 0.7f))) { Size = 1f + i * 0.25f };
            spline.SetPoints(points);
            spline.RebuildImmediate();
            return spline;
        }

        T CreateChain<T>(SplineContainer spline) where T : SplineConsumer
        {
            var chain = Create("Chain").AddComponent<T>();
            chain.Spline = spline;
            chain.RebuildImmediate();
            return chain;
        }

        static int ActiveChildren(Transform parent)
        {
            var count = 0;
            for (var i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).gameObject.activeSelf) count++;
            }
            return count;
        }

        static void AssertClose(Vector3 expected, Vector3 actual, float tolerance, string label)
        {
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(tolerance), $"{label} expected {expected} actual {actual}");
        }

        [Test]
        public void ColliderCountFollowsTheSpacingRule([Values(1, 2, 3, 7)] int spacing)
        {
            var chain = CreateChain<SplineBoxColliders>(Wave());
            chain.Spacing = spacing;
            chain.RebuildImmediate();
            var samples = chain.SampleCount;
            var expected = (samples - 2) / spacing + 1;
            Assert.That(chain.ColliderCount, Is.EqualTo(expected));
            Assert.That(ActiveChildren(chain.transform), Is.EqualTo(expected));
            chain.GetSample(math.min((expected - 1) * spacing + spacing, samples - 1), out var last);
            Assert.That(last.Percent, Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void BoxesSpanTheirSamples()
        {
            var chain = CreateChain<SplineBoxColliders>(Wave());
            chain.Spacing = 2;
            chain.Width = 0.5f;
            chain.Height = 0.25f;
            chain.RebuildImmediate();
            var samples = chain.SampleCount;
            for (var i = 0; i < chain.ColliderCount; i++)
            {
                chain.GetSample(i * 2, out var a);
                chain.GetSample(math.min(i * 2 + 2, samples - 1), out var b);
                var box = chain.GetCollider(i);
                var span = (Vector3)(b.Position - a.Position);
                AssertClose((Vector3)((a.Position + b.Position) * 0.5f), box.transform.position, 1e-4f, "centre");
                Assert.That(Vector3.Angle(span, box.transform.forward), Is.LessThan(0.05f));
                Assert.That(box.size.z, Is.EqualTo(span.magnitude).Within(1e-4f));
                var size = (a.Size + b.Size) * 0.5f;
                Assert.That(box.size.x, Is.EqualTo(0.5f * size).Within(1e-4f));
                Assert.That(box.size.y, Is.EqualTo(0.25f * size).Within(1e-4f));
                Assert.That(box.center, Is.EqualTo(Vector3.zero));
            }
        }

        [Test]
        public void UniformOwnerScaleKeepsCollidersTrueInWorldSpace([Values(0.4f, 2.5f, -2f)] float scale, [Values] bool capsules)
        {
            var spline = Wave();
            var owner = Create("Owner");
            owner.transform.SetPositionAndRotation(new Vector3(3f, -1f, 2f), Quaternion.Euler(20f, 35f, -10f));
            owner.transform.localScale = Vector3.one * scale;
            SplineConsumer chain = capsules ? owner.AddComponent<SplineCapsuleColliders>() : owner.AddComponent<SplineBoxColliders>();
            chain.Spline = spline;
            chain.RebuildImmediate();
            var count = capsules ? ((SplineCapsuleColliders)chain).ColliderCount : ((SplineBoxColliders)chain).ColliderCount;
            Assert.That(count, Is.GreaterThan(3));
            for (var i = 0; i < count; i++)
            {
                chain.GetSample(i, out var a);
                chain.GetSample(i + 1, out var b);
                Collider collider = capsules ? ((SplineCapsuleColliders)chain).GetCollider(i) : ((SplineBoxColliders)chain).GetCollider(i);
                var size = (a.Size + b.Size) * 0.5f;
                var length = capsules ? ((CapsuleCollider)collider).height - 2f * ((CapsuleCollider)collider).radius : ((BoxCollider)collider).size.z;
                var across = capsules ? ((CapsuleCollider)collider).radius : ((BoxCollider)collider).size.x * 0.5f;
                var world = collider.transform;
                AssertClose(a.Position, world.TransformPoint(new Vector3(0f, 0f, -0.5f * length)), 1e-3f, "start");
                AssertClose(b.Position, world.TransformPoint(new Vector3(0f, 0f, 0.5f * length)), 1e-3f, "end");
                Assert.That(world.TransformVector(new Vector3(across, 0f, 0f)).magnitude, Is.EqualTo((capsules ? 0.5f : 0.5f) * size).Within(1e-3f));
                AssertClose(Vector3.one, world.lossyScale, 1e-3f, "scale");
            }
        }

        [Test]
        public void NonUniformOwnerScaleIsCompensatedByItsGeometricMeanOnly()
        {
            var spline = Create("Line").AddComponent<SplineContainer>();
            spline.Type = SplineType.Linear;
            spline.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(4f, 0f, 0f)) });
            spline.RebuildImmediate();
            var owner = Create("Owner");
            owner.transform.localScale = new Vector3(1f, 2f, 4f);
            var chain = owner.AddComponent<SplineBoxColliders>();
            chain.Spline = spline;
            chain.RebuildImmediate();
            var box = chain.GetCollider(0);
            var length = box.transform.TransformVector(new Vector3(0f, 0f, box.size.z)).magnitude;
            Assert.That(length, Is.EqualTo(box.size.z * 0.5f).Within(1e-3f));
            chain.GetSample(0, out var first);
            chain.GetSample(1, out var second);
            AssertClose((Vector3)((first.Position + second.Position) * 0.5f), box.transform.position, 1e-4f, "centre");
            Assert.That(box.size.z, Is.EqualTo(math.distance(first.Position, second.Position)).Within(1e-4f));
        }

        [Test]
        public void OwnerScaleChangeIsCompensatedAtTheNextRebuild()
        {
            var owner = Create("Owner");
            var chain = owner.AddComponent<SplineBoxColliders>();
            chain.Spline = Wave();
            chain.RebuildImmediate();
            owner.transform.localScale = Vector3.one * 3f;
            AssertClose(Vector3.one * 3f, chain.GetCollider(0).transform.lossyScale, 1e-3f, "before rebuild");
            chain.RebuildImmediate();
            AssertClose(Vector3.one, chain.GetCollider(0).transform.lossyScale, 1e-3f, "after rebuild");
        }

        [Test]
        public void CapsulesSpanTheirSamples()
        {
            var chain = CreateChain<SplineCapsuleColliders>(Wave());
            chain.Radius = 0.3f;
            chain.RebuildImmediate();
            for (var i = 0; i < chain.ColliderCount; i++)
            {
                chain.GetSample(i, out var a);
                chain.GetSample(i + 1, out var b);
                var capsule = chain.GetCollider(i);
                var length = math.distance(a.Position, b.Position);
                var radius = 0.3f * (a.Size + b.Size) * 0.5f;
                AssertClose((Vector3)((a.Position + b.Position) * 0.5f), capsule.transform.position, 1e-4f, "centre");
                Assert.That(capsule.direction, Is.EqualTo(2));
                Assert.That(capsule.radius, Is.EqualTo(radius).Within(1e-4f));
                Assert.That(capsule.height, Is.EqualTo(length + 2f * radius).Within(1e-4f));
            }
        }

        [Test]
        public void SettingsArePassedThrough()
        {
            var material = new PhysicsMaterial("Chain");
            _objects.Add(material);
            var chain = CreateChain<SplineBoxColliders>(Wave());
            chain.IsTrigger = true;
            chain.Material = material;
            chain.Layer = 4;
            chain.RebuildImmediate();
            for (var i = 0; i < chain.ColliderCount; i++)
            {
                var box = chain.GetCollider(i);
                Assert.That(box.isTrigger, Is.True);
                Assert.That(box.sharedMaterial, Is.SameAs(material));
                Assert.That(box.gameObject.layer, Is.EqualTo(4));
                Assert.That(box.gameObject.hideFlags & HideFlags.DontSave, Is.EqualTo(HideFlags.DontSave));
            }
        }

        [UnityTest]
        public IEnumerator ChildrenArePooledAndCleanedUp()
        {
            var spline = Wave();
            var chain = CreateChain<SplineBoxColliders>(spline);
            var full = chain.ColliderCount;
            var created = SplineBoxColliders.CreatedCount;
            spline.SetPointPosition(1, new float3(2f, 3f, 0f));
            chain.RebuildImmediate();
            Assert.That(SplineBoxColliders.CreatedCount, Is.EqualTo(created));
            chain.Spacing = 4;
            chain.RebuildImmediate();
            Assert.That(chain.ColliderCount, Is.LessThan(full));
            Assert.That(ActiveChildren(chain.transform), Is.EqualTo(chain.ColliderCount));
            Assert.That(chain.transform.childCount, Is.EqualTo(full));
            chain.Spacing = 1;
            chain.RebuildImmediate();
            Assert.That(SplineBoxColliders.CreatedCount, Is.EqualTo(created));
            Assert.That(ActiveChildren(chain.transform), Is.EqualTo(full));
            var holder = chain.gameObject;
            Object.DestroyImmediate(chain);
            yield return null;
            Assert.That(holder.transform.childCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator DisablingWhileTheParentIsInactiveRemovesTheColliders()
        {
            var parent = Create("Parent");
            var holder = new GameObject("Chain");
            holder.transform.SetParent(parent.transform, false);
            var chain = holder.AddComponent<SplineBoxColliders>();
            chain.Spline = Wave();
            chain.RebuildImmediate();
            var expected = chain.ColliderCount;
            Assert.That(expected, Is.GreaterThan(1));
            parent.SetActive(false);
            chain.enabled = false;
            parent.SetActive(true);
            yield return null;
            Assert.That(holder.transform.childCount, Is.EqualTo(0));
            chain.enabled = true;
            chain.RebuildImmediate();
            yield return null;
            Assert.That(holder.transform.childCount, Is.EqualTo(expected));
            Assert.That(ActiveChildren(holder.transform), Is.EqualTo(expected));
            parent.SetActive(false);
            parent.SetActive(true);
            chain.RebuildImmediate();
            yield return null;
            Assert.That(holder.transform.childCount, Is.EqualTo(expected));
            Assert.That(ActiveChildren(holder.transform), Is.EqualTo(expected));
            Assert.That(chain.ColliderCount, Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator UpdatesDoNotAllocateWhenTheCountIsUnchanged()
        {
            var spline = Wave(10);
            var boxes = CreateChain<SplineBoxColliders>(spline);
            var capsules = CreateChain<SplineCapsuleColliders>(spline);
            var probe = Create("Probe").AddComponent<PhaseProbe>();
            var window = new FrameAllocationWindow();
            var frame = 0;
            probe.OnUpdate = () =>
            {
                frame++;
                window.Begin();
                spline.SetPointPosition(2, new float3(4f, frame % 3, 0f));
                SplineSystem.Step(UpdateMode.Update);
                window.End();
            };
            for (var i = 0; i < 10; i++) yield return null;
            var created = SplineBoxColliders.CreatedCount + SplineCapsuleColliders.CreatedCount;
            yield return window.Measure();
            probe.OnUpdate = null;
            Debug.Log($"[perf] collider-chain-update-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(SplineBoxColliders.CreatedCount + SplineCapsuleColliders.CreatedCount, Is.EqualTo(created));
            Assert.That(boxes.ColliderCount, Is.GreaterThan(10));
            Assert.That(capsules.ColliderCount, Is.EqualTo(boxes.ColliderCount));
            window.AssertNoAllocation();
        }
    }
}
