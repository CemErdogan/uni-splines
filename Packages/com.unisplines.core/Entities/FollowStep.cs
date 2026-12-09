using Unity.Mathematics;

namespace UniSplines
{
    static unsafe class FollowStep
    {
        const double MinLength = 1e-9;
        const double MinDuration = 1e-6;

        public static void Step(in NativeSpline spline, ref SplineFollow follow, float deltaTime, ref float3 position, ref quaternion rotation)
        {
            var data = spline.Data;
            TracerKernel.Clip(data, follow.ClipFrom, follow.ClipTo, out var clip);
            if (follow.Version != data->Version)
            {
                if (follow.ClipLength > MinLength) follow.Distance *= clip.Length / follow.ClipLength;
                follow.Version = data->Version;
            }
            follow.ClipLength = clip.Length;
            var direction = follow.Direction < 0 ? -1 : 1;
            var distance = math.clamp(follow.Distance, 0.0, clip.Length);
            var speed = follow.Duration > MinDuration ? clip.Length / follow.Duration : follow.Speed;
            var delta = deltaTime > 0f ? math.max(speed, 0.0) * deltaTime * direction : 0.0;
            TracerKernel.Advance(data, clip, ref distance, ref direction, delta, follow.Wrap, null);
            follow.Distance = distance;
            follow.Direction = direction;
            var global = clip.Origin + distance;
            if (global > clip.Total) global -= clip.Total;
            CurveSample sample;
            spline.EvaluateAtDistance(&global, &sample, 1);
            var forward = sample.Forward;
            var up = sample.Up;
            position = sample.Position + math.cross(up, forward) * follow.Offset.x + up * follow.Offset.y;
            rotation = math.normalize(quaternion.LookRotationSafe(direction < 0 ? -forward : forward, up));
        }

        public static double DistanceAtClipPercent(in NativeSpline spline, in SplineFollow follow, double percent, out double clipLength)
        {
            TracerKernel.Clip(spline.Data, follow.ClipFrom, follow.ClipTo, out var clip);
            clipLength = clip.Length;
            return TracerKernel.DistanceAtClipPercent(spline.Data, clip, percent);
        }
    }
}
