using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    static unsafe class SampleBaker
    {
        public static void Update(SplineData* data, int segmentCount, bool all, int first, int last, int lowest, bool rigidChanged)
        {
            if (segmentCount == 0)
            {
                Resize(data, 0, 0);
                return;
            }
            var segmentsChanged = last >= first;
            if (all || !IsComplete(data, segmentCount) || segmentsChanged && data->SampleMode == SampleMode.Uniform)
            {
                BakeAll(data, segmentCount);
                return;
            }
            if (rigidChanged) TransformAll(data);
            if (!segmentsChanged) return;
            if (data->SampleMode == SampleMode.Adaptive || data->SampleCountChanged) Relayout(data, first, last, segmentCount);
            if (data->SampleCountChanged) UpdateParameters(data, segmentCount);
            BakeRange(data, first, last, lowest, segmentCount);
        }

        public static int AdaptiveCount(in CubicSegment segment, float angleDegrees, int sampleRate)
        {
            var c1 = segment.C1.xyz;
            var c2 = segment.C2.xyz;
            var first = c1 / 3f;
            var second = (c1 + c2) / 3f;
            var third = c1 / 3f + c2 * (2f / 3f) + segment.C3.xyz;
            var scaleSq = math.max(math.lengthsq(first), math.max(math.lengthsq(second), math.lengthsq(third)));
            var thresholdSq = math.max(scaleSq * SplineMath.RelativeDegenerateSq, SplineMath.DirectionEpsilonSq);
            var angle = 0f;
            var previous = first;
            var hasPrevious = math.lengthsq(first) >= thresholdSq;
            if (math.lengthsq(second) >= thresholdSq)
            {
                if (hasPrevious) angle += Angle(previous, second);
                previous = second;
                hasPrevious = true;
            }
            if (math.lengthsq(third) >= thresholdSq && hasPrevious) angle += Angle(previous, third);
            return math.clamp((int)math.ceil(angle / math.radians(angleDegrees)), 1, sampleRate);
        }

        static float Angle(float3 a, float3 b)
        {
            return math.atan2(math.length(math.cross(a, b)), math.dot(a, b));
        }

        static bool IsComplete(SplineData* data, int segmentCount)
        {
            var count = data->Samples.Length;
            return count > 0
                && data->SegmentSampleStarts.Length == segmentCount + 1
                && data->SegmentSampleStarts.Ptr[segmentCount] == count - 1;
        }

        static int SegmentIntervals(SplineData* data, int segment)
        {
            if (data->SampleMode != SampleMode.Adaptive) return data->SampleRate;
            return AdaptiveCount(data->Segments.Ptr[segment], data->AdaptiveAngle, data->SampleRate);
        }

        static void UpdateParameters(SplineData* data, int segmentCount)
        {
            var starts = data->SegmentSampleStarts.Ptr;
            var parameters = data->SampleParameters.Ptr;
            for (var segment = 0; segment < segmentCount; segment++) WriteParameters(parameters, starts[segment], starts[segment + 1] - starts[segment], segment, segmentCount);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void WriteParameters(double* parameters, int start, int count, int segment, int segmentCount)
        {
            for (var k = 0; k < count; k++) parameters[start + k] = (segment + (double)k / count) / segmentCount;
        }

        static void Relayout(SplineData* data, int first, int last, int segmentCount)
        {
            var starts = data->SegmentSampleStarts.Ptr;
            var changed = false;
            var delta = 0;
            var leadingDelta = 0;
            var wrapped = first < 0 || last >= segmentCount;
            var wrappedLast = SplineMath.Wrap(last, segmentCount);
            for (var k = first; k <= last; k++)
            {
                var segment = SplineMath.Wrap(k, segmentCount);
                var change = SegmentIntervals(data, segment) - (starts[segment + 1] - starts[segment]);
                changed |= change != 0;
                delta += change;
                if (segment <= wrappedLast) leadingDelta += change;
            }
            if (!changed) return;
            var runStart = wrapped ? wrappedLast + 1 : last + 1;
            var runEnd = wrapped ? SplineMath.Wrap(first, segmentCount) - 1 : segmentCount - 1;
            var shift = wrapped ? leadingDelta : delta;
            var oldCount = data->Samples.Length;
            var newCount = oldCount + delta;
            if (newCount > oldCount) Resize(data, newCount, segmentCount);
            if (runStart <= runEnd && shift != 0) MoveSamples(data, starts[runStart], starts[runEnd + 1], shift);
            if (newCount < oldCount) Resize(data, newCount, segmentCount);
            var oldStart = starts[0];
            for (var segment = 0; segment < segmentCount; segment++)
            {
                var oldNext = starts[segment + 1];
                var affected = wrapped ? segment >= SplineMath.Wrap(first, segmentCount) || segment <= wrappedLast : segment >= first && segment <= last;
                starts[segment + 1] = starts[segment] + (affected ? SegmentIntervals(data, segment) : oldNext - oldStart);
                oldStart = oldNext;
            }
        }

        static void MoveSamples(SplineData* data, int from, int to, int shift)
        {
            var count = to - from;
            Move(data->Samples.Ptr, from, shift, count);
            Move(data->SampleUps.Ptr, from, shift, count);
            Move(data->SampleColors.Ptr, from, shift, count);
            Move(data->SampleParameters.Ptr, from, shift, count);
            Move(data->SampleLocalDistances.Ptr, from, shift, count);
            if (data->Transform.RigidIsIdentity) return;
            Move(data->RigidSamples.Ptr, from, shift, count);
            Move(data->RigidSampleUps.Ptr, from, shift, count);
        }

        static void Move<T>(T* values, int from, int shift, int count) where T : unmanaged
        {
            UnsafeUtility.MemMove(values + from + shift, values + from, (long)count * sizeof(T));
        }

        static void Resize(SplineData* data, int count, int segmentCount)
        {
            data->Samples.Resize(count, NativeArrayOptions.UninitializedMemory);
            data->SampleUps.Resize(count, NativeArrayOptions.UninitializedMemory);
            data->SampleColors.Resize(count, NativeArrayOptions.UninitializedMemory);
            data->SampleParameters.Resize(count, NativeArrayOptions.UninitializedMemory);
            data->SampleLocalDistances.Resize(count, NativeArrayOptions.UninitializedMemory);
            data->SegmentSampleStarts.Resize(count == 0 ? 0 : segmentCount + 1, NativeArrayOptions.UninitializedMemory);
            var rigidCount = data->Transform.RigidIsIdentity ? 0 : count;
            data->RigidSamples.Resize(rigidCount, NativeArrayOptions.UninitializedMemory);
            data->RigidSampleUps.Resize(rigidCount, NativeArrayOptions.UninitializedMemory);
        }

        static void BakeAll(SplineData* data, int segmentCount)
        {
            if (data->SampleMode == SampleMode.Uniform)
            {
                var uniformCount = segmentCount * data->SampleRate + 1;
                Resize(data, uniformCount, segmentCount);
                BakeUniform(data, segmentCount, uniformCount);
                TransformAll(data);
                return;
            }
            data->SegmentSampleStarts.Resize(segmentCount + 1, NativeArrayOptions.UninitializedMemory);
            var starts = data->SegmentSampleStarts.Ptr;
            starts[0] = 0;
            for (var segment = 0; segment < segmentCount; segment++)
            {
                starts[segment + 1] = starts[segment] + SegmentIntervals(data, segment);
            }
            Resize(data, starts[segmentCount] + 1, segmentCount);
            for (var segment = 0; segment < segmentCount; segment++) BakeSegment(data, segment, segmentCount);
            BakeEnd(data, segmentCount);
            TransformAll(data);
        }

        static void BakeRange(SplineData* data, int first, int last, int lowest, int segmentCount)
        {
            var starts = data->SegmentSampleStarts.Ptr;
            var rigid = !data->Transform.RigidIsIdentity;
            for (var k = first; k <= last; k++)
            {
                var segment = SplineMath.Wrap(k, segmentCount);
                BakeSegment(data, segment, segmentCount);
                if (rigid) Transform(data, starts[segment], starts[segment + 1]);
            }
            UpdateDistances(data, lowest, segmentCount);
            BakeEnd(data, segmentCount);
            if (rigid) Transform(data, data->Samples.Length - 1, data->Samples.Length);
        }

        static void BakeSegment(SplineData* data, int segment, int segmentCount)
        {
            var start = data->SegmentSampleStarts.Ptr[segment];
            var count = data->SegmentSampleStarts.Ptr[segment + 1] - start;
            var space = data->ShapeSpace;
            var locals = data->SampleLocalDistances.Ptr + start;
            LocalDistances(data, segment, count, locals);
            var segmentStart = data->Distances.Ptr[segment];
            for (var k = 0; k < count; k++)
            {
                var u = (double)k / count;
                var local = locals[k];
                Write(data, space, start + k, segment, (float)u, (segment + u) / segmentCount, local, (float)(segmentStart + local));
            }
            WriteParameters(data->SampleParameters.Ptr, start, count, segment, segmentCount);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void LocalDistances(SplineData* data, int segment, int count, float* locals)
        {
            var arc = data->Arcs.Ptr + segment;
            ref var cubic = ref data->Segments.Ptr[segment];
            if (arc->Smooth)
            {
                var check = new ArcCheckCurve(cubic);
                var ends = arc->QuarterOffsets;
                var corrections = (double4)arc->QuarterCorrections;
                for (var k = 0; k < count; k += 4)
                {
                    var u = math.min(new float4(k, k + 1, k + 2, k + 3), count - 1) / count;
                    var quarter = math.min((int4)(u * 4f), 3);
                    var partial = check.Gauss5((float4)quarter * 0.25f, u);
                    var offset = math.select(math.select(math.select(0.0, ends.x, quarter >= 1), ends.y, quarter >= 2), ends.z, quarter >= 3);
                    var correction = math.select(math.select(math.select(corrections.x, corrections.y, quarter >= 1), corrections.z, quarter >= 2), corrections.w, quarter >= 3);
                    var values = (float4)(offset + (1.0 + correction) * partial);
                    if (k + 4 <= count)
                    {
                        *(float4*)(locals + k) = values;
                        continue;
                    }
                    for (var lane = 0; k + lane < count; lane++) locals[k + lane] = values[lane];
                }
                return;
            }
            if (math.all(cubic.C2.xyz == 0f) && math.all(cubic.C3.xyz == 0f))
            {
                var length = (double)arc->Length;
                for (var k = 0; k < count; k++) locals[k] = (float)(length * k / count);
                return;
            }
            var curve = new ArcLength(cubic);
            var split = (double)arc->SplitU;
            var local = 0.0;
            var previousU = 0.0;
            for (var k = 0; k < count; k++)
            {
                var u = (double)k / count;
                local += curve.Between(previousU, u, split);
                previousU = u;
                locals[k] = (float)local;
            }
        }

        static void BakeEnd(SplineData* data, int segmentCount)
        {
            var index = data->Samples.Length - 1;
            var last = segmentCount - 1;
            var total = data->Distances.Ptr[segmentCount];
            var length = data->Arcs.Ptr[last].Length;
            if (data->Closed) CopyFirst(data, index, length, (float)total);
            else Write(data, data->ShapeSpace, index, last, 1f, 1.0, length, (float)total);
        }

        static void CopyFirst(SplineData* data, int index, float localDistance, float distance)
        {
            var sample = data->Samples.Ptr[0];
            sample.ForwardDistance.w = distance;
            data->Samples.Ptr[index] = sample;
            data->SampleUps.Ptr[index] = data->SampleUps.Ptr[0];
            data->SampleColors.Ptr[index] = data->SampleColors.Ptr[0];
            data->SampleParameters.Ptr[index] = 1.0;
            data->SampleLocalDistances.Ptr[index] = localDistance;
        }

        static void BakeUniform(SplineData* data, int segmentCount, int count)
        {
            var space = data->ShapeSpace;
            var total = data->Distances.Ptr[segmentCount];
            var starts = data->SegmentSampleStarts.Ptr;
            var nextSegment = 0;
            var end = data->Closed ? count - 1 : count;
            for (var i = 0; i < end; i++)
            {
                var parameter = i == count - 1 ? 1.0 : (double)i / (count - 1);
                SplineLocator.Locate(data, parameter, segmentCount, out var segment, out var u);
                var distance = parameter * total;
                Write(data, space, i, segment, u, parameter, (float)(distance - data->Distances.Ptr[segment]), (float)distance);
                while (nextSegment <= segment) starts[nextSegment++] = i;
            }
            if (data->Closed) CopyFirst(data, count - 1, data->Arcs.Ptr[segmentCount - 1].Length, (float)total);
            while (nextSegment <= segmentCount) starts[nextSegment++] = count - 1;
        }

        static void Write(SplineData* data, in EvaluationSpace space, int index, int segment, float u, double parameter, float localDistance, float distance)
        {
            var sample = SplineEvaluator.SegmentSample(data, space, segment, u, parameter);
            data->Samples.Ptr[index] = new BakedSample
            {
                PositionSize = new float4(sample.Position, sample.Size),
                ForwardDistance = new float4(sample.Forward, distance)
            };
            data->SampleUps.Ptr[index] = sample.Up;
            data->SampleColors.Ptr[index] = new float4(sample.Color.r, sample.Color.g, sample.Color.b, sample.Color.a);
            data->SampleParameters.Ptr[index] = parameter;
            data->SampleLocalDistances.Ptr[index] = localDistance;
        }

        static void UpdateDistances(SplineData* data, int lowest, int segmentCount)
        {
            var starts = data->SegmentSampleStarts.Ptr;
            var distances = data->Distances.Ptr;
            var samples = data->Samples.Ptr;
            var locals = data->SampleLocalDistances.Ptr;
            var rigid = data->Transform.RigidIsIdentity ? null : data->RigidSamples.Ptr;
            for (var segment = lowest; segment < segmentCount; segment++)
            {
                var segmentStart = distances[segment];
                for (var i = starts[segment]; i < starts[segment + 1]; i++)
                {
                    var distance = (float)(segmentStart + locals[i]);
                    samples[i].ForwardDistance.w = distance;
                    if (rigid != null) rigid[i].ForwardDistance.w = distance;
                }
            }
        }

        static void TransformAll(SplineData* data)
        {
            var count = data->Samples.Length;
            if (data->Transform.RigidIsIdentity)
            {
                data->RigidSamples.Clear();
                data->RigidSampleUps.Clear();
                return;
            }
            data->RigidSamples.Resize(count, NativeArrayOptions.UninitializedMemory);
            data->RigidSampleUps.Resize(count, NativeArrayOptions.UninitializedMemory);
            Transform(data, 0, count);
        }

        static void Transform(SplineData* data, int from, int to)
        {
            var samples = data->Samples.Ptr;
            var ups = data->SampleUps.Ptr;
            var rigidSamples = data->RigidSamples.Ptr;
            var rigidUps = data->RigidSampleUps.Ptr;
            var rotation = data->Transform.Rotation;
            var translation = data->Transform.Translation;
            for (var i = from; i < to; i++)
            {
                var sample = samples[i];
                rigidSamples[i] = new BakedSample
                {
                    PositionSize = new float4(math.mul(rotation, sample.PositionSize.xyz) + translation, sample.PositionSize.w),
                    ForwardDistance = new float4(math.mul(rotation, sample.ForwardDistance.xyz), sample.ForwardDistance.w)
                };
                rigidUps[i] = math.mul(rotation, ups[i]);
            }
        }
    }
}
