using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class ControlPointTests
    {
        [Test]
        public void ConstructorUsesDefaults()
        {
            var point = new ControlPoint(new float3(1f, 2f, 3f));
            Assert.That(point.Normal, Is.EqualTo(new float3(0f, 1f, 0f)));
            Assert.That(point.Size, Is.EqualTo(1f));
            Assert.That(point.Color, Is.EqualTo(Color.white));
            Assert.That(point.TangentIn, Is.EqualTo(float3.zero));
        }

        [Test]
        public void MirroredNegatesOppositeTangent()
        {
            var point = new ControlPoint(float3.zero) { Mode = TangentMode.Mirrored };
            point.SetTangentOut(new float3(1f, 2f, 0f));
            Assert.That(point.TangentIn, Is.EqualTo(new float3(-1f, -2f, 0f)));
            point.SetTangentIn(new float3(0f, 0f, 3f));
            Assert.That(point.TangentOut, Is.EqualTo(new float3(0f, 0f, -3f)));
        }

        [Test]
        public void FreeKeepsOppositeLength()
        {
            var point = new ControlPoint(float3.zero) { Mode = TangentMode.Free, TangentIn = new float3(-2f, 0f, 0f), TangentOut = new float3(2f, 0f, 0f) };
            point.SetTangentOut(new float3(0f, 5f, 0f));
            Assert.That(math.distance(point.TangentIn, new float3(0f, -2f, 0f)), Is.LessThan(1e-6f));
            point.SetTangentIn(new float3(0f, 0f, 1f));
            Assert.That(math.distance(point.TangentOut, new float3(0f, 0f, -5f)), Is.LessThan(1e-5f));
        }

        [Test]
        public void BrokenLeavesOppositeTangent()
        {
            var point = new ControlPoint(float3.zero) { Mode = TangentMode.Broken, TangentIn = new float3(-2f, 0f, 0f) };
            point.SetTangentOut(new float3(0f, 5f, 0f));
            Assert.That(point.TangentIn, Is.EqualTo(new float3(-2f, 0f, 0f)));
        }

        [Test]
        public void LerpInterpolatesAllFields()
        {
            var a = new ControlPoint(float3.zero) { Size = 0f, Color = Color.black, Mode = TangentMode.Broken };
            var b = new ControlPoint(new float3(2f, 4f, 6f)) { Size = 2f, Color = Color.white, Mode = TangentMode.Free, TangentOut = new float3(2f, 0f, 0f) };
            var mid = ControlPoint.Lerp(a, b, 0.5f);
            Assert.That(mid.Position, Is.EqualTo(new float3(1f, 2f, 3f)));
            Assert.That(mid.Size, Is.EqualTo(1f));
            Assert.That(mid.TangentOut, Is.EqualTo(new float3(1f, 0f, 0f)));
            Assert.That(mid.Color.r, Is.EqualTo(0.5f));
            Assert.That(ControlPoint.Lerp(a, b, 0.25f).Mode, Is.EqualTo(TangentMode.Broken));
            Assert.That(ControlPoint.Lerp(a, b, 0.75f).Mode, Is.EqualTo(TangentMode.Free));
        }

        [Test]
        public void EqualityDetectsEveryField()
        {
            var a = TestSplines.RandomPoints(41, 1)[0];
            var b = a;
            Assert.That(a.Equals(b), Is.True);
            b.Size += 0.001f;
            Assert.That(a.Equals(b), Is.False);
            b = a;
            b.Color.a += 0.001f;
            Assert.That(a.Equals(b), Is.False);
            b = a;
            b.Mode = TangentMode.Free;
            Assert.That(a.Equals(b), Is.False);
            b = a;
            b.Normal.y += 0.001f;
            Assert.That(a.Equals(b), Is.False);
        }

        [Test]
        public unsafe void HotStructsAreSixtyFourBytes()
        {
            Assert.That(sizeof(CubicSegment), Is.EqualTo(64));
            Assert.That(sizeof(SegmentAttributes), Is.EqualTo(64));
        }
    }
}
