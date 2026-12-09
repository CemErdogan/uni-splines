using Unity.Mathematics;

namespace UniSplines.Editor
{
    public static class FollowerStart
    {
        public static double PercentAtDistance(SplineContainer spline, ClipRange clip, double distance)
        {
            if (spline == null || spline.PointCount < 2) return 0.0;
            var total = (double)spline.Length;
            if (total <= 0.0) return 0.0;
            var global = spline.GetDistance(clip.From) + math.max(distance, 0.0);
            if (spline.Closed && global > total) global -= total;
            return clip.Clip(spline.GetPercent(math.min(global, total)));
        }

        public static double DistanceAtPercent(SplineContainer spline, ClipRange clip, double percent)
        {
            if (spline == null || spline.PointCount < 2) return 0.0;
            var distance = spline.GetDistance(clip.Unclip(percent)) - spline.GetDistance(clip.From);
            if (distance < 0.0 && spline.Closed && clip.Wraps) distance += spline.Length;
            return math.max(distance, 0.0);
        }
    }
}
