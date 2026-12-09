using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SplineDistance
    {
        [BurstCompile]
        public static void GetDistance(SplineData* data, double percent, out double distance)
        {
            var segmentCount = data->Segments.Length;
            distance = segmentCount == 0 ? 0.0 : SplineLocator.DistanceAtPercent(data, percent, segmentCount);
        }

        [BurstCompile]
        public static void GetPercent(SplineData* data, double distance, out double percent)
        {
            var segmentCount = data->Segments.Length;
            percent = segmentCount == 0 ? 0.0 : SplineLocator.PercentAtDistance(data, distance, segmentCount);
        }

        [BurstCompile]
        public static void GetPercentBatch(SplineData* data, [NoAlias] double* distances, [NoAlias] double* percents, int count)
        {
            var segmentCount = data->Segments.Length;
            if (segmentCount == 0)
            {
                for (var i = 0; i < count; i++) percents[i] = 0.0;
                return;
            }
            for (var i = 0; i < count; i++) percents[i] = SplineLocator.PercentAtDistance(data, distances[i], segmentCount);
        }

        [BurstCompile]
        public static void CalculateLength(SplineData* data, double from, double to, out float length)
        {
            var segmentCount = data->Segments.Length;
            length = segmentCount == 0
                ? 0f
                : (float)math.abs(SplineLocator.DistanceAtPercent(data, to, segmentCount) - SplineLocator.DistanceAtPercent(data, from, segmentCount));
        }

        [BurstCompile]
        public static void Travel(SplineData* data, double start, float distance, out double percent, out float moved)
        {
            var segmentCount = data->Segments.Length;
            var total = segmentCount == 0 ? 0.0 : SplineLocator.TotalLength(data);
            if (total <= 0.0)
            {
                percent = SplineLocator.WrapPercent(data, start);
                moved = 0f;
                return;
            }
            var origin = SplineLocator.DistanceAtPercent(data, start, segmentCount);
            var target = origin + distance;
            if (!data->Closed) target = math.clamp(target, 0.0, total);
            moved = (float)(target - origin);
            percent = SplineLocator.PercentAtDistance(data, target, segmentCount);
        }
    }
}
