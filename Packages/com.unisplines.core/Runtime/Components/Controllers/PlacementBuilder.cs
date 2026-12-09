using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class PlacementBuilder
    {
        const double Epsilon = 1e-9;
        const double VisibleTolerance = 1e-6;
        const float MinOffsetLengthSq = 1e-12f;
        const float MinBasisLengthSq = 0.9999f;
        const uint GapSalt = 0x5bd1e995u;
        const int Chunk = 64;

        [BurstCompile]
        public static void Build(in NativeSpline spline, [NoAlias] PlacementInput* settings, int count, [NoAlias] float3* custom, [NoAlias] PlacementPose* poses, [NoAlias] float4x4* matrices, out int visible, out float3 min, out float3 max)
        {
            ref var input = ref *settings;
            visible = 0;
            min = new float3(float.MaxValue);
            max = new float3(float.MinValue);
            var step = 0.0;
            var period = 1.0;
            if (input.SpawnMethod == SpawnMethod.Count)
            {
                if (input.Positioning == Positioning.Clip)
                {
                    period = math.max(TotalGap(input, count), input.ClipLength);
                }
                else if (count > 1)
                {
                    step = input.FullLoop ? 1.0 / count : 1.0 / (count - 1);
                    period = count * step;
                }
            }
            var composer = new Composer(input);
            var byDistance = input.SpawnMethod == SpawnMethod.Count && (input.Positioning == Positioning.Clip || input.Uniform);
            var cursor = 0.0;
            var values = stackalloc double[Chunk];
            var edges = stackalloc sbyte[Chunk];
            var shown = stackalloc byte[Chunk];
            var samples = stackalloc CurveSample[Chunk];
            for (var start = 0; start < count; start += Chunk)
            {
                var length = math.min(Chunk, count - start);
                for (var k = 0; k < length; k++)
                {
                    var index = start + k;
                    if (input.SpawnMethod == SpawnMethod.PerPoint)
                    {
                        samples[k] = AtPoint(spline, input, index);
                        edges[k] = 0;
                        shown[k] = 1;
                    }
                    else
                    {
                        shown[k] = (byte)(Locate(input, index, step, period, ref cursor, out values[k], out edges[k]) ? 1 : 0);
                    }
                }
                if (byDistance) spline.EvaluateAtDistance(values, samples, length);
                else if (input.SpawnMethod == SpawnMethod.Count) spline.Evaluate(values, samples, length);
                for (var k = 0; k < length; k++)
                {
                    var index = start + k;
                    ref var sample = ref samples[k];
                    if (input.Modifiers != null && !input.Modifiers->IsEmpty) UserSampleBuilder.Apply(ref sample, ClipPercent(input, sample.Percent, edges[k]), *input.Modifiers);
                    var pose = composer.Compose(input, sample, index, count, custom);
                    var isShown = shown[k] != 0;
                    pose.Visible = isShown;
                    poses[index] = pose;
                    if (matrices == null || !isShown) continue;
                    var matrix = float4x4.TRS(pose.Position, pose.Rotation, pose.Scale);
                    matrices[visible++] = matrix;
                    var center = math.transform(matrix, input.MeshCenter);
                    var extents = math.abs(matrix.c0.xyz) * input.MeshExtents.x + math.abs(matrix.c1.xyz) * input.MeshExtents.y + math.abs(matrix.c2.xyz) * input.MeshExtents.z;
                    min = math.min(min, center - extents);
                    max = math.max(max, center + extents);
                }
            }
        }

        static double ClipPercent(in PlacementInput input, double percent, sbyte edge)
        {
            if (edge < 0) return 0.0;
            if (edge > 0) return 1.0;
            return input.Clip.Clip(percent);
        }

        static double TotalGap(in PlacementInput input, int count)
        {
            var total = 0.0;
            for (var i = 0; i < count; i++) total += Gap(input, i);
            return total;
        }

        static double Gap(in PlacementInput input, int index)
        {
            var random = new Random(math.hash(new uint3(input.Seed, (uint)index, GapSalt)) | 1u);
            return math.max(math.lerp(input.MinDistance, input.MaxDistance, random.NextFloat()), 0f);
        }

        static CurveSample AtPoint(in NativeSpline spline, in PlacementInput input, int index)
        {
            var sample = spline.EvaluateAtPoint(index);
            var offset = input.EvaluateOffset;
            if (math.abs(offset) <= Epsilon) return sample;
            var percent = sample.Percent + offset;
            percent = input.Closed ? percent - math.floor(percent) : math.clamp(percent, 0.0, 1.0);
            spline.Evaluate(percent, out sample);
            return sample;
        }

        static bool Locate(in PlacementInput input, int index, double step, double period, ref double cursor, out double value, out sbyte edge)
        {
            var offset = input.EvaluateOffset;
            if (input.Positioning == Positioning.Clip)
            {
                var distance = cursor + offset * input.ClipLength;
                cursor += Gap(input, index);
                if (period > Epsilon) distance -= math.floor(distance / period) * period;
                var shown = distance <= input.ClipLength + VisibleTolerance * math.max(1.0, input.ClipLength);
                var clamped = math.clamp(distance, 0.0, input.ClipLength);
                edge = (sbyte)(clamped <= 0.0 ? -1 : clamped >= input.ClipLength ? 1 : 0);
                value = input.Origin + clamped;
                return shown;
            }
            var t = index * step + offset;
            if (period > Epsilon) t -= math.floor(t / period) * period;
            var visible = t <= 1.0 + VisibleTolerance;
            t = math.clamp(t, 0.0, 1.0);
            edge = (sbyte)(t <= 0.0 ? -1 : t >= 1.0 ? 1 : 0);
            value = input.Uniform ? input.Origin + t * input.ClipLength : input.Clip.Unclip(t);
            return visible;
        }

        struct Composer
        {
            quaternion _rotation;
            byte _random;
            byte _constantRotation;
            byte _identityRotation;

            public Composer(in PlacementInput input)
            {
                _random = (byte)(input.RandomizeOffset || input.RandomizeRotation || input.RandomizeScale || input.ShellOffset ? 1 : 0);
                _constantRotation = (byte)(!input.RandomizeRotation && input.RotationRule.Kind == RuleKind.None ? 1 : 0);
                _rotation = quaternion.Euler(math.radians(input.Rotation));
                _identityRotation = (byte)(math.all(input.Rotation == float3.zero) ? 1 : 0);
            }

            public PlacementPose Compose(in PlacementInput input, in CurveSample sample, int index, int count, float3* custom)
            {
                float3 offsetBlend = default;
                float3 rotationBlend = default;
                float3 scaleBlend = default;
                var shellAngle = 0f;
                if (_random != 0)
                {
                    var random = new Random(math.hash(new uint2(input.Seed, (uint)index)) | 1u);
                    offsetBlend = random.NextFloat3();
                    rotationBlend = random.NextFloat3();
                    scaleBlend = random.NextFloat3();
                    shellAngle = random.NextFloat() * 2f * math.PI;
                }
                var offset = Resolve(input.OffsetRule, 0, index, count, custom, input.RandomizeOffset ? math.lerp(input.MinOffset, input.MaxOffset, offsetBlend) : input.Offset);
                if (input.ShellOffset)
                {
                    var radius = math.length(offset.xy);
                    offset.xy = new float2(math.cos(shellAngle), math.sin(shellAngle)) * radius;
                }
                var right = math.cross(sample.Up, sample.Forward);
                PlacementPose pose;
                pose.Position = sample.Position + right * offset.x + sample.Up * offset.y + sample.Forward * offset.z;
                var basis = input.ApplyRotation ? Frame(sample, right) : quaternion.identity;
                if (input.RotateByOffset && math.lengthsq(offset.xy) > MinOffsetLengthSq) basis = math.mul(basis, quaternion.RotateZ(math.atan2(-offset.x, offset.y)));
                if (_constantRotation != 0)
                {
                    pose.Rotation = _identityRotation != 0 ? basis : math.mul(basis, _rotation);
                }
                else
                {
                    var euler = Resolve(input.RotationRule, 1, index, count, custom, input.RandomizeRotation ? math.lerp(input.MinRotation, input.MaxRotation, rotationBlend) : input.Rotation);
                    pose.Rotation = math.mul(basis, quaternion.Euler(math.radians(euler)));
                }
                var randomScale = input.UniformScale ? math.lerp(input.MinScale, input.MaxScale, scaleBlend.x) : math.lerp(input.MinScale, input.MaxScale, scaleBlend);
                var scale = Resolve(input.ScaleRule, 2, index, count, custom, input.RandomizeScale ? randomScale : input.Scale);
                pose.Scale = input.ApplyScale ? scale * sample.Size : scale;
                pose.Visible = true;
                return pose;
            }

            static quaternion Frame(in CurveSample sample, float3 right)
            {
                if (math.lengthsq(right) < MinBasisLengthSq) return quaternion.LookRotationSafe(sample.Forward, sample.Up);
                return new quaternion(new float3x3(right, sample.Up, sample.Forward));
            }
        }

        static float3 Resolve(in RuleData rule, int slot, int index, int count, float3* custom, float3 fallback)
        {
            switch (rule.Kind)
            {
                case RuleKind.Custom:
                    return custom != null ? custom[slot * count + index] : fallback;
                case RuleKind.Sine:
                case RuleKind.Spiral:
                    return slot == 0 ? rule.Offset(index, count) : slot == 1 ? rule.Rotation(index, count) : rule.Scale(index, count);
                default:
                    return fallback;
            }
        }
    }
}
