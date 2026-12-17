using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class PolylineFitter
    {
        const int MaxResampledPoints = 1 << 16;
        const float MinSegmentLength = 1e-6f;

        [BurstCompile]
        public static void Apply([NoAlias] float3* input, int count, in PolylineFit fit, in float4x4 localToWorld, int conversion, ref PolylineState state, [NoAlias] UnsafeList<ControlPoint>* points, out int applied)
        {
            count = math.max(count, 0);
            if (CanSkip(input, count, fit, localToWorld, conversion, ref state, points))
            {
                applied = 0;
                return;
            }
            state.Input.Resize(count, NativeArrayOptions.UninitializedMemory);
            UnsafeUtility.MemCpy(state.Input.Ptr, input, (long)count * sizeof(float3));
            state.Fit = fit;
            state.Matrix = localToWorld;
            state.Conversion = conversion;
            Resample(input, count, fit.Spacing, points);
            Smooth(points->Ptr, points->Length, fit);
            var seed = state.Seeded != 0 ? state.StartNormal : fit.StartUp;
            Orient(points->Ptr, points->Length, seed);
            if (points->Length > 0)
            {
                state.StartNormal = points->Ptr[0].Normal;
                state.Seeded = 1;
            }
            if (conversion > 0) PointTransform.ToWorld(localToWorld, points->Ptr, points->Length);
            else if (conversion < 0) PointTransform.ToLocal(localToWorld, points->Ptr, points->Length);
            state.Applied.Resize(points->Length, NativeArrayOptions.UninitializedMemory);
            UnsafeUtility.MemCpy(state.Applied.Ptr, points->Ptr, (long)points->Length * sizeof(ControlPoint));
            applied = 1;
        }

        [BurstCompile]
        public static void Slice([NoAlias] float3* input, int count, float from, float to, [NoAlias] UnsafeList<float3>* output)
        {
            output->Clear();
            if (count <= 0) return;
            if (count == 1)
            {
                output->Add(input[0]);
                return;
            }
            var total = 0f;
            for (var i = 1; i < count; i++) total += math.distance(input[i - 1], input[i]);
            from = math.clamp(from, 0f, total);
            to = math.clamp(to, from, total);
            var started = false;
            var start = 0f;
            for (var i = 1; i < count; i++)
            {
                var a = input[i - 1];
                var b = input[i];
                var length = math.distance(a, b);
                var end = start + length;
                if (!started && (from < end || i == count - 1))
                {
                    output->Add(Along(a, b, from - start, length));
                    started = true;
                }
                if (started)
                {
                    if (to <= end || i == count - 1)
                    {
                        output->Add(Along(a, b, to - start, length));
                        return;
                    }
                    output->Add(b);
                }
                start = end;
            }
        }

        static bool CanSkip(float3* input, int count, in PolylineFit fit, in float4x4 localToWorld, int conversion, ref PolylineState state, UnsafeList<ControlPoint>* points)
        {
            if (fit.Tolerance <= 0f || state.Seeded == 0 || state.Input.Length != count) return false;
            if (!SameFit(fit, state.Fit) || conversion != state.Conversion) return false;
            if (conversion != 0 && !SplineMath.Same(localToWorld, state.Matrix)) return false;
            var applied = state.Applied.Length;
            if (points->Length != applied || UnsafeUtility.MemCmp(points->Ptr, state.Applied.Ptr, (long)applied * sizeof(ControlPoint)) != 0) return false;
            var toleranceSq = fit.Tolerance * fit.Tolerance;
            var last = state.Input.Ptr;
            for (var i = 0; i < count; i++)
            {
                if (math.distancesq(input[i], last[i]) > toleranceSq) return false;
            }
            return true;
        }

        static bool SameFit(in PolylineFit a, in PolylineFit b)
        {
            return a.Spacing == b.Spacing
                && a.SmoothPasses == b.SmoothPasses
                && a.Smoothing == b.Smoothing
                && a.PinnedEnds == b.PinnedEnds
                && a.Tolerance == b.Tolerance
                && math.all(a.StartUp == b.StartUp);
        }

        static void Resample(float3* input, int count, float spacing, UnsafeList<ControlPoint>* points)
        {
            var total = 0f;
            for (var i = 1; i < count; i++) total += math.distance(input[i - 1], input[i]);
            if (spacing <= 0f || count < 2)
            {
                points->Resize(count, NativeArrayOptions.UninitializedMemory);
                for (var i = 0; i < count; i++) points->Ptr[i] = Point(input[i]);
                return;
            }
            var spans = (int)math.clamp(math.ceil(total / spacing), 1f, MaxResampledPoints - 1);
            var resampled = spans + 1;
            points->Resize(resampled, NativeArrayOptions.UninitializedMemory);
            var output = points->Ptr;
            output[0] = Point(input[0]);
            output[spans] = Point(input[count - 1]);
            var step = total / spans;
            var segment = 1;
            var segmentStart = 0f;
            var segmentLength = math.distance(input[0], input[1]);
            for (var k = 1; k < spans; k++)
            {
                var target = step * k;
                while (segment < count - 1 && segmentStart + segmentLength < target)
                {
                    segmentStart += segmentLength;
                    segment++;
                    segmentLength = math.distance(input[segment - 1], input[segment]);
                }
                output[k] = Point(Along(input[segment - 1], input[segment], target - segmentStart, segmentLength));
            }
        }

        static ControlPoint Point(float3 position)
        {
            return new ControlPoint
            {
                Position = position,
                Normal = new float3(0f, 1f, 0f),
                Size = 1f,
                Color = new UnityEngine.Color(1f, 1f, 1f, 1f),
                Mode = TangentMode.Mirrored
            };
        }

        static float3 Along(float3 a, float3 b, float distance, float length)
        {
            return length > MinSegmentLength ? math.lerp(a, b, math.saturate(distance / length)) : a;
        }

        static void Smooth(ControlPoint* points, int count, in PolylineFit fit)
        {
            var pinned = math.max(fit.PinnedEnds, 1);
            var amount = math.saturate(fit.Smoothing);
            var passes = math.max(fit.SmoothPasses, 0);
            if (amount <= 0f || count - 2 * pinned <= 0) return;
            for (var pass = 0; pass < passes; pass++)
            {
                var previous = points[pinned - 1].Position;
                for (var i = pinned; i < count - pinned; i++)
                {
                    var current = points[i].Position;
                    var middle = (previous + points[i + 1].Position) * 0.5f;
                    points[i].Position = math.lerp(current, middle, amount);
                    previous = current;
                }
            }
        }

        static void Orient(ControlPoint* points, int count, float3 seed)
        {
            if (count == 0) return;
            var last = count - 1;
            var forward = SplineMath.UnitOr(points[last].Position - points[0].Position, new float3(0f, 0f, 1f));
            forward = Forward(points, 0, last, forward);
            var normal = SplineMath.OrthonormalUp(forward, seed);
            points[0].Normal = normal;
            for (var i = 1; i < count; i++)
            {
                var next = Forward(points, i, last, forward);
                normal = Transport(normal, points[i].Position - points[i - 1].Position, forward, next);
                points[i].Normal = SplineMath.OrthonormalUp(next, normal);
                forward = next;
            }
        }

        static float3 Forward(ControlPoint* points, int index, int last, float3 fallback)
        {
            var delta = points[math.min(index + 1, last)].Position - points[math.max(index - 1, 0)].Position;
            return SplineMath.TryNormalize(delta, out var forward) ? forward : fallback;
        }

        static float3 Transport(float3 normal, float3 chord, float3 fromForward, float3 toForward)
        {
            var chordSq = math.dot(chord, chord);
            if (chordSq > SplineMath.DirectionEpsilonSq)
            {
                var scale = 2f / chordSq;
                normal -= chord * (scale * math.dot(chord, normal));
                fromForward -= chord * (scale * math.dot(chord, fromForward));
            }
            var second = toForward - fromForward;
            var secondSq = math.dot(second, second);
            if (secondSq <= SplineMath.DirectionEpsilonSq) return normal;
            return normal - second * (2f / secondSq * math.dot(second, normal));
        }
    }
}
