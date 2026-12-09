using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class ControllerLengthLifecycleTests
    {
        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        [Test]
        public void CrossingAfterReEnableFiresOnce()
        {
            var spline = _scene.Line(5f);
            var length = _scene.Create("Length").AddComponent<SplineLength>();
            var crossings = 0;
            var growing = new LengthEvent(6f, LengthEventMode.Growing);
            growing.OnCross.AddListener(() => crossings++);
            length.Events.Add(growing);
            length.Spline = spline;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(5f).Within(1e-4f));
            length.enabled = false;
            length.enabled = true;
            SplineSystem.Step(UpdateMode.Update);
            spline.SetPointPosition(1, new float3(7f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(7f).Within(1e-3f));
            Assert.That(crossings, Is.EqualTo(1));
        }

        [Test]
        public void ChangesWhileDisabledFireNothing()
        {
            var spline = _scene.Line(5f);
            var length = _scene.Create("Length").AddComponent<SplineLength>();
            var crossings = 0;
            var both = new LengthEvent(6f, LengthEventMode.Both);
            both.OnCross.AddListener(() => crossings++);
            length.Events.Add(both);
            length.Spline = spline;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(5f).Within(1e-4f));
            length.enabled = false;
            spline.SetPointPosition(1, new float3(7f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            length.enabled = true;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(7f).Within(1e-3f));
            Assert.That(crossings, Is.EqualTo(0));
            spline.SetPointPosition(1, new float3(8f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(8f).Within(1e-3f));
            Assert.That(crossings, Is.EqualTo(0));
            spline.SetPointPosition(1, new float3(5f, 0f, 0f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(5f).Within(1e-3f));
            Assert.That(crossings, Is.EqualTo(1));
        }

        [Test]
        public void AssigningASplineAfterAnEmptyBuildFiresNothing()
        {
            var length = _scene.Create("Length").AddComponent<SplineLength>();
            var crossings = 0;
            var growing = new LengthEvent(4f, LengthEventMode.Growing);
            var both = new LengthEvent(8f, LengthEventMode.Both);
            growing.OnCross.AddListener(() => crossings++);
            both.OnCross.AddListener(() => crossings++);
            length.Events.Add(growing);
            length.Events.Add(both);
            length.RebuildImmediate();
            Assert.That(length.Length, Is.EqualTo(0f));
            length.Spline = _scene.Line(10f);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(length.Length, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(crossings, Is.EqualTo(0));
        }
    }
}
