using NUnit.Framework;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class BatchEvaluateTests
    {
        static ControlPoint[] DegeneratePoints()
        {
            return new[]
            {
                new ControlPoint(new float3(0f, 0f, 0f)) { Mode = TangentMode.Broken, Normal = new float3(1f, 0f, 0f) },
                new ControlPoint(new float3(2f, 0f, 0f)) { Mode = TangentMode.Broken, TangentOut = new float3(1f, 1f, 0f), Normal = new float3(1f, 0f, 0f) },
                new ControlPoint(new float3(2f, 0f, 0f)) { Mode = TangentMode.Broken, Normal = new float3(0f, 1f, 0f) },
                new ControlPoint(new float3(3f, 2f, 0f)) { Mode = TangentMode.Broken, TangentIn = new float3(0f, -1f, 0f), Normal = new float3(0f, 1f, 0f) },
                new ControlPoint(new float3(3f, 2f, 1f)) { Mode = TangentMode.Broken, Normal = new float3(0f, 0f, 1f) }
            };
        }

        [Test]
        public void DegenerateDirectionsMatchSingle([Values(SplineType.Bezier, SplineType.CatmullRom)] SplineType type, [Values(SampleMode.Parametric, SampleMode.Uniform)] SampleMode mode)
        {
            using var owner = TestSplines.Create(DegeneratePoints(), type, false);
            var spline = owner;
            spline.SampleMode = mode;
            var t = new double[401];
            for (var i = 0; i < t.Length; i++) t[i] = i / 400.0;
            var samples = new CurveSample[t.Length];
            spline.Evaluate(t, samples);
            for (var i = 0; i < t.Length; i++)
            {
                var single = spline.Evaluate(t[i]);
                Assert.That(samples[i].Position, Is.EqualTo(single.Position), $"t={t[i]}");
                Assert.That(samples[i].Forward, Is.EqualTo(single.Forward), $"t={t[i]}");
                Assert.That(samples[i].Up, Is.EqualTo(single.Up), $"t={t[i]}");
                Assert.That(math.abs(math.length(samples[i].Forward) - 1f), Is.LessThan(1e-3f), $"t={t[i]}");
                Assert.That(math.abs(math.length(samples[i].Up) - 1f), Is.LessThan(1e-3f), $"t={t[i]}");
                Assert.That(math.abs(math.dot(samples[i].Up, samples[i].Forward)), Is.LessThan(1e-3f), $"t={t[i]}");
            }
        }
    }
}

