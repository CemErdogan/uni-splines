using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public unsafe class SampleModifierTests
    {
        NativeArray<OffsetKey> _offsets;
        NativeArray<RotationData> _rotations;
        NativeArray<ColorKey> _colors;
        NativeArray<SizeKey> _sizes;
        NativeArray<CurveSample> _samples;

        [TearDown]
        public void TearDown()
        {
            if (_offsets.IsCreated) _offsets.Dispose();
            if (_rotations.IsCreated) _rotations.Dispose();
            if (_colors.IsCreated) _colors.Dispose();
            if (_sizes.IsCreated) _sizes.Dispose();
            if (_samples.IsCreated) _samples.Dispose();
        }

        static CurveSample Sample(double percent)
        {
            return new CurveSample
            {
                Position = new float3(1f, 2f, 3f),
                Forward = new float3(0f, 0f, 1f),
                Up = new float3(0f, 1f, 0f),
                Size = 1f,
                Color = Color.white,
                Percent = percent
            };
        }

        ModifierSet Set(float offsetBlend = 1f, float rotationBlend = 1f, float colorBlend = 1f, float sizeBlend = 1f)
        {
            return new ModifierSet
            {
                Offsets = _offsets.IsCreated ? (OffsetKey*)_offsets.GetUnsafeReadOnlyPtr() : null,
                OffsetCount = _offsets.IsCreated ? _offsets.Length : 0,
                OffsetBlend = offsetBlend,
                Rotations = _rotations.IsCreated ? (RotationData*)_rotations.GetUnsafeReadOnlyPtr() : null,
                RotationCount = _rotations.IsCreated ? _rotations.Length : 0,
                RotationBlend = rotationBlend,
                Colors = _colors.IsCreated ? (ColorKey*)_colors.GetUnsafeReadOnlyPtr() : null,
                ColorCount = _colors.IsCreated ? _colors.Length : 0,
                ColorBlend = colorBlend,
                Sizes = _sizes.IsCreated ? (SizeKey*)_sizes.GetUnsafeReadOnlyPtr() : null,
                SizeCount = _sizes.IsCreated ? _sizes.Length : 0,
                SizeBlend = sizeBlend
            };
        }

        static CurveSample Modify(CurveSample sample, in ModifierSet set)
        {
            UserSampleBuilder.Modify(&sample, 1, set);
            return sample;
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-4f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        static void AssertColor(Color expected, Color actual, float tolerance = 1e-5f)
        {
            Assert.That(math.distance(new float4(expected.r, expected.g, expected.b, expected.a), new float4(actual.r, actual.g, actual.b, actual.a)), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        [Test]
        public void WeightRampsUpHoldsAndRampsDown()
        {
            var region = new ModifierRegion(0.2, 0.6, 0.25f, 0.75f);
            Assert.That(region.Weight(0.1), Is.EqualTo(0f));
            Assert.That(region.Weight(0.2), Is.EqualTo(0f));
            Assert.That(region.Weight(0.25), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(region.Weight(0.3), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(region.Weight(0.4), Is.EqualTo(1f));
            Assert.That(region.Weight(0.5), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(region.Weight(0.55), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(region.Weight(0.6), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(region.Weight(0.61), Is.EqualTo(0f));
            var previous = 0f;
            for (var i = 0; i <= 50; i++)
            {
                var weight = region.Weight(0.2 + 0.1 * i / 50.0);
                Assert.That(weight, Is.GreaterThanOrEqualTo(previous - 1e-6f));
                previous = weight;
            }
            Assert.That(region.Weight(0.2 + 0.1 * 0.2), Is.EqualTo(0.104f).Within(1e-4f));
        }

        [Test]
        public void BlendScalesTheWeightAndFullInnerRangeIsFlat()
        {
            var half = new ModifierRegion(0.2, 0.6, 0.25f, 0.75f, 0.5f);
            Assert.That(half.Weight(0.4), Is.EqualTo(0.5f));
            Assert.That(half.Weight(0.25), Is.EqualTo(0.25f).Within(1e-5f));
            var flat = new ModifierRegion(0.2, 0.6);
            Assert.That(flat.Weight(0.2), Is.EqualTo(1f));
            Assert.That(flat.Weight(0.6), Is.EqualTo(1f));
            Assert.That(flat.Weight(0.19), Is.EqualTo(0f));
            var point = new ModifierRegion(0.3, 0.3);
            Assert.That(point.Weight(0.3), Is.EqualTo(1f));
            Assert.That(point.Weight(0.31), Is.EqualTo(0f));
        }

        [Test]
        public void RegionsWrapThroughTheSeam()
        {
            var region = new ModifierRegion(0.9, 0.1, 0.25f, 0.75f);
            Assert.That(region.Wraps, Is.True);
            Assert.That(region.Weight(0.5), Is.EqualTo(0f));
            Assert.That(region.Weight(0.85), Is.EqualTo(0f));
            Assert.That(region.Weight(0.925), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(region.Weight(0.95), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(region.Weight(0.0), Is.EqualTo(1f));
            Assert.That(region.Weight(1.0), Is.EqualTo(1f));
            Assert.That(region.Weight(0.05), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(region.Weight(0.075), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(region.Weight(0.15), Is.EqualTo(0f));
        }

        [Test]
        public void OffsetMovesTheSampleInItsRightUpPlane()
        {
            _offsets = new NativeArray<OffsetKey>(new[] { new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(2f, 3f)) }, Allocator.Persistent);
            var result = Modify(Sample(0.5), Set());
            AssertClose(new float3(3f, 5f, 3f), result.Position);
            result = Modify(Sample(0.5), Set(offsetBlend: 0.5f));
            AssertClose(new float3(2f, 3.5f, 3f), result.Position);
            var tilted = Sample(0.5);
            tilted.Forward = math.normalize(new float3(1f, 0f, 1f));
            tilted.Up = new float3(0f, 0f, 0f) + math.normalize(new float3(-1f, 1f, 1f) - tilted.Forward * math.dot(new float3(-1f, 1f, 1f), tilted.Forward));
            result = Modify(tilted, Set());
            var delta = result.Position - tilted.Position;
            Assert.That(math.dot(delta, tilted.Forward), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(math.dot(delta, tilted.Up), Is.EqualTo(3f).Within(1e-5f));
            Assert.That(math.dot(delta, tilted.Right), Is.EqualTo(2f).Within(1e-5f));
        }

        [Test]
        public void RotationKeepsTheFrameOrthonormal()
        {
            _rotations = new NativeArray<RotationData>(new[] { new RotationData { Region = new ModifierRegion(0.0, 1.0), Rotation = new float3(0f, 90f, 0f) } }, Allocator.Persistent);
            var result = Modify(Sample(0.5), Set());
            AssertClose(new float3(1f, 0f, 0f), result.Forward);
            AssertClose(new float3(0f, 1f, 0f), result.Up);
            AssertClose(new float3(1f, 2f, 3f), result.Position);
            var random = new Unity.Mathematics.Random(7);
            for (var i = 0; i < 200; i++)
            {
                _rotations[0] = new RotationData { Region = new ModifierRegion(0.0, 1.0, 0.3f, 0.6f), Rotation = random.NextFloat3(-180f, 180f) };
                var sample = Sample(random.NextDouble());
                sample.Forward = random.NextFloat3Direction();
                sample.Up = math.normalize(math.cross(sample.Forward, random.NextFloat3Direction()));
                result = Modify(sample, Set(rotationBlend: random.NextFloat()));
                Assert.That(math.length(result.Forward), Is.EqualTo(1f).Within(1e-4f));
                Assert.That(math.length(result.Up), Is.EqualTo(1f).Within(1e-4f));
                Assert.That(math.dot(result.Forward, result.Up), Is.EqualTo(0f).Within(1e-4f));
            }
        }

        [Test]
        public void LookAtPointsForwardAtTheTarget()
        {
            var target = new float3(-4f, 10f, 7f);
            _rotations = new NativeArray<RotationData>(new[] { new RotationData { Region = new ModifierRegion(0.0, 1.0), Target = target, HasTarget = 1 } }, Allocator.Persistent);
            var result = Modify(Sample(0.5), Set());
            AssertClose(math.normalize(target - new float3(1f, 2f, 3f)), result.Forward);
            Assert.That(math.dot(result.Forward, result.Up), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(result.Up.y, Is.GreaterThan(0f));
            var half = Modify(Sample(0.5), Set(rotationBlend: 0.5f));
            var full = math.acos(math.dot(new float3(0f, 0f, 1f), result.Forward));
            var partial = math.acos(math.clamp(math.dot(new float3(0f, 0f, 1f), half.Forward), -1f, 1f));
            Assert.That(partial, Is.GreaterThan(full * 0.2f).And.LessThan(full * 0.8f));
            Assert.That(math.dot(half.Forward, half.Up), Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void ColorModesLerpMultiplyAddAndSubtract()
        {
            var tint = new Color(0.2f, 0.4f, 0.6f, 0.8f);
            var start = new Color(0.5f, 0.5f, 0.5f, 1f);
            _colors = new NativeArray<ColorKey>(1, Allocator.Persistent);
            Color Apply(ColorModifierMode mode, float blend)
            {
                _colors[0] = new ColorKey(new ModifierRegion(0.0, 1.0), tint, mode);
                var sample = Sample(0.5);
                sample.Color = start;
                return Modify(sample, Set(colorBlend: blend)).Color;
            }
            AssertColor(tint, Apply(ColorModifierMode.Lerp, 1f));
            AssertColor(new Color(0.35f, 0.45f, 0.55f, 0.9f), Apply(ColorModifierMode.Lerp, 0.5f));
            AssertColor(new Color(0.1f, 0.2f, 0.3f, 0.8f), Apply(ColorModifierMode.Multiply, 1f));
            AssertColor(new Color(0.3f, 0.35f, 0.4f, 0.9f), Apply(ColorModifierMode.Multiply, 0.5f));
            AssertColor(new Color(0.7f, 0.9f, 1.1f, 1.8f), Apply(ColorModifierMode.Add, 1f));
            AssertColor(new Color(0.3f, 0.1f, -0.1f, 0.2f), Apply(ColorModifierMode.Subtract, 1f));
            AssertColor(new Color(0.4f, 0.3f, 0.2f, 0.6f), Apply(ColorModifierMode.Subtract, 0.5f));
        }

        [Test]
        public void SizeAddsAndSubtracts()
        {
            _sizes = new NativeArray<SizeKey>(new[] { new SizeKey(new ModifierRegion(0.0, 0.5), 2f), new SizeKey(new ModifierRegion(0.4, 1.0), -0.75f) }, Allocator.Persistent);
            Assert.That(Modify(Sample(0.2), Set()).Size, Is.EqualTo(3f));
            Assert.That(Modify(Sample(0.45), Set()).Size, Is.EqualTo(2.25f).Within(1e-6f));
            Assert.That(Modify(Sample(0.8), Set()).Size, Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(Modify(Sample(0.8), Set(sizeBlend: 0.5f)).Size, Is.EqualTo(0.625f).Within(1e-6f));
        }

        static float3 Scale(MeshScaleRegion region, double percent)
        {
            fixed (MeshScaleKey* keys = region.Keys) return MeshScaleKey.Blend(keys, region.Keys.Length, region.Blend, percent);
        }

        [Test]
        public void MeshScaleRegionMultipliesWeightedScales()
        {
            var modifier = new MeshScaleRegion();
            Assert.That(Scale(modifier, 0.5), Is.EqualTo(new float3(1f)));
            modifier.Keys = new[] { new MeshScaleKey(new ModifierRegion(0.0, 0.6), new float3(2f, 3f, 1f)), new MeshScaleKey(new ModifierRegion(0.5, 1.0), new float3(0.5f)) };
            Assert.That(Scale(modifier, 0.2), Is.EqualTo(new float3(2f, 3f, 1f)));
            Assert.That(Scale(modifier, 0.55), Is.EqualTo(new float3(1f, 1.5f, 0.5f)));
            Assert.That(Scale(modifier, 0.8), Is.EqualTo(new float3(0.5f)));
            modifier.Blend = 0.5f;
            Assert.That(Scale(modifier, 0.2), Is.EqualTo(new float3(1.5f, 2f, 1f)));
        }

        [Test]
        public void GroupBlendIsClampedAndMarksChange()
        {
            var modifier = new OffsetModifier();
            modifier.Changed = false;
            modifier.Blend = 1f;
            Assert.That(modifier.Changed, Is.False);
            modifier.Blend = 3f;
            Assert.That(modifier.Blend, Is.EqualTo(1f));
            Assert.That(modifier.Changed, Is.False);
            modifier.Blend = 0.25f;
            Assert.That(modifier.Changed, Is.True);
            modifier.Changed = false;
            modifier.Keys = null;
            Assert.That(modifier.Keys.Length, Is.EqualTo(0));
            Assert.That(modifier.Changed, Is.True);
            modifier.Changed = false;
            modifier.SetDirty();
            Assert.That(modifier.Changed, Is.True);
        }

        static float ReferenceWeight(in ModifierRegion region, double percent)
        {
            double start = region.Start;
            double end = region.End;
            var span = end >= start ? end - start : end + 1.0 - start;
            var offset = percent - start;
            if (end < start && offset < 0.0) offset += 1.0;
            if (offset < 0.0 || offset > span) return 0f;
            var t = offset / span;
            double innerStart = Mathf.Clamp01(region.CenterStart);
            double innerEnd = Mathf.Max(Mathf.Clamp01(region.CenterEnd), (float)innerStart);
            double weight = 1.0;
            if (t < innerStart)
            {
                var x = t / innerStart;
                weight = x * x * (3.0 - 2.0 * x);
            }
            else if (t > innerEnd)
            {
                var x = (t - innerEnd) / (1.0 - innerEnd);
                weight = 1.0 - x * x * (3.0 - 2.0 * x);
            }
            return (float)(weight * region.Blend);
        }

        static CurveSample Reference(CurveSample sample, RotationData[] rotations, OffsetKey[] offsets, SizeKey[] sizes, ColorKey[] colors, float blend)
        {
            for (var k = 0; k < rotations.Length; k++)
            {
                var weight = Mathf.Clamp01(ReferenceWeight(rotations[k].Region, sample.Percent) * blend);
                if (weight <= 0f) continue;
                var frame = Quaternion.LookRotation(sample.Forward, sample.Up);
                var target = rotations[k].HasTarget != 0
                    ? Quaternion.LookRotation((Vector3)(rotations[k].Target - sample.Position), sample.Up)
                    : frame * Quaternion.Euler(rotations[k].Rotation);
                var rotation = Quaternion.Slerp(frame, target, weight);
                sample.Forward = rotation * Vector3.forward;
                sample.Up = rotation * Vector3.up;
            }
            for (var k = 0; k < offsets.Length; k++)
            {
                var weight = ReferenceWeight(offsets[k].Region, sample.Percent) * blend;
                Vector3 right = Vector3.Cross(sample.Up, sample.Forward);
                sample.Position += (float3)(right * offsets[k].Offset.x * weight + (Vector3)sample.Up * offsets[k].Offset.y * weight);
            }
            for (var k = 0; k < sizes.Length; k++) sample.Size += sizes[k].Size * ReferenceWeight(sizes[k].Region, sample.Percent) * blend;
            for (var k = 0; k < colors.Length; k++)
            {
                var weight = ReferenceWeight(colors[k].Region, sample.Percent) * blend;
                var tint = colors[k].Color;
                var color = sample.Color;
                switch (colors[k].Mode)
                {
                    case ColorModifierMode.Lerp:
                        color = Color.LerpUnclamped(color, tint, weight);
                        break;
                    case ColorModifierMode.Multiply:
                        color = Color.LerpUnclamped(color, color * tint, weight);
                        break;
                    case ColorModifierMode.Add:
                        color += tint * weight;
                        break;
                    default:
                        color -= tint * weight;
                        break;
                }
                sample.Color = color;
            }
            return sample;
        }

        static ModifierRegion RandomRegion(ref Unity.Mathematics.Random random)
        {
            var start = random.NextDouble();
            var end = random.NextDouble();
            var inner = random.NextFloat();
            return new ModifierRegion(start, end, inner * random.NextFloat(), inner + (1f - inner) * random.NextFloat(), random.NextFloat(0.2f, 1f));
        }

        [Test]
        public void BurstMatchesAPlainReference()
        {
            var random = new Unity.Mathematics.Random(1234);
            var rotations = new RotationData[3];
            var offsets = new OffsetKey[3];
            var sizes = new SizeKey[3];
            var colors = new ColorKey[4];
            for (var k = 0; k < rotations.Length; k++) rotations[k] = new RotationData { Region = RandomRegion(ref random), Rotation = random.NextFloat3(-60f, 60f), Target = random.NextFloat3(-20f, 20f), HasTarget = k == 1 ? 1 : 0 };
            for (var k = 0; k < offsets.Length; k++) offsets[k] = new OffsetKey(RandomRegion(ref random), random.NextFloat2(-3f, 3f));
            for (var k = 0; k < sizes.Length; k++) sizes[k] = new SizeKey(RandomRegion(ref random), random.NextFloat(-1f, 2f));
            for (var k = 0; k < colors.Length; k++) colors[k] = new ColorKey(RandomRegion(ref random), new Color(random.NextFloat(), random.NextFloat(), random.NextFloat(), 1f), (ColorModifierMode)k);
            _rotations = new NativeArray<RotationData>(rotations, Allocator.Persistent);
            _offsets = new NativeArray<OffsetKey>(offsets, Allocator.Persistent);
            _sizes = new NativeArray<SizeKey>(sizes, Allocator.Persistent);
            _colors = new NativeArray<ColorKey>(colors, Allocator.Persistent);
            const float blend = 0.8f;
            var set = Set(blend, blend, blend, blend);
            _samples = new NativeArray<CurveSample>(500, Allocator.Persistent);
            var inputs = new CurveSample[_samples.Length];
            for (var i = 0; i < inputs.Length; i++)
            {
                var forward = random.NextFloat3Direction();
                inputs[i] = new CurveSample
                {
                    Position = random.NextFloat3(-10f, 10f),
                    Forward = forward,
                    Up = math.normalize(math.cross(forward, random.NextFloat3Direction())),
                    Size = random.NextFloat(0.5f, 2f),
                    Color = new Color(random.NextFloat(), random.NextFloat(), random.NextFloat(), 1f),
                    Percent = i / (double)(inputs.Length - 1)
                };
                _samples[i] = inputs[i];
            }
            UserSampleBuilder.Modify((CurveSample*)_samples.GetUnsafePtr(), _samples.Length, set);
            for (var i = 0; i < inputs.Length; i++)
            {
                var expected = Reference(inputs[i], rotations, offsets, sizes, colors, blend);
                var actual = _samples[i];
                AssertClose(expected.Position, actual.Position, 2e-3f);
                AssertClose(expected.Forward, actual.Forward, 2e-3f);
                AssertClose(expected.Up, actual.Up, 2e-3f);
                Assert.That(actual.Size, Is.EqualTo(expected.Size).Within(1e-4f));
                AssertColor(expected.Color, actual.Color, 1e-4f);
                Assert.That(actual.Percent, Is.EqualTo(expected.Percent));
                for (var k = 0; k < offsets.Length; k++) Assert.That(offsets[k].Region.Weight(inputs[i].Percent), Is.EqualTo(ReferenceWeight(offsets[k].Region, inputs[i].Percent)).Within(1e-5f));
            }
        }

        [Test]
        public void EvaluationDoesNotAllocate()
        {
            var region = new ModifierRegion(0.2, 0.6, 0.25f, 0.75f);
            var scale = new MeshScaleRegion { Keys = new[] { new MeshScaleKey(region, new float3(2f)) } };
            _offsets = new NativeArray<OffsetKey>(new[] { new OffsetKey(region, new float2(1f, 1f)) }, Allocator.Persistent);
            _rotations = new NativeArray<RotationData>(new[] { new RotationData { Region = region, Rotation = new float3(10f, 20f, 30f) } }, Allocator.Persistent);
            _colors = new NativeArray<ColorKey>(new[] { new ColorKey(region, Color.red) }, Allocator.Persistent);
            _sizes = new NativeArray<SizeKey>(new[] { new SizeKey(region, 1f) }, Allocator.Persistent);
            _samples = new NativeArray<CurveSample>(64, Allocator.Persistent);
            var set = Set();
            var pointer = (CurveSample*)_samples.GetUnsafePtr();
            NUnit.Framework.TestDelegate weight = () => region.Weight(0.3);
            NUnit.Framework.TestDelegate scaleCall = () =>
            {
                fixed (MeshScaleKey* keys = scale.Keys) MeshScaleKey.Blend(keys, scale.Keys.Length, scale.Blend, 0.3);
            };
            NUnit.Framework.TestDelegate modify = () => UserSampleBuilder.Modify(pointer, 64, set);
            weight();
            scaleCall();
            modify();
            NoAllocation.Assert(weight);
            NoAllocation.Assert(scaleCall);
            NoAllocation.Assert(modify);
        }
    }
}
