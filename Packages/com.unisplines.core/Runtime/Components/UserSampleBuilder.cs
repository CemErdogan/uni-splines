using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class UserSampleBuilder
    {
        const double MinSpan = 1e-9;

        [BurstCompile]
        public static void Build([NoAlias] BakedSample* baked, [NoAlias] float3* ups, [NoAlias] float4* colors, [NoAlias] double* parameters, int count, in ClipRange clip, [NoAlias] UnsafeList<CurveSample>* output, in ModifierSet modifiers)
        {
            output->Clear();
            if (count == 0) return;
            if (output->Capacity < count + 2) output->SetCapacity(count + 2);
            if (count == 1)
            {
                var single = SampleView.Read(baked, ups, colors, parameters, 0);
                single.Percent = 0.0;
                output->Add(single);
            }
            else
            {
                Extract(baked, ups, colors, parameters, count, clip, output);
            }
            Apply(output->Ptr, output->Length, modifiers);
        }

        [BurstCompile]
        public static void Modify([NoAlias] CurveSample* samples, int count, in ModifierSet modifiers)
        {
            Apply(samples, count, modifiers);
        }

        static void Extract(BakedSample* baked, float3* ups, float4* colors, double* parameters, int count, in ClipRange clip, UnsafeList<CurveSample>* output)
        {
            var from = clip.From;
            var to = clip.To;
            var span = clip.Span;
            var scale = span > MinSpan ? 1.0 / span : 0.0;
            var first = SampleView.Locate(parameters, count, from, out var firstWeight);
            var last = SampleView.Locate(parameters, count, to, out var lastWeight);
            output->Add(Interpolate(baked, ups, colors, parameters, first, firstWeight, 0.0));
            if (!clip.Wraps)
            {
                for (var i = first + 1; i <= last; i++)
                {
                    var parameter = parameters[i];
                    if (parameter <= from || parameter >= to) continue;
                    output->Add(At(baked, ups, colors, parameters, i, (parameter - from) * scale));
                }
            }
            else
            {
                for (var i = first + 1; i < count - 1; i++)
                {
                    var parameter = parameters[i];
                    if (parameter <= from) continue;
                    output->Add(At(baked, ups, colors, parameters, i, (parameter - from) * scale));
                }
                if (from < 1.0 && to > 0.0) output->Add(At(baked, ups, colors, parameters, 0, (1.0 - from) * scale));
                for (var i = 1; i <= last; i++)
                {
                    var parameter = parameters[i];
                    if (parameter >= to) continue;
                    output->Add(At(baked, ups, colors, parameters, i, (parameter + 1.0 - from) * scale));
                }
            }
            output->Add(Interpolate(baked, ups, colors, parameters, last, lastWeight, 1.0));
        }

        static CurveSample Interpolate(BakedSample* baked, float3* ups, float4* colors, double* parameters, int index, float weight, double percent)
        {
            var sample = CurveSample.Lerp(SampleView.Read(baked, ups, colors, parameters, index), SampleView.Read(baked, ups, colors, parameters, index + 1), weight);
            sample.Percent = percent;
            return sample;
        }

        static CurveSample At(BakedSample* baked, float3* ups, float4* colors, double* parameters, int index, double percent)
        {
            var sample = SampleView.Read(baked, ups, colors, parameters, index);
            sample.Percent = percent;
            return sample;
        }

        static void Apply(CurveSample* samples, int count, in ModifierSet modifiers)
        {
            if (modifiers.IsEmpty) return;
            for (var i = 0; i < count; i++) Apply(ref samples[i], samples[i].Percent, modifiers);
        }

        public static void Apply(ref CurveSample sample, double percent, in ModifierSet modifiers)
        {
            for (var k = 0; k < modifiers.RotationCount; k++) Rotate(ref sample, modifiers.Rotations[k], modifiers.Rotations[k].Region.Weight(percent) * modifiers.RotationBlend);
            for (var k = 0; k < modifiers.OffsetCount; k++)
            {
                var weight = modifiers.Offsets[k].Region.Weight(percent) * modifiers.OffsetBlend;
                if (weight <= 0f) continue;
                var offset = modifiers.Offsets[k].Offset * weight;
                sample.Position += math.cross(sample.Up, sample.Forward) * offset.x + sample.Up * offset.y;
            }
            for (var k = 0; k < modifiers.SizeCount; k++)
            {
                var weight = modifiers.Sizes[k].Region.Weight(percent) * modifiers.SizeBlend;
                if (weight > 0f) sample.Size += modifiers.Sizes[k].Size * weight;
            }
            for (var k = 0; k < modifiers.ColorCount; k++)
            {
                var weight = modifiers.Colors[k].Region.Weight(percent) * modifiers.ColorBlend;
                if (weight > 0f) Tint(ref sample, modifiers.Colors[k], weight);
            }
        }

        static void Rotate(ref CurveSample sample, in RotationData key, float weight)
        {
            if (weight <= 0f) return;
            var frame = quaternion.LookRotation(sample.Forward, SplineMath.OrthonormalUp(sample.Forward, sample.Up));
            quaternion target;
            if (key.HasTarget != 0)
            {
                if (!SplineMath.TryNormalize(key.Target - sample.Position, out var direction)) return;
                target = quaternion.LookRotation(direction, SplineMath.OrthonormalUp(direction, sample.Up));
            }
            else
            {
                target = math.mul(frame, quaternion.Euler(math.radians(key.Rotation)));
            }
            var rotation = math.normalize(math.slerp(frame, target, math.saturate(weight)));
            sample.Forward = math.mul(rotation, new float3(0f, 0f, 1f));
            sample.Up = math.mul(rotation, new float3(0f, 1f, 0f));
        }

        static void Tint(ref CurveSample sample, in ColorKey key, float weight)
        {
            var color = new float4(sample.Color.r, sample.Color.g, sample.Color.b, sample.Color.a);
            var tint = new float4(key.Color.r, key.Color.g, key.Color.b, key.Color.a);
            switch (key.Mode)
            {
                case ColorModifierMode.Multiply:
                    color = math.lerp(color, color * tint, weight);
                    break;
                case ColorModifierMode.Add:
                    color += tint * weight;
                    break;
                case ColorModifierMode.Subtract:
                    color -= tint * weight;
                    break;
                default:
                    color = math.lerp(color, tint, weight);
                    break;
            }
            sample.Color = new Color(color.x, color.y, color.z, color.w);
        }
    }
}
