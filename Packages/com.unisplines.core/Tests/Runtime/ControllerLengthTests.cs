using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class ControllerLengthTests
    {
        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        [Test]
        public void LengthFollowsTheClipRange()
        {
            var spline = _scene.Line(10f);
            var length = _scene.Create("Length").AddComponent<SplineLength>();
            length.Spline = spline;
            length.RebuildImmediate();
            Assert.That(length.Length, Is.EqualTo(10f).Within(1e-4f));
            length.SetClipRange(0.25, 0.75);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(5f).Within(1e-4f));
        }

        [Test]
        public void EventsFireOncePerCrossingInTheirDirection()
        {
            var spline = _scene.Line(10f);
            var length = _scene.Create("Length").AddComponent<SplineLength>();
            var growing = new LengthEvent(15f, LengthEventMode.Growing);
            var shrinking = new LengthEvent(5f, LengthEventMode.Shrinking);
            var both = new LengthEvent(12f, LengthEventMode.Both);
            var growCount = 0;
            var shrinkCount = 0;
            var bothCount = 0;
            growing.OnCross.AddListener(() => growCount++);
            shrinking.OnCross.AddListener(() => shrinkCount++);
            both.OnCross.AddListener(() => bothCount++);
            length.Events.Add(growing);
            length.Events.Add(shrinking);
            length.Events.Add(both);
            length.Spline = spline;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(growCount + shrinkCount + bothCount, Is.EqualTo(0));
            spline.SetPointPosition(1, new float3(20f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(20f).Within(1e-3f));
            Assert.That(growCount, Is.EqualTo(1));
            Assert.That(bothCount, Is.EqualTo(1));
            Assert.That(shrinkCount, Is.EqualTo(0));
            spline.SetPointPosition(1, new float3(25f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(growCount, Is.EqualTo(1));
            Assert.That(bothCount, Is.EqualTo(1));
            spline.SetPointPosition(1, new float3(3f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(growCount, Is.EqualTo(1));
            Assert.That(bothCount, Is.EqualTo(2));
            Assert.That(shrinkCount, Is.EqualTo(1));
            spline.SetPointPosition(1, new float3(16f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(growCount, Is.EqualTo(2));
            Assert.That(bothCount, Is.EqualTo(3));
            Assert.That(shrinkCount, Is.EqualTo(1));
        }

        [Test]
        public void MeasuringDoesNotAllocate()
        {
            var spline = _scene.Wave(10);
            var length = _scene.Create("Length").AddComponent<SplineLength>();
            length.Events.Add(new LengthEvent(15f, LengthEventMode.Both));
            length.Spline = spline;
            length.RebuildImmediate();
            var toggle = 0;
            ControllerTestScene.AssertNoAllocation(() =>
            {
                toggle ^= 1;
                spline.SetPointPosition(9, new float3(18f + toggle * 4f, 0f, 0f));
                SplineSystem.Step(UpdateMode.Update);
            });
        }
    }
}
