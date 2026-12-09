using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SplineProjection
    {
        [BurstCompile]
        public static void Project(SplineData* data, in float3 position, double from, double to, out NearestPoint nearest)
        {
            nearest = Nearest(data, position, from, to, false, 0.0, out _, out _);
        }

        [BurstCompile]
        public static void ProjectNear(SplineData* data, in float3 position, double hint, double from, double to, out NearestPoint nearest)
        {
            nearest = Nearest(data, position, from, to, true, hint, out _, out _);
        }

        [BurstCompile]
        public static void ProjectSample(SplineData* data, in float3 position, double from, double to, out CurveSample sample)
        {
            sample = NearestSample(data, position, from, to, false, 0.0);
        }

        [BurstCompile]
        public static void ProjectNearSample(SplineData* data, in float3 position, double hint, double from, double to, out CurveSample sample)
        {
            sample = NearestSample(data, position, from, to, true, hint);
        }

        [BurstCompile]
        public static void ProjectBatch(SplineData* data, [NoAlias] float3* positions, [NoAlias] NearestPoint* results, int count, double from, double to)
        {
            for (var i = 0; i < count; i++) results[i] = Nearest(data, positions[i], from, to, false, 0.0, out _, out _);
        }

        public static void OrderRange(ref double from, ref double to)
        {
            from = math.clamp(from, 0.0, 1.0);
            to = math.clamp(to, 0.0, 1.0);
            if (from <= to) return;
            var swap = from;
            from = to;
            to = swap;
        }

        static CurveSample NearestSample(SplineData* data, float3 position, double from, double to, bool hasHint, double hint)
        {
            var nearest = Nearest(data, position, from, to, hasHint, hint, out var segment, out var u);
            if (segment < 0) return SplineEvaluator.Sample(data, 0.0);
            return SplineEvaluator.SegmentSample(data, data->WorldSpace, segment, u, nearest.Percent);
        }

        public static NearestPoint Nearest(SplineData* data, float3 position, double from, double to, bool hasHint, double hint, out int segment, out float u)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0)
            {
                segment = -1;
                u = 0f;
                var single = SplineEvaluator.Sample(data, 0.0).Position;
                return new NearestPoint { Percent = 0.0, Position = single, Distance = math.distance(single, position) };
            }
            OrderRange(ref from, ref to);
            var range = Range(data, from, to, segmentCount);
            var search = new ProjectionSearch(data->WorldSegments, data->Boxes.Ptr, data->BlockBoxes.Ptr, segmentCount, data->Closed, position);
            if (hasHint)
            {
                SplineLocator.Locate(data, math.clamp(SplineLocator.WrapPercent(data, hint), from, to), segmentCount, out var hintSegment, out var hintU);
                hintSegment = math.clamp(hintSegment, range.First, range.Last);
                search.SeedHint(hintSegment, hintU, range);
            }
            search.Run(range);
            if (hasHint) search.PreferHint();
            segment = search.BestSegment;
            u = search.BestU;
            ref var c = ref data->WorldSegments[segment];
            var point = (math.mad(c.C1, u, c.C0) + math.mad(c.C3, u, c.C2) * (u * u)).xyz;
            return new NearestPoint
            {
                Percent = math.clamp(Percent(data, segmentCount, segment, u), from, to),
                Position = point,
                Distance = math.distance(point, position)
            };
        }

        static ProjectionRange Range(SplineData* data, double from, double to, int segmentCount)
        {
            var range = new ProjectionRange { First = 0, FirstU = 0f, Last = segmentCount - 1, LastU = 1f };
            if (from > 0.0) SplineLocator.Locate(data, from, segmentCount, out range.First, out range.FirstU);
            if (to < 1.0) SplineLocator.Locate(data, to, segmentCount, out range.Last, out range.LastU);
            if (range.Last < range.First || range.Last == range.First && range.LastU < range.FirstU)
            {
                range.Last = range.First;
                range.LastU = range.FirstU;
            }
            return range;
        }

        static double Percent(SplineData* data, int segmentCount, int segment, float u)
        {
            var distance = data->SampleMode == SampleMode.Uniform ? data->Distances.Ptr[segment] + SplineLocator.LocalDistance(data, segment, u) : 0.0;
            return SplineLocator.PercentOf(data, distance, segmentCount, segment, u);
        }
    }
}
