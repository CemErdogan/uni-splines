using Unity.Mathematics;

namespace UniSplines
{
    static unsafe class SplineLocator
    {
        const double QueryTolerance = 1e-8;

        public static double WrapPercent(SplineData* data, double t)
        {
            if (!data->Closed) return math.clamp(t, 0.0, 1.0);
            return t < 0.0 || t > 1.0 ? t - math.floor(t) : t;
        }

        public static double TotalLength(SplineData* data)
        {
            return data->Distances.Ptr[data->Distances.Length - 1];
        }

        public static double Locate(SplineData* data, double t, int segmentCount, out int segment, out float u)
        {
            var percent = WrapPercent(data, t);
            if (data->SampleMode == SampleMode.Uniform)
            {
                var total = TotalLength(data);
                if (total > 0.0)
                {
                    LocateDistance(data, percent * total, segmentCount, out segment, out u);
                    return percent;
                }
            }
            LocateParametric(percent, segmentCount, out segment, out u);
            return percent;
        }

        public static void LocateParametric(double percent, int segmentCount, out int segment, out float u)
        {
            var scaled = percent * segmentCount;
            segment = math.clamp((int)scaled, 0, segmentCount - 1);
            u = (float)(scaled - segment);
        }

        public static double WrapDistance(SplineData* data, double distance, double total)
        {
            if (!data->Closed) return math.clamp(distance, 0.0, total);
            return distance < 0.0 || distance > total ? distance - math.floor(distance / total) * total : distance;
        }

        public static void LocateDistance(SplineData* data, double distance, int segmentCount, out int segment, out float u)
        {
            var distances = data->Distances.Ptr;
            var total = distances[segmentCount];
            var bucketCount = data->Buckets.Length;
            var bucket = total > 0.0 ? math.clamp((int)(distance / total * bucketCount), 0, bucketCount - 1) : 0;
            segment = math.min(data->Buckets.Ptr[bucket], segmentCount - 1);
            while (segment < segmentCount - 1 && distances[segment + 1] <= distance) segment++;
            while (segment > 0 && distances[segment] > distance) segment--;
            u = LocalU(data, segment, distance - distances[segment]);
        }

        public static double PercentAtDistance(SplineData* data, double distance, int segmentCount)
        {
            var total = TotalLength(data);
            if (total <= 0.0) return 0.0;
            distance = WrapDistance(data, distance, total);
            if (data->SampleMode == SampleMode.Uniform) return distance / total;
            LocateDistance(data, distance, segmentCount, out var segment, out var u);
            return (segment + (double)u) / segmentCount;
        }

        public static double PercentOf(SplineData* data, double distance, int segmentCount, int segment, float u)
        {
            var total = TotalLength(data);
            if (data->SampleMode == SampleMode.Uniform && total > 0.0) return distance / total;
            return (segment + (double)u) / segmentCount;
        }

        public static double DistanceAtPercent(SplineData* data, double t, int segmentCount)
        {
            var percent = WrapPercent(data, t);
            if (data->SampleMode == SampleMode.Uniform) return percent * TotalLength(data);
            LocateParametric(percent, segmentCount, out var segment, out var u);
            return data->Distances.Ptr[segment] + LocalDistance(data, segment, u);
        }

        static float LocalU(SplineData* data, int segment, double localDistance)
        {
            var arc = data->Arcs.Ptr + segment;
            var length = (double)arc->Length;
            if (length <= 0.0 || localDistance <= 0.0) return 0f;
            if (localDistance >= length) return 1f;
            var scaled = math.clamp(localDistance / length, 0.0, 1.0) * SegmentArc.CellCount;
            var cell = math.clamp((int)scaled, 0, SegmentArc.CellCount - 1);
            var w = (float)(scaled - cell);
            var coefficients = arc->Cells + cell * 4;
            var low = coefficients[0];
            var high = cell == SegmentArc.CellCount - 1 ? 1f : coefficients[4];
            var u = coefficients[0] + w * (coefficients[1] + w * (coefficients[2] + w * coefficients[3]));
            var irregular = ((arc->SolveCells >> cell) & 1) != 0;
            if (!irregular && !data->RefineArcLength) return math.clamp(u, low, high);
            var curve = new ArcLength(data->Segments.Ptr[segment]);
            var step = length / SegmentArc.CellCount;
            var target = localDistance - cell * step;
            if (irregular) return (float)curve.Solve(low, high, target, arc->SplitU, u, QueryTolerance * step);
            var error = curve.Between(low, u, arc->SplitU) - target;
            var refined = u - error / math.max(curve.Speed(u), 1e-12);
            return (float)math.clamp(refined, low, high);
        }

        public static double LocalDistance(SplineData* data, int segment, float u)
        {
            var arc = data->Arcs.Ptr + segment;
            if (arc->Length <= 0f) return 0.0;
            var cell = SegmentArc.CellCount - 1;
            while (cell > 0 && arc->Cells[cell * 4] > u) cell--;
            var curve = new ArcLength(data->Segments.Ptr[segment]);
            return cell * ((double)arc->Length / SegmentArc.CellCount) + curve.Between(arc->Cells[cell * 4], u, arc->SplitU);
        }
    }
}
