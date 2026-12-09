using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public abstract partial class SplineConsumer
    {
        public double ClipPercent(double percent)
        {
            return ActiveClip().Clip(percent);
        }

        public double UnclipPercent(double percent)
        {
            return ActiveClip().Unclip(percent);
        }

        public CurveSample Evaluate(double percent, EvaluateMode mode = EvaluateMode.Exact)
        {
            Evaluate(percent, out var sample, mode);
            return sample;
        }

        public void Evaluate(double percent, out CurveSample sample, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (ReferenceEquals(_spline, null))
            {
                sample = default;
                return;
            }
            percent = math.clamp(percent, 0.0, 1.0);
            _spline.Evaluate(ActiveClip().Unclip(percent), out sample, mode);
            sample.Percent = percent;
        }

        public float3 EvaluatePosition(double percent, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (ReferenceEquals(_spline, null)) return float3.zero;
            return _spline.EvaluatePosition(ActiveClip().Unclip(percent), mode);
        }

        public void Evaluate(ReadOnlySpan<double> percents, Span<CurveSample> samples, EvaluateMode mode = EvaluateMode.Exact)
        {
            var count = math.min(percents.Length, samples.Length);
            if (ReferenceEquals(_spline, null))
            {
                samples.Slice(0, count).Clear();
                return;
            }
            var clip = ActiveClip();
            var buffer = new NativeArray<double>(count, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var global = buffer.AsSpan();
            for (var i = 0; i < count; i++) global[i] = clip.Unclip(percents[i]);
            _spline.Evaluate(global, samples.Slice(0, count), mode);
            for (var i = 0; i < count; i++) samples[i].Percent = math.clamp(percents[i], 0.0, 1.0);
            buffer.Dispose();
        }

        public void Evaluate(NativeArray<double> percents, NativeArray<CurveSample> samples, EvaluateMode mode = EvaluateMode.Exact)
        {
            Evaluate(percents.AsReadOnlySpan(), samples.AsSpan(), mode);
        }

        public float CalculateLength(double from = 0.0, double to = 1.0)
        {
            if (ReferenceEquals(_spline, null)) return 0f;
            var total = _spline.Length;
            if (total <= 0f) return 0f;
            var clip = ActiveClip();
            var origin = _spline.GetDistance(clip.From);
            return (float)math.abs(ClipDistance(clip, to, origin, total) - ClipDistance(clip, from, origin, total));
        }

        public double Travel(double start, float distance, Direction direction = Direction.Forward)
        {
            return Travel(start, distance, out _, direction);
        }

        public double Travel(double start, float distance, out float moved, Direction direction = Direction.Forward)
        {
            moved = 0f;
            if (ReferenceEquals(_spline, null)) return math.clamp(start, 0.0, 1.0);
            var clip = ActiveClip();
            var loops = _spline.Closed && clip.IsFull;
            start = SampleView.Wrap(start, loops);
            var total = _spline.Length;
            if (total <= 0f) return start;
            var origin = _spline.GetDistance(clip.From);
            var length = ClipDistance(clip, 1.0, origin, total);
            if (length <= 0.0) return start;
            var offset = ClipDistance(clip, start, origin, total);
            var target = offset + (double)distance * (int)direction;
            if (loops)
            {
                moved = distance;
                if (target < 0.0 || target > length) target -= math.floor(target / length) * length;
            }
            else
            {
                target = math.clamp(target, 0.0, length);
                moved = (float)((target - offset) * (int)direction);
                if (target >= length) return 1.0;
                if (target <= 0.0) return 0.0;
            }
            var global = origin + target;
            if (global > total) global -= total;
            return clip.Clip(_spline.GetPercent(global));
        }

        public CurveSample Project(float3 position, EvaluateMode mode = EvaluateMode.Exact)
        {
            Project(position, out var sample, mode);
            return sample;
        }

        public void Project(float3 position, out CurveSample sample, EvaluateMode mode = EvaluateMode.Exact)
        {
            Project(position, out sample, 0.0, 1.0, mode);
        }

        double ClipDistance(in ClipRange clip, double percent, double origin, double total)
        {
            return clip.Window.Distance(_spline.GetDistance(clip.Unclip(percent)), origin, total);
        }
    }
}
