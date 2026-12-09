using System.Collections;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class ControllerMorphTests
    {
        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        static ControlPoint[] Shape(int count, float height, float radius = 3f)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2f * math.PI / count;
                points[i] = new ControlPoint(new float3(math.cos(angle) * radius, height * math.sin(3f * angle), math.sin(angle) * radius)) { Size = 1f + height };
            }
            return points;
        }

        SplineBlend CreateMorph(ControlPoint[] basis, params ControlPoint[][] channels)
        {
            var spline = _scene.Create("Morph").AddComponent<SplineContainer>();
            spline.Closed = true;
            spline.SetPoints(basis, SplineSpace.Local);
            var morph = spline.gameObject.AddComponent<SplineBlend>();
            morph.AddChannel("Base");
            for (var i = 0; i < channels.Length; i++)
            {
                spline.SetPoints(channels[i], SplineSpace.Local);
                morph.AddChannel("Channel " + i);
            }
            spline.SetPoints(basis, SplineSpace.Local);
            return morph;
        }

        static ControlPoint[] Current(SplineBlend morph)
        {
            var points = new ControlPoint[morph.Spline.PointCount];
            morph.Spline.GetPoints(points, SplineSpace.Local);
            return points;
        }

        static void AssertExact(ControlPoint[] expected, ControlPoint[] actual)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Length));
            for (var i = 0; i < expected.Length; i++) Assert.That(actual[i].Equals(expected[i]), Is.True, $"point {i}");
        }

        [Test]
        public void WeightsReproduceBaseAndChannelExactly()
        {
            var basis = Shape(8, 0f);
            var target = Shape(8, 2f, 4f);
            var morph = CreateMorph(basis, target);
            morph.Spline.transform.position = new Vector3(5f, 1f, 2f);
            Assert.That(morph.ChannelCount, Is.EqualTo(2));
            Assert.That(morph.GetChannelName(1), Is.EqualTo("Channel 0"));
            morph.SetWeight(1, 1f);
            SplineSystem.Step(UpdateMode.Update);
            AssertExact(target, Current(morph));
            morph.SetWeight(1, 0f);
            SplineSystem.Step(UpdateMode.Update);
            AssertExact(basis, Current(morph));
            morph.SetWeight(1, 0.5f);
            SplineSystem.Step(UpdateMode.Update);
            var middle = Current(morph);
            for (var i = 0; i < 8; i++) ControllerTestScene.AssertClose((basis[i].Position + target[i].Position) * 0.5f, middle[i].Position, 1e-5f);
            var applied = morph.ApplyCount;
            SplineSystem.Step(UpdateMode.Update);
            morph.SetWeight(1, 0.5f);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(morph.ApplyCount, Is.EqualTo(applied));
        }

        [Test]
        public void RevalidatingWithoutWeightChangesKeepsSplineEdits()
        {
            var basis = Shape(6, 0f);
            var morph = CreateMorph(basis, Shape(6, 2f));
            SplineSystem.Step(UpdateMode.Update);
            var applied = morph.ApplyCount;
            morph.Spline.SetPointPosition(2, new float3(9f, 9f, 9f), SplineSpace.Local);
            morph.Revalidate();
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(morph.ApplyCount, Is.EqualTo(applied));
            ControllerTestScene.AssertClose(new float3(9f, 9f, 9f), morph.Spline.GetPointPosition(2, SplineSpace.Local));
            morph.SetWeight(1, 0.5f);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(morph.ApplyCount, Is.EqualTo(applied + 1));
            morph.Spline.SetPointPosition(2, new float3(9f, 9f, 9f), SplineSpace.Local);
            morph.Revalidate();
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(morph.ApplyCount, Is.EqualTo(applied + 1));
            morph.SetInterpolation(1, MorphInterpolation.Spherical);
            morph.Revalidate();
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(morph.ApplyCount, Is.EqualTo(applied + 2));
        }

        [Test]
        public void RemapCurveShapesTheWeight()
        {
            var basis = Shape(6, 0f);
            var target = Shape(6, 2f);
            var morph = CreateMorph(basis, target);
            morph.SetCurve(1, AnimationCurve.Linear(0f, 0f, 1f, 0.5f));
            morph.SetWeight(1, 1f);
            SplineSystem.Step(UpdateMode.Update);
            var result = Current(morph);
            for (var i = 0; i < 6; i++) ControllerTestScene.AssertClose((basis[i].Position + target[i].Position) * 0.5f, result[i].Position, 1e-5f);
        }

        [Test]
        public void SphericalChannelKeepsDistanceFromCentre()
        {
            var basis = Shape(12, 0f);
            var target = new ControlPoint[12];
            for (var i = 0; i < 12; i++)
            {
                var angle = i * 2f * math.PI / 12;
                target[i] = new ControlPoint(new float3(math.cos(angle), math.sin(angle), 0f) * 3f);
            }
            var morph = CreateMorph(basis, target);
            morph.SetInterpolation(1, MorphInterpolation.Spherical);
            Assert.That(morph.GetInterpolation(1), Is.EqualTo(MorphInterpolation.Spherical));
            morph.SetWeight(1, 0.5f);
            SplineSystem.Step(UpdateMode.Update);
            var result = Current(morph);
            for (var i = 0; i < 12; i++) Assert.That(math.length(result[i].Position), Is.EqualTo(3f).Within(1e-3f));
        }

        [Test]
        public void RecordAndRemoveChannels()
        {
            var basis = Shape(6, 0f);
            var first = Shape(6, 1f);
            var second = Shape(6, 3f);
            var morph = CreateMorph(basis, first, second);
            Assert.That(morph.ChannelCount, Is.EqualTo(3));
            morph.Spline.SetPoints(Shape(6, 5f), SplineSpace.Local);
            morph.RecordChannel(1);
            morph.SetWeight(1, 1f);
            SplineSystem.Step(UpdateMode.Update);
            AssertExact(Shape(6, 5f), Current(morph));
            morph.RemoveChannel(1);
            Assert.That(morph.ChannelCount, Is.EqualTo(2));
            Assert.That(morph.GetChannelName(1), Is.EqualTo("Channel 1"));
            SplineSystem.Step(UpdateMode.Update);
            AssertExact(basis, Current(morph));
            morph.SetWeight(1, 1f);
            SplineSystem.Step(UpdateMode.Update);
            AssertExact(second, Current(morph));
        }

        [Test]
        public void MismatchedChannelIsIgnored()
        {
            var basis = Shape(6, 0f);
            var target = Shape(6, 2f);
            var morph = CreateMorph(basis, target);
            morph.Spline.SetPoints(Shape(9, 1f), SplineSpace.Local);
            var index = morph.AddChannel("Mismatch");
            Assert.That(morph.IsChannelValid(index), Is.False);
            Assert.That(morph.IsChannelValid(1), Is.True);
            morph.SetWeight(index, 1f);
            morph.SetWeight(1, 1f);
            Assert.DoesNotThrow(() => SplineSystem.Step(UpdateMode.Update));
            AssertExact(target, Current(morph));
        }

        [Test]
        public void CycleWrapModesFollowTheTimeline([Values] CycleWrap wrap)
        {
            var morph = CreateMorph(Shape(6, 0f), Shape(6, 1f), Shape(6, 2f));
            morph.CycleWrap = wrap;
            morph.CycleDuration = 2f;
            morph.Advance(0.5f);
            Assert.That(morph.GetWeight(1), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(morph.GetWeight(2), Is.EqualTo(0f).Within(1e-5f));
            morph.Advance(1f);
            Assert.That(morph.GetWeight(1), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(morph.GetWeight(2), Is.EqualTo(0.5f).Within(1e-5f));
            morph.Advance(1f);
            switch (wrap)
            {
                case CycleWrap.Default:
                    Assert.That(morph.GetWeight(1), Is.EqualTo(0f).Within(1e-5f));
                    Assert.That(morph.GetWeight(2), Is.EqualTo(1f).Within(1e-5f));
                    break;
                case CycleWrap.Loop:
                    Assert.That(morph.GetWeight(1), Is.EqualTo(0.5f).Within(1e-5f));
                    Assert.That(morph.GetWeight(2), Is.EqualTo(0f).Within(1e-5f));
                    break;
                default:
                    Assert.That(morph.GetWeight(1), Is.EqualTo(0.5f).Within(1e-5f));
                    Assert.That(morph.GetWeight(2), Is.EqualTo(0.5f).Within(1e-5f));
                    break;
            }
            SplineSystem.Step(UpdateMode.Update);
            var expected = Current(morph);
            var start = Shape(6, 1f);
            var end = Shape(6, 2f);
            var other = wrap == CycleWrap.Default ? end : wrap == CycleWrap.Loop ? Shape(6, 0f) : end;
            var mixed = wrap == CycleWrap.Default ? end : start;
            for (var i = 0; i < 6; i++)
            {
                var position = wrap == CycleWrap.Default ? end[i].Position : (mixed[i].Position + other[i].Position) * 0.5f;
                ControllerTestScene.AssertClose(position, expected[i].Position, 1e-4f);
            }
        }

        [Test]
        public void CycleTimeStaysInRangeOverLongRuns([Values] CycleWrap wrap)
        {
            var morph = CreateMorph(Shape(6, 0f), Shape(6, 1f), Shape(6, 2f));
            morph.CycleWrap = wrap;
            morph.CycleDuration = 2f;
            for (var i = 0; i < 1000; i++) morph.Advance(100000f);
            morph.Advance(0.5f);
            var limit = wrap == CycleWrap.PingPong ? 4f : 2f;
            Assert.That(morph.CycleTime, Is.LessThanOrEqualTo(limit));
            Assert.That(morph.GetWeight(1), Is.EqualTo(wrap == CycleWrap.Default ? 0f : 0.5f).Within(1e-5f));
            Assert.That(morph.GetWeight(2), Is.EqualTo(wrap == CycleWrap.Default ? 1f : 0f).Within(1e-5f));
        }

        [UnityTest]
        public IEnumerator CycleAdvancesWithFrameTimeInItsUpdateMode()
        {
            var morph = CreateMorph(Shape(6, 0f), Shape(6, 1f));
            morph.CycleDuration = 100f;
            morph.CycleWrap = CycleWrap.Loop;
            morph.CycleUpdateMode = UpdateMethod.LateUpdate;
            morph.Cycle = true;
            var probe = _scene.Create("Probe").AddComponent<PhaseProbe>();
            var elapsed = 0f;
            var counting = false;
            probe.OnLateUpdate = () =>
            {
                if (counting) elapsed += Time.deltaTime;
            };
            yield return null;
            var start = morph.CycleTime;
            counting = true;
            for (var i = 0; i < 10; i++) yield return null;
            counting = false;
            Assert.That(morph.CycleTime - start, Is.EqualTo(elapsed).Within(1e-4f));
            Assert.That(morph.GetWeight(1), Is.EqualTo(morph.CycleTime / 100f).Within(1e-4f));
            morph.Cycle = false;
            var stopped = morph.CycleTime;
            yield return null;
            Assert.That(morph.CycleTime, Is.EqualTo(stopped));
        }

        [UnityTest]
        public IEnumerator CyclingDoesNotAllocate()
        {
            var basis = new ControlPoint[100];
            var first = new ControlPoint[100];
            var second = new ControlPoint[100];
            for (var i = 0; i < 100; i++)
            {
                basis[i] = new ControlPoint(new float3(i, 0f, 0f));
                first[i] = new ControlPoint(new float3(i, math.sin(i * 0.3f), 0f));
                second[i] = new ControlPoint(new float3(i, 0f, math.cos(i * 0.2f)));
            }
            var morph = CreateMorph(basis, first, second);
            morph.SetInterpolation(2, MorphInterpolation.Spherical);
            morph.CycleDuration = 0.5f;
            morph.CycleWrap = CycleWrap.PingPong;
            morph.Cycle = true;
            ControllerTestScene.AssertNoAllocation(() =>
            {
                morph.Advance(0.01f);
                SplineSystem.Step(UpdateMode.Update);
            });
            var probe = _scene.Create("Probe").AddComponent<PhaseProbe>();
            var window = new FrameAllocationWindow();
            var applied = morph.ApplyCount;
            probe.OnUpdate = () =>
            {
                window.Begin();
                SplineSystem.Step(UpdateMode.Update);
                window.End();
            };
            yield return window.Measure();
            probe.OnUpdate = null;
            Debug.Log($"[perf] playmode-morph-cycle-100-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames, {morph.ApplyCount - applied} blends");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(morph.ApplyCount - applied, Is.GreaterThanOrEqualTo(window.MeasuredFrames));
            window.AssertNoAllocation();
        }
    }
}
