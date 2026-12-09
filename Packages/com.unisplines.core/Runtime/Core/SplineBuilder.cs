using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SplineBuilder
    {
        const float MinKnotIntervalSq = 1e-12f;
        const float StraightTangentLengthSq = 1e-12f;
        const double MaxBucketDrift = 0.5;

        [BurstCompile]
        public static void Rebuild(SplineData* data)
        {
            var rigidChanged = data->TransformChanged && ApplyTransform(data);
            data->TransformChanged = false;
            var hasDirtyPoints = data->DirtyFirst <= data->DirtyLast;
            if (!data->AllDirty && !hasDirtyPoints && !data->OutputChanged && !rigidChanged) return;
            var pointCount = data->Points.Length;
            var segmentCount = pointCount < 2 ? 0 : data->Closed ? pointCount : pointCount - 1;
            var full = data->AllDirty || data->Segments.Length != segmentCount;
            var first = 0;
            var last = -1;
            var lowest = segmentCount;
            if (full)
            {
                data->Segments.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                data->Attributes.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                data->Arcs.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                data->DirectionThresholds.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                data->Distances.Resize(segmentCount + 1, NativeArrayOptions.UninitializedMemory);
                data->Buckets.Resize(math.max(segmentCount, 1), NativeArrayOptions.UninitializedMemory);
                data->Distances.Ptr[0] = 0.0;
                last = segmentCount - 1;
                lowest = 0;
                BuildRange(data, first, last, segmentCount);
                BuildDistances(data, 0, segmentCount, true);
            }
            else if (hasDirtyPoints && segmentCount > 0)
            {
                var reach = data->Type == SplineType.CatmullRom || data->Type == SplineType.BSpline ? 2 : 1;
                first = data->DirtyFirst - reach;
                last = data->DirtyLast + reach - 1;
                ClampRange(data, ref first, ref last, segmentCount);
                lowest = BuildRange(data, first, last, segmentCount);
                BuildDistances(data, lowest, segmentCount, false);
            }
            UpdateAxes(data);
            UpdateRigidSegments(data, full || rigidChanged, first, last, segmentCount);
            SegmentBounds.Update(data, full || rigidChanged, first, last, segmentCount);
            if (!full && last >= first && data->Type == SplineType.Linear && data->LinearAverageDirection)
            {
                first--;
                last++;
                ClampRange(data, ref first, ref last, segmentCount);
            }
            FrameTransport.Update(data, full, rigidChanged, first, last, segmentCount);
            if (data->BakeSamples) SampleBaker.Update(data, segmentCount, full || data->OutputChanged, first, last, lowest, rigidChanged);
            data->ClearDirty();
            data->Version++;
        }

        static void ClampRange(SplineData* data, ref int first, ref int last, int segmentCount)
        {
            if (data->Closed)
            {
                if (last - first + 1 < segmentCount) return;
                first = 0;
                last = segmentCount - 1;
                return;
            }
            first = math.max(first, 0);
            last = math.min(last, segmentCount - 1);
        }

        static bool ApplyTransform(SplineData* data)
        {
            var previous = data->Transform;
            data->Transform = TransformParts.Decompose(data->LocalToWorld, previous, out var shapeChanged);
            if (shapeChanged) data->AllDirty = true;
            return !data->Transform.SameRigid(previous);
        }

        static void UpdateAxes(SplineData* data)
        {
            var forwardHint = data->Is2D ? new float3(1f, 0f, 0f) : new float3(0f, 0f, 1f);
            var planeUp = new float3(0f, 0f, -1f);
            data->ShapeFallbackForward = SplineMath.UnitOr(math.mul(data->Transform.Shape, forwardHint), forwardHint);
            data->ShapePlaneUp = SplineMath.UnitOr(data->ShapeNormal(planeUp), planeUp);
            data->WorldFallbackForward = data->RigidVector(data->ShapeFallbackForward);
            data->WorldPlaneUp = data->RigidVector(data->ShapePlaneUp);
        }

        static void UpdateRigidSegments(SplineData* data, bool all, int first, int last, int segmentCount)
        {
            if (data->Transform.RigidIsIdentity)
            {
                data->RigidSegments.Clear();
                data->RigidAttributes.Clear();
                return;
            }
            if (all || data->RigidSegments.Length != segmentCount)
            {
                data->RigidSegments.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                data->RigidAttributes.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                first = 0;
                last = segmentCount - 1;
            }
            var segments = data->Segments.Ptr;
            var attributes = data->Attributes.Ptr;
            var rigidSegments = data->RigidSegments.Ptr;
            var rigidAttributes = data->RigidAttributes.Ptr;
            for (var k = first; k <= last; k++)
            {
                var segment = SplineMath.Wrap(k, segmentCount);
                ref var source = ref segments[segment];
                rigidSegments[segment] = new CubicSegment
                {
                    C0 = new float4(data->RigidPoint(source.C0.xyz), 0f),
                    C1 = new float4(data->RigidVector(source.C1.xyz), 0f),
                    C2 = new float4(data->RigidVector(source.C2.xyz), 0f),
                    C3 = new float4(data->RigidVector(source.C3.xyz), 0f)
                };
                var moved = attributes[segment];
                moved.StartNormal = data->RigidVector(moved.StartNormal);
                moved.EndNormal = data->RigidVector(moved.EndNormal);
                rigidAttributes[segment] = moved;
            }
        }

        static int BuildRange(SplineData* data, int first, int last, int segmentCount)
        {
            var segments = data->Segments.Ptr;
            var attributes = data->Attributes.Ptr;
            var arcs = data->Arcs.Ptr;
            var lowest = segmentCount;
            for (var k = first; k <= last; k++)
            {
                var segment = SplineMath.Wrap(k, segmentCount);
                segments[segment] = BuildSegment(data, segment);
                attributes[segment] = BuildAttributes(data, segment);
                data->DirectionThresholds.Ptr[segment] = SplineMath.DirectionThresholdSq(segments[segment]);
                ArcTableBuilder.Build(segments[segment], arcs + segment);
                lowest = math.min(lowest, segment);
            }
            return lowest;
        }

        static void BuildDistances(SplineData* data, int first, int segmentCount, bool full)
        {
            var distances = data->Distances.Ptr;
            var arcs = data->Arcs.Ptr;
            var drift = 0.0;
            for (var i = first; i < segmentCount; i++)
            {
                var next = distances[i] + arcs[i].Length;
                drift = math.max(drift, math.abs(next - distances[i + 1]));
                distances[i + 1] = next;
            }
            var total = distances[segmentCount];
            var bucketCount = data->Buckets.Length;
            data->BucketDrift = full ? double.MaxValue : data->BucketDrift + drift;
            if (data->BucketDrift <= MaxBucketDrift * total / bucketCount) return;
            var buckets = data->Buckets.Ptr;
            var segment = 0;
            for (var b = 0; b < bucketCount; b++)
            {
                var start = total * b / bucketCount;
                while (segment < segmentCount - 1 && distances[segment + 1] <= start) segment++;
                buckets[b] = segment;
            }
            data->BucketDrift = 0.0;
        }

        static CubicSegment BuildSegment(SplineData* data, int segment)
        {
            switch (data->Type)
            {
                case SplineType.Bezier:
                    return BuildBezier(data, segment);
                case SplineType.CatmullRom:
                    return BuildCatmullRom(data, segment);
                case SplineType.BSpline:
                    return BuildBSpline(data, segment);
                default:
                    return BuildLinear(data, segment);
            }
        }

        static CubicSegment BuildBezier(SplineData* data, int segment)
        {
            var points = data->Points.Ptr;
            var start = points[segment];
            var end = points[SplineMath.Wrap(segment + 1, data->Points.Length)];
            var b0 = data->ToShape(start.Position);
            var b3 = data->ToShape(end.Position);
            if (math.lengthsq(data->Flatten(start.TangentOut)) < StraightTangentLengthSq && math.lengthsq(data->Flatten(end.TangentIn)) < StraightTangentLengthSq) return Straight(b0, b3);
            return FromBezier(b0, b0 + data->ToShape(start.TangentOut), b3 + data->ToShape(end.TangentIn), b3);
        }

        static CubicSegment BuildCatmullRom(SplineData* data, int segment)
        {
            var x0 = ControlPosition(data, segment - 1);
            var x1 = ControlPosition(data, segment);
            var x2 = ControlPosition(data, segment + 1);
            var x3 = ControlPosition(data, segment + 2);
            var halfAlpha = data->KnotParameterization * 0.5f;
            var d0 = KnotInterval(x0, x1, halfAlpha);
            var d1 = KnotInterval(x1, x2, halfAlpha);
            var d2 = KnotInterval(x2, x3, halfAlpha);
            var v0 = (x1 - x0) / d0;
            var v1 = (x2 - x1) / d1;
            var v2 = (x3 - x2) / d2;
            var tangent1 = (d1 * v0 + d0 * v1) / (d0 + d1);
            var tangent2 = (d2 * v1 + d1 * v2) / (d1 + d2);
            var b1 = x1 + tangent1 * (d1 / 3f);
            var b2 = x2 - tangent2 * (d1 / 3f);
            return FromBezier(x1, b1, b2, x2);
        }

        static float KnotInterval(float3 a, float3 b, float halfAlpha)
        {
            return math.pow(math.max(math.distancesq(a, b), MinKnotIntervalSq), halfAlpha);
        }

        static CubicSegment BuildBSpline(SplineData* data, int segment)
        {
            var p0 = ControlPosition(data, segment - 1);
            var p1 = ControlPosition(data, segment);
            var p2 = ControlPosition(data, segment + 1);
            var p3 = ControlPosition(data, segment + 2);
            const float sixth = 1f / 6f;
            return new CubicSegment
            {
                C0 = new float4((p0 + 4f * p1 + p2) * sixth, 0f),
                C1 = new float4((p2 - p0) * 0.5f, 0f),
                C2 = new float4((p0 - 2f * p1 + p2) * 0.5f, 0f),
                C3 = new float4((p3 - p0 + 3f * (p1 - p2)) * sixth, 0f)
            };
        }

        static CubicSegment BuildLinear(SplineData* data, int segment)
        {
            return Straight(ControlPosition(data, segment), ControlPosition(data, segment + 1));
        }

        static CubicSegment Straight(float3 start, float3 end)
        {
            return new CubicSegment
            {
                C0 = new float4(start, 0f),
                C1 = new float4(end - start, 0f),
                C2 = float4.zero,
                C3 = float4.zero
            };
        }

        static CubicSegment FromBezier(float3 b0, float3 b1, float3 b2, float3 b3)
        {
            return new CubicSegment
            {
                C0 = new float4(b0, 0f),
                C1 = new float4(3f * (b1 - b0), 0f),
                C2 = new float4(3f * (b0 - 2f * b1 + b2), 0f),
                C3 = new float4(b3 - b0 + 3f * (b1 - b2), 0f)
            };
        }

        static SegmentAttributes BuildAttributes(SplineData* data, int segment)
        {
            var points = data->Points.Ptr;
            var start = points[segment];
            var end = points[SplineMath.Wrap(segment + 1, data->Points.Length)];
            return new SegmentAttributes
            {
                StartNormal = data->ShapeNormal(start.Normal),
                StartSize = start.Size * data->Transform.SizeScale,
                EndNormal = data->ShapeNormal(end.Normal),
                EndSize = end.Size * data->Transform.SizeScale,
                StartColor = new float4(start.Color.r, start.Color.g, start.Color.b, start.Color.a),
                EndColor = new float4(end.Color.r, end.Color.g, end.Color.b, end.Color.a)
            };
        }

        static float3 ControlPosition(SplineData* data, int index)
        {
            var points = data->Points.Ptr;
            var count = data->Points.Length;
            if (data->Closed) return data->ToShape(points[SplineMath.Wrap(index, count)].Position);
            if (index < 0) return 2f * data->ToShape(points[0].Position) - data->ToShape(points[1].Position);
            if (index >= count) return 2f * data->ToShape(points[count - 1].Position) - data->ToShape(points[count - 2].Position);
            return data->ToShape(points[index].Position);
        }
    }
}
