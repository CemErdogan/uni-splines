using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SweepRings
    {
        public const float CornerAngle = 20f;
        const float MinMiterCosine = 0.2f;
        const float CurvatureRadiusFraction = 0.9f;
        const float MinStep = 1e-8f;
        const float CornerJumpRatio = 2f;
        const float ClosureDistanceSq = 1e-8f;

        [BurstCompile]
        public static void Build([NoAlias] CurveSample* samples, int count, in SweepSettings settings, [NoAlias] UnsafeList<SweepRing>* rings, out int stripCount)
        {
            rings->Clear();
            stripCount = 0;
            if (count < 2) return;
            if (rings->Capacity < count * 2) rings->SetCapacity(count * 2);
            var cornerCosine = math.cos(math.radians(CornerAngle));
            var uniform = settings.UVMode == UVMode.UniformClip || settings.UVMode == UVMode.UniformClamp;
            var percentScale = settings.UVMode == UVMode.Clamp ? (float)settings.ClipSpan : 1f;
            var distance = 0f;
            var previousDistance = 0f;
            var previousPercent = (float)samples[0].Percent;
            var previousForward = Direction(samples[0]);
            for (var i = 0; i < count; i++)
            {
                ref var sample = ref samples[i];
                var forward = Direction(sample);
                if (i > 0) distance += math.distance(sample.Position, samples[i - 1].Position);
                var nextIndex = math.min(i + 1, count - 1);
                var nextDistance = i + 1 < count ? distance + math.distance(samples[nextIndex].Position, sample.Position) : distance;
                var nextPercent = (float)samples[nextIndex].Percent;
                var speed = 1f;
                if (!uniform)
                {
                    var percentStep = (nextPercent - previousPercent) * percentScale;
                    speed = percentStep > MinStep ? (nextDistance - previousDistance) / percentStep : 0f;
                }
                var up = math.mul(quaternion.AxisAngle(forward, settings.Rotation), SplineMath.OrthonormalUp(forward, sample.Up));
                var ring = new SweepRing
                {
                    Position = sample.Position,
                    Forward = forward,
                    Up = up,
                    Right = math.cross(up, forward),
                    Scale = MeshScaleKey.Blend(settings.ScaleKeys, settings.ScaleKeyCount, settings.ScaleBlend, sample.Percent),
                    Color = new float4(sample.Color.r, sample.Color.g, sample.Color.b, sample.Color.a) * settings.Color,
                    Radius = sample.Size * settings.Size * 0.5f,
                    U = U(settings, sample.Percent, distance),
                    SpeedU = speed,
                    Percent = (float)sample.Percent,
                    Strip = -1
                };
                if (settings.ClampToCurvature) ClampRadius(samples, count, i, cornerCosine, ref ring);
                var corner = settings.DuplicateCorners && i > 0 && IsCorner(samples, i, previousForward, forward, cornerCosine);
                if (corner && i == count - 1)
                {
                    TurnBack(ref ring, previousForward);
                    ring.Strip = stripCount++;
                }
                else if (corner)
                {
                    var incoming = ring;
                    TurnBack(ref incoming, previousForward);
                    if (settings.MiterCorners && SplineMath.TryNormalize(previousForward + forward, out var bisector))
                    {
                        incoming.Miter = Miter(previousForward, bisector);
                        ring.Miter = Miter(forward, bisector);
                        incoming.MiterLimit = MiterLimit(samples, count, i);
                        ring.MiterLimit = incoming.MiterLimit;
                    }
                    incoming.Strip = stripCount++;
                    Shift(ref incoming, settings.Offset);
                    rings->Add(incoming);
                }
                else
                {
                    if (settings.MiterBends && i > 0 && i < count - 1)
                    {
                        ring.Miter = BendMiter(samples, i, forward);
                        ring.MiterLimit = MiterLimit(samples, count, i);
                    }
                    if (i > 0) ring.Strip = stripCount++;
                }
                Shift(ref ring, settings.Offset);
                rings->Add(ring);
                previousForward = forward;
                previousDistance = distance;
                previousPercent = (float)sample.Percent;
            }
            if (settings.DuplicateCorners && settings.MiterCorners) MiterClosure(samples, count, rings, cornerCosine);
        }

        static bool IsCorner(CurveSample* samples, int index, float3 previousForward, float3 forward, float cornerCosine)
        {
            if (math.dot(previousForward, forward) >= cornerCosine) return false;
            if (!SplineMath.TryNormalize(samples[index].Position - samples[index - 1].Position, out var chord)) return true;
            var arriving = math.acos(math.clamp(math.dot(previousForward, chord), -1f, 1f));
            var leaving = math.acos(math.clamp(math.dot(chord, forward), -1f, 1f));
            return leaving > CornerJumpRatio * arriving;
        }

        static void Shift(ref SweepRing ring, float3 offset)
        {
            ring.Position += ring.Right * offset.x + ring.Up * offset.y + ring.Forward * offset.z;
        }

        static void TurnBack(ref SweepRing ring, float3 incoming)
        {
            ring.Up = math.mul(FromTo(ring.Forward, incoming), ring.Up);
            ring.Forward = incoming;
            ring.Right = math.cross(ring.Up, incoming);
        }

        static float MiterLimit(CurveSample* samples, int count, int index)
        {
            var limit = float.MaxValue;
            if (index > 0) limit = math.distance(samples[index].Position, samples[index - 1].Position);
            if (index + 1 < count) limit = math.min(limit, math.distance(samples[index].Position, samples[index + 1].Position));
            return 0.5f * limit;
        }

        static float3 Miter(float3 forward, float3 bisector)
        {
            return bisector / math.max(math.dot(forward, bisector), MinMiterCosine);
        }

        static void MiterClosure(CurveSample* samples, int count, UnsafeList<SweepRing>* rings, float cornerCosine)
        {
            if (count < 3 || math.distancesq(samples[0].Position, samples[count - 1].Position) > ClosureDistanceSq) return;
            ref var first = ref rings->ElementAt(0);
            ref var last = ref rings->ElementAt(rings->Length - 1);
            if (math.dot(first.Forward, last.Forward) >= cornerCosine) return;
            if (!SplineMath.TryNormalize(first.Forward + last.Forward, out var bisector)) return;
            first.Miter = Miter(first.Forward, bisector);
            last.Miter = Miter(last.Forward, bisector);
            var limit = 0.5f * math.min(math.distance(samples[0].Position, samples[1].Position), math.distance(samples[count - 1].Position, samples[count - 2].Position));
            first.MiterLimit = limit;
            last.MiterLimit = limit;
        }

        static float3 Direction(in CurveSample sample)
        {
            return SplineMath.UnitOr(sample.Forward, new float3(0f, 0f, 1f));
        }

        static float U(in SweepSettings settings, double percent, float distance)
        {
            switch (settings.UVMode)
            {
                case UVMode.UniformClip:
                    return distance;
                case UVMode.Clamp:
                    return (float)(settings.ClipFrom + percent * settings.ClipSpan);
                case UVMode.UniformClamp:
                    return settings.OriginDistance + distance;
                default:
                    return (float)percent;
            }
        }

        static void ClampRadius(CurveSample* samples, int count, int index, float cornerCosine, ref SweepRing ring)
        {
            var curvature = 0f;
            if (index > 0) curvature = math.max(curvature, Curvature(samples, index, cornerCosine));
            if (index + 1 < count) curvature = math.max(curvature, Curvature(samples, index + 1, cornerCosine));
            var extent = ring.Radius * math.max(math.abs(ring.Scale.x), math.abs(ring.Scale.y));
            if (curvature * extent <= CurvatureRadiusFraction) return;
            ring.Radius *= CurvatureRadiusFraction / (curvature * extent);
        }

        static float Curvature(CurveSample* samples, int index, float cornerCosine)
        {
            var before = Direction(samples[index - 1]);
            var after = Direction(samples[index]);
            if (IsCorner(samples, index, before, after, cornerCosine)) return 0f;
            var step = math.distance(samples[index].Position, samples[index - 1].Position);
            return step > MinStep ? math.length(after - before) / step : 0f;
        }

        static float3 BendMiter(CurveSample* samples, int index, float3 forward)
        {
            if (!SplineMath.TryNormalize(samples[index].Position - samples[index - 1].Position, out var incoming)) return float3.zero;
            if (!SplineMath.TryNormalize(samples[index + 1].Position - samples[index].Position, out var outgoing)) return float3.zero;
            if (!SplineMath.TryNormalize(incoming + outgoing, out var bisector)) return float3.zero;
            return bisector / math.max(math.dot(forward, bisector), MinMiterCosine);
        }

        static quaternion FromTo(float3 from, float3 to)
        {
            var cosine = math.dot(from, to);
            if (cosine < -0.9999f) return quaternion.AxisAngle(SplineMath.PerpendicularUp(from), math.PI);
            return math.normalize(new quaternion(new float4(math.cross(from, to), 1f + cosine)));
        }
    }
}
