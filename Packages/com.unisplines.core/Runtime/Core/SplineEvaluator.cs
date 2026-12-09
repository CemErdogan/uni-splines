using Unity.Burst;
using Unity.Burst.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SplineEvaluator
    {
        const int PlainChunk = 64;

        [BurstCompile]
        public static void Evaluate(SplineData* data, double t, out CurveSample sample)
        {
            sample = Sample(data, t);
        }

        [BurstCompile]
        public static void EvaluatePosition(SplineData* data, double t, out float3 position)
        {
            position = Position(data, t);
        }

        [BurstCompile]
        public static void EvaluateAtPoint(SplineData* data, int pointIndex, out CurveSample sample)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0)
            {
                sample = SinglePointSample(data);
                return;
            }
            LocatePoint(data, pointIndex, segmentCount, out var segment, out var u);
            var distance = data->Distances.Ptr[u > 0f ? segment + 1 : segment];
            sample = SegmentSample(data, data->WorldSpace, segment, u, SplineLocator.PercentOf(data, distance, segmentCount, segment, u));
        }

        [BurstCompile]
        public static void EvaluatePositionAtPoint(SplineData* data, int pointIndex, out float3 position)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0)
            {
                position = Position(data, 0.0);
                return;
            }
            LocatePoint(data, pointIndex, segmentCount, out var segment, out var u);
            position = SegmentPosition(data, segment, u);
        }

        static void LocatePoint(SplineData* data, int pointIndex, int segmentCount, out int segment, out float u)
        {
            if (data->Closed)
            {
                segment = SplineMath.Wrap(pointIndex, segmentCount);
                u = 0f;
            }
            else if (pointIndex >= segmentCount)
            {
                segment = segmentCount - 1;
                u = 1f;
            }
            else
            {
                segment = math.max(pointIndex, 0);
                u = 0f;
            }
        }

        [BurstCompile]
        public static void EvaluateBatch(SplineData* data, [NoAlias] double* t, [NoAlias] CurveSample* samples, int count)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0 || !IsPlain(data))
            {
                for (var i = 0; i < count; i++) samples[i] = Sample(data, t[i]);
                return;
            }
            if (data->SampleMode == SampleMode.Uniform) PlainBatch(data, t, samples, count, segmentCount, true);
            else PlainBatch(data, t, samples, count, segmentCount, false);
        }

        static void PlainBatch(SplineData* data, [NoAlias] double* t, [NoAlias] CurveSample* samples, int count, int segmentCount, bool uniform)
        {
            var space = data->WorldSpace;
            for (var start = 0; start < count; start += PlainChunk)
            {
                var end = math.min(start + PlainChunk, count);
                var degenerate = false;
                for (var i = start; i < end; i++)
                {
                    var percent = PlainLocate(data, t[i], segmentCount, uniform, out var segment, out var u);
                    samples[i] = DirectSample(space, segment, u, percent, out var bad);
                    degenerate |= bad;
                }
                if (!degenerate) continue;
                for (var i = start; i < end; i++)
                {
                    var percent = PlainLocate(data, t[i], segmentCount, uniform, out var segment, out var u);
                    samples[i] = PlainSample(space, segment, u, percent);
                }
            }
        }

        static double PlainLocate(SplineData* data, double t, int segmentCount, bool uniform, out int segment, out float u)
        {
            if (uniform) return SplineLocator.Locate(data, t, segmentCount, out segment, out u);
            var percent = SplineLocator.WrapPercent(data, t);
            SplineLocator.LocateParametric(percent, segmentCount, out segment, out u);
            return percent;
        }

        [BurstCompile]
        public static void EvaluatePositionBatch(SplineData* data, [NoAlias] double* t, [NoAlias] float3* positions, int count)
        {
            for (var i = 0; i < count; i++) positions[i] = Position(data, t[i]);
        }

        [BurstCompile]
        public static void EvaluateAtDistanceBatch(SplineData* data, [NoAlias] double* distances, [NoAlias] CurveSample* samples, int count)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0 || SplineLocator.TotalLength(data) <= 0.0)
            {
                for (var i = 0; i < count; i++) samples[i] = Sample(data, 0.0);
                return;
            }
            var total = SplineLocator.TotalLength(data);
            var space = data->WorldSpace;
            for (var i = 0; i < count; i++)
            {
                var distance = SplineLocator.WrapDistance(data, distances[i], total);
                SplineLocator.LocateDistance(data, distance, segmentCount, out var segment, out var u);
                samples[i] = SegmentSample(data, space, segment, u, SplineLocator.PercentOf(data, distance, segmentCount, segment, u));
            }
        }

        [BurstCompile]
        public static void EvaluateUniformBatch(SplineData* data, double from, double to, [NoAlias] CurveSample* samples, int count)
        {
            var segmentCount = data->Segments.Length;
            var total = segmentCount == 0 ? 0.0 : SplineLocator.TotalLength(data);
            var step = count > 1 ? 1.0 / (count - 1) : 0.0;
            if (total <= 0.0)
            {
                for (var i = 0; i < count; i++) samples[i] = Sample(data, math.lerp(from, to, i * step));
                return;
            }
            var start = SplineLocator.DistanceAtPercent(data, from, segmentCount);
            var end = SplineLocator.DistanceAtPercent(data, to, segmentCount);
            var space = data->WorldSpace;
            for (var i = 0; i < count; i++)
            {
                var distance = SplineLocator.WrapDistance(data, math.lerp(start, end, i * step), total);
                SplineLocator.LocateDistance(data, distance, segmentCount, out var segment, out var u);
                samples[i] = SegmentSample(data, space, segment, u, SplineLocator.PercentOf(data, distance, segmentCount, segment, u));
            }
        }

        [BurstCompile]
        public static void EvaluatePositionAtDistanceBatch(SplineData* data, [NoAlias] double* distances, [NoAlias] float3* positions, int count)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0 || SplineLocator.TotalLength(data) <= 0.0)
            {
                for (var i = 0; i < count; i++) positions[i] = Position(data, 0.0);
                return;
            }
            var total = SplineLocator.TotalLength(data);
            for (var i = 0; i < count; i++)
            {
                SplineLocator.LocateDistance(data, SplineLocator.WrapDistance(data, distances[i], total), segmentCount, out var segment, out var u);
                positions[i] = SegmentPosition(data, segment, u);
            }
        }

        public static CurveSample Sample(SplineData* data, double t)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0) return SinglePointSample(data);
            var percent = SplineLocator.Locate(data, t, segmentCount, out var segment, out var u);
            return SegmentSample(data, data->WorldSpace, segment, u, percent);
        }

        public static float3 Position(SplineData* data, double t)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0) return data->RigidPoint(data->Points.Length == 0 ? float3.zero : data->ToShape(data->Points.Ptr[0].Position));
            SplineLocator.Locate(data, t, segmentCount, out var segment, out var u);
            return SegmentPosition(data, segment, u);
        }

        static float3 SegmentPosition(SplineData* data, int segment, float u)
        {
            ref var c = ref data->WorldSegments[segment];
            return (math.mad(c.C1, u, c.C0) + math.mad(c.C3, u, c.C2) * (u * u)).xyz;
        }

        static bool IsPlain(SplineData* data)
        {
            return !data->Is2D
                && data->FrameMode == FrameMode.Interpolated
                && data->ValueEase.Length < 2
                && data->NormalEase.Length < 2
                && !(data->Type == SplineType.Linear && data->LinearAverageDirection);
        }

        static CurveSample PlainSample(in EvaluationSpace space, int segment, float u, double percent)
        {
            var sample = DirectSample(space, segment, u, percent, out var degenerate);
            return degenerate ? RobustSample(space, segment, u, percent) : sample;
        }

        static CurveSample DirectSample(in EvaluationSpace space, int segment, float u, double percent, out bool degenerate)
        {
            ref var c = ref space.Segments[segment];
            ref var attributes = ref space.Attributes[segment];
            var u2 = u * u;
            var position = math.mad(c.C1, u, c.C0) + math.mad(c.C3, u, c.C2) * u2;
            var derivative = (math.mad(c.C2, 2f * u, c.C1) + c.C3 * (3f * u2)).xyz;
            var derivativeSq = math.dot(derivative, derivative);
            var forward = derivative * math.rsqrt(derivativeSq);
            var upHint = math.lerp(attributes.StartNormal, attributes.EndNormal, u);
            var upDirection = upHint - forward * math.dot(upHint, forward);
            var upSq = math.dot(upDirection, upDirection);
            degenerate = derivativeSq < space.DirectionThresholds[segment] | upSq < SplineMath.DirectionEpsilonSq;
            var color = math.lerp(attributes.StartColor, attributes.EndColor, u);
            return new CurveSample
            {
                Position = position.xyz,
                Forward = forward,
                Up = upDirection * math.rsqrt(upSq),
                Size = math.lerp(attributes.StartSize, attributes.EndSize, u),
                Color = new Color(color.x, color.y, color.z, color.w),
                Percent = percent
            };
        }

        static CurveSample RobustSample(in EvaluationSpace space, int segment, float u, double percent)
        {
            ref var c = ref space.Segments[segment];
            ref var attributes = ref space.Attributes[segment];
            var u2 = u * u;
            var position = math.mad(c.C1, u, c.C0) + math.mad(c.C3, u, c.C2) * u2;
            var forward = CurveForward(space, segment, c, u, u2);
            var color = math.lerp(attributes.StartColor, attributes.EndColor, u);
            return new CurveSample
            {
                Position = position.xyz,
                Forward = forward,
                Up = SplineMath.OrthonormalUp(forward, math.lerp(attributes.StartNormal, attributes.EndNormal, u)),
                Size = math.lerp(attributes.StartSize, attributes.EndSize, u),
                Color = new Color(color.x, color.y, color.z, color.w),
                Percent = percent
            };
        }

        public static CurveSample SegmentSample(SplineData* data, in EvaluationSpace space, int segment, float u, double percent)
        {
            if (IsPlain(data)) return PlainSample(space, segment, u, percent);
            ref var c = ref space.Segments[segment];
            ref var attributes = ref space.Attributes[segment];
            var u2 = u * u;
            var position = math.mad(c.C1, u, c.C0) + math.mad(c.C3, u, c.C2) * u2;
            var forward = data->Type == SplineType.Linear && data->LinearAverageDirection
                ? AveragedLinearForward(data, space, segment, u)
                : CurveForward(space, segment, c, u, u2);
            var valueBlend = SplineMath.Ease(data->ValueEase, u);
            var color = math.lerp(attributes.StartColor, attributes.EndColor, valueBlend);
            float3 up;
            if (data->Is2D)
            {
                up = space.PlaneUp;
            }
            else if (Hint.Unlikely(data->FrameMode == FrameMode.MinimalTwist))
            {
                up = FrameTransport.Up(data, space, segment, u, forward);
            }
            else
            {
                var normalBlend = SplineMath.Ease(data->NormalEase, u);
                up = SplineMath.OrthonormalUp(forward, math.lerp(attributes.StartNormal, attributes.EndNormal, normalBlend));
            }
            return new CurveSample
            {
                Position = position.xyz,
                Forward = forward,
                Up = up,
                Size = math.lerp(attributes.StartSize, attributes.EndSize, valueBlend),
                Color = new Color(color.x, color.y, color.z, color.w),
                Percent = percent
            };
        }

        public static float3 Forward(SplineData* data, in EvaluationSpace space, int segment, float u)
        {
            return data->Type == SplineType.Linear && data->LinearAverageDirection
                ? AveragedLinearForward(data, space, segment, u)
                : CurveForward(space, segment, space.Segments[segment], u, u * u);
        }

        static float3 CurveForward(in EvaluationSpace space, int segment, in CubicSegment c, float u, float u2)
        {
            var thresholdSq = space.DirectionThresholds[segment];
            var derivative = math.mad(c.C2, 2f * u, c.C1) + c.C3 * (3f * u2);
            if (SplineMath.TryNormalize(derivative.xyz, thresholdSq, out var forward)) return forward;
            var secondDerivative = math.mad(c.C3, 6f * u, 2f * c.C2);
            if (u > 0.5f) secondDerivative = -secondDerivative;
            if (SplineMath.TryNormalize(secondDerivative.xyz, thresholdSq, out forward)) return forward;
            if (SplineMath.TryNormalize((c.C1 + c.C2 + c.C3).xyz, out forward)) return forward;
            return space.FallbackForward;
        }

        static float3 AveragedLinearForward(SplineData* data, in EvaluationSpace space, int segment, float u)
        {
            var segments = space.Segments;
            var segmentCount = data->Segments.Length;
            SplineMath.TryNormalize(segments[segment].C1.xyz, out var direction);
            var startDirection = direction;
            var endDirection = direction;
            if (data->Closed || segment > 0)
            {
                SplineMath.TryNormalize(segments[SplineMath.Wrap(segment - 1, segmentCount)].C1.xyz, out var incoming);
                startDirection = direction + incoming;
            }
            if (data->Closed || segment < segmentCount - 1)
            {
                SplineMath.TryNormalize(segments[SplineMath.Wrap(segment + 1, segmentCount)].C1.xyz, out var outgoing);
                endDirection = direction + outgoing;
            }
            SplineMath.TryNormalize(startDirection, out startDirection);
            SplineMath.TryNormalize(endDirection, out endDirection);
            if (SplineMath.TryNormalize(math.lerp(startDirection, endDirection, u), out var forward)) return forward;
            if (SplineMath.TryNormalize(direction, out forward)) return forward;
            return space.FallbackForward;
        }

        static CurveSample SinglePointSample(SplineData* data)
        {
            var point = data->Points.Length == 0 ? new ControlPoint(float3.zero) : data->Points.Ptr[0];
            var forward = data->WorldFallbackForward;
            return new CurveSample
            {
                Position = data->RigidPoint(data->ToShape(point.Position)),
                Forward = forward,
                Up = data->Is2D ? data->WorldPlaneUp : SplineMath.OrthonormalUp(forward, data->RigidVector(data->ShapeNormal(point.Normal))),
                Size = point.Size * data->Transform.SizeScale,
                Color = point.Color,
                Percent = 0.0
            };
        }
    }
}
