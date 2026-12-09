using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class ControllerMathTests
    {
        static ControlPoint[] Ring(int count, float radius, bool vertical)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2f * math.PI / count;
                var position = vertical ? new float3(math.cos(angle), math.sin(angle), 0f) * radius : new float3(math.cos(angle), 0f, math.sin(angle)) * radius;
                points[i] = new ControlPoint(position)
                {
                    TangentIn = new float3(0.1f * i, 0f, 0.2f),
                    TangentOut = new float3(-0.1f * i, 0f, -0.2f),
                    Size = 1f + i,
                    Color = new Color(0.1f * i, 0.5f, 1f, 1f)
                };
            }
            return points;
        }

        static ControlPoint[] Blend(ControlPoint[][] channels, float[] weights, MorphInterpolation[] modes)
        {
            var count = channels[0].Length;
            var packed = new NativeArray<ControlPoint>(count * channels.Length, Allocator.Temp);
            for (var c = 0; c < channels.Length; c++)
            {
                for (var p = 0; p < count; p++) packed[c * count + p] = channels[c][p];
            }
            var weightArray = new NativeArray<float>(weights, Allocator.Temp);
            var modeArray = new NativeArray<int>(modes.Length, Allocator.Temp);
            for (var i = 0; i < modes.Length; i++) modeArray[i] = (int)modes[i];
            var output = new NativeArray<ControlPoint>(count, Allocator.Temp);
            MorphBlender.Blend((ControlPoint*)packed.GetUnsafePtr(), count, channels.Length - 1, (float*)weightArray.GetUnsafePtr(), (int*)modeArray.GetUnsafePtr(), (ControlPoint*)output.GetUnsafePtr());
            var result = output.ToArray();
            packed.Dispose();
            weightArray.Dispose();
            modeArray.Dispose();
            output.Dispose();
            return result;
        }

        [Test]
        public void MorphWeightsZeroAndOneReproduceShapesExactly([Values] MorphInterpolation mode)
        {
            var basis = Ring(8, 3f, false);
            var first = TestSplines.RandomPoints(3, 8);
            var second = TestSplines.RandomPoints(4, 8);
            var channels = new[] { basis, first, second };
            var modes = new[] { mode, mode };
            var none = Blend(channels, new[] { 0f, 0f }, modes);
            var full = Blend(channels, new[] { 1f, 0f }, modes);
            var last = Blend(channels, new[] { 0f, 1f }, modes);
            for (var i = 0; i < 8; i++)
            {
                Assert.That(none[i].Equals(basis[i]), Is.True);
                Assert.That(full[i].Equals(first[i]), Is.True);
                Assert.That(last[i].Equals(second[i]), Is.True);
            }
        }

        [Test]
        public void LinearMidpointAveragesPoints()
        {
            var basis = Ring(6, 2f, false);
            var target = TestSplines.RandomPoints(9, 6);
            var result = Blend(new[] { basis, target }, new[] { 0.5f }, new[] { MorphInterpolation.Linear });
            for (var i = 0; i < 6; i++)
            {
                Assert.That(math.distance(result[i].Position, (basis[i].Position + target[i].Position) * 0.5f), Is.LessThan(1e-5f));
                Assert.That(math.distance(result[i].TangentOut, (basis[i].TangentOut + target[i].TangentOut) * 0.5f), Is.LessThan(1e-5f));
                Assert.That(result[i].Size, Is.EqualTo((basis[i].Size + target[i].Size) * 0.5f).Within(1e-5f));
                Assert.That(result[i].Color.g, Is.EqualTo((basis[i].Color.g + target[i].Color.g) * 0.5f).Within(1e-5f));
                Assert.That(math.length(result[i].Normal), Is.EqualTo(1f).Within(1e-4f));
            }
        }

        [Test]
        public void TwoChannelsAddTheirDeltas()
        {
            var basis = Ring(5, 2f, false);
            var first = Ring(5, 2f, false);
            var second = Ring(5, 2f, false);
            for (var i = 0; i < 5; i++)
            {
                first[i].Position += new float3(2f, 0f, 0f);
                second[i].Position += new float3(0f, 4f, 0f);
            }
            var result = Blend(new[] { basis, first, second }, new[] { 0.5f, 0.25f }, new[] { MorphInterpolation.Linear, MorphInterpolation.Linear });
            for (var i = 0; i < 5; i++) Assert.That(math.distance(result[i].Position, basis[i].Position + new float3(1f, 1f, 0f)), Is.LessThan(1e-5f));
        }

        [Test]
        public void SphericalKeepsDistanceFromCentre([Values(0.25f, 0.5f, 0.8f)] float weight)
        {
            var basis = Ring(12, 4f, false);
            var target = Ring(12, 4f, true);
            var spherical = Blend(new[] { basis, target }, new[] { weight }, new[] { MorphInterpolation.Spherical });
            var linear = Blend(new[] { basis, target }, new[] { weight }, new[] { MorphInterpolation.Linear });
            var shrunk = false;
            for (var i = 0; i < 12; i++)
            {
                Assert.That(math.length(spherical[i].Position), Is.EqualTo(4f).Within(1e-3f));
                if (math.length(linear[i].Position) < 3.9f) shrunk = true;
            }
            Assert.That(shrunk, Is.True);
        }

        [Test]
        public void SineAndSpiralRulesFollowTheirFormulas()
        {
            var sine = new RuleData { Kind = RuleKind.Sine, Axis = new float3(0f, 1f, 0f), Amplitude = 2f, Frequency = 1f, Phase = 0f };
            Assert.That(sine.Offset(0, 5).y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(sine.Offset(1, 5).y, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(sine.Offset(3, 5).y, Is.EqualTo(-2f).Within(1e-5f));
            Assert.That(sine.Scale(1, 5).y, Is.EqualTo(3f).Within(1e-5f));
            Assert.That(sine.Rotation(1, 5).y, Is.EqualTo(2f).Within(1e-5f));
            var spiral = new RuleData { Kind = RuleKind.Spiral, Amplitude = 1.5f, Frequency = 2f, Phase = 0.1f };
            for (var i = 0; i < 9; i++)
            {
                var offset = spiral.Offset(i, 9);
                Assert.That(math.length(offset.xy), Is.EqualTo(1.5f).Within(1e-5f));
                Assert.That(offset.z, Is.EqualTo(0f));
            }
            Assert.That(spiral.Rotation(0, 9).z, Is.EqualTo(36f).Within(1e-3f));
        }

        [Test]
        public void ParticlePathInterpolatesByDistance()
        {
            var samples = new NativeArray<CurveSample>(3, Allocator.Temp);
            samples[0] = new CurveSample { Position = new float3(0f, 0f, 0f), Forward = new float3(1f, 0f, 0f), Up = new float3(0f, 1f, 0f), Size = 1f, Color = Color.white };
            samples[1] = new CurveSample { Position = new float3(1f, 0f, 0f), Forward = new float3(1f, 0f, 0f), Up = new float3(0f, 1f, 0f), Size = 2f, Color = Color.white };
            samples[2] = new CurveSample { Position = new float3(4f, 0f, 0f), Forward = new float3(1f, 0f, 0f), Up = new float3(0f, 1f, 0f), Size = 3f, Color = Color.black };
            var path = new NativeArray<ParticlePathPoint>(3, Allocator.Temp);
            ParticlePath.Fill((CurveSample*)samples.GetUnsafePtr(), 3, (ParticlePathPoint*)path.GetUnsafePtr(), out var length);
            Assert.That(length, Is.EqualTo(4f).Within(1e-6f));
            var middle = ParticlePath.At((ParticlePathPoint*)path.GetUnsafePtr(), 3, length, 0.5f);
            Assert.That(middle.Position.x, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(middle.Size, Is.EqualTo(2f + 1f / 3f).Within(1e-5f));
            Assert.That(ParticlePath.At((ParticlePathPoint*)path.GetUnsafePtr(), 3, length, 1f).Position.x, Is.EqualTo(4f).Within(1e-5f));
            Assert.That(ParticlePath.At((ParticlePathPoint*)path.GetUnsafePtr(), 3, length, 0f).Position.x, Is.EqualTo(0f).Within(1e-5f));
            samples.Dispose();
            path.Dispose();
        }
    }
}
