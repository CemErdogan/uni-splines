using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public abstract partial class SplineConsumer
    {
        public CurveSample EvaluateAtPoint(int pointIndex)
        {
            if (!TryNative(out var native)) return default;
            var sample = native.EvaluateAtPoint(pointIndex);
            sample.Percent = ActiveClip().Clip(sample.Percent);
            return sample;
        }

        public void Evaluate(Span<CurveSample> results, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (!TryNative(out var native))
            {
                results.Clear();
                return;
            }
            native.EvaluateRange(results, from, to, ActiveClip().Window, mode == EvaluateMode.Cached);
        }

        public void Evaluate(NativeArray<CurveSample> results, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            Evaluate(results.AsSpan(), from, to, mode);
        }

        public void EvaluatePositions(Span<float3> positions, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (!TryNative(out var native))
            {
                positions.Clear();
                return;
            }
            native.EvaluatePositionRange(positions, from, to, ActiveClip().Window, mode == EvaluateMode.Cached);
        }

        public void EvaluatePositions(NativeArray<float3> positions, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            EvaluatePositions(positions.AsSpan(), from, to, mode);
        }

        public void EvaluatePositions(ReadOnlySpan<double> percents, Span<float3> positions)
        {
            var count = math.min(percents.Length, positions.Length);
            if (!TryNative(out var native))
            {
                positions.Slice(0, count).Clear();
                return;
            }
            native.EvaluateMappedPositions(percents.Slice(0, count), positions, ActiveClip().Window);
        }

        public void EvaluatePositions(NativeArray<double> percents, NativeArray<float3> positions)
        {
            EvaluatePositions(percents.AsReadOnlySpan(), positions.AsSpan());
        }

        public void EvaluateUniform(double from, double to, Span<CurveSample> samples)
        {
            if (!TryNative(out var native))
            {
                samples.Clear();
                return;
            }
            native.EvaluateUniformRange(from, to, ActiveClip().Window, samples);
        }

        public void EvaluateUniform(double from, double to, NativeArray<CurveSample> samples)
        {
            EvaluateUniform(from, to, samples.AsSpan());
        }

        public CurveSample Project(float3 position, double from, double to, EvaluateMode mode = EvaluateMode.Exact)
        {
            Project(position, out var sample, from, to, mode);
            return sample;
        }

        public void Project(float3 position, out CurveSample sample, double from, double to, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (ReferenceEquals(_spline, null))
            {
                sample = default;
                return;
            }
            var clip = ActiveClip();
            var start = clip.Unclip(math.min(from, to));
            var end = clip.Unclip(math.max(from, to));
            if (start <= end)
            {
                _spline.Project(position, out sample, start, end, mode);
            }
            else
            {
                _spline.Project(position, out sample, start, 1.0, mode);
                _spline.Project(position, out var other, 0.0, end, mode);
                if (math.distancesq(other.Position, position) < math.distancesq(sample.Position, position)) sample = other;
            }
            sample.Percent = clip.Clip(sample.Percent);
        }

        bool TryNative(out NativeSpline native)
        {
            if (ReferenceEquals(_spline, null) || !_spline.HasNative)
            {
                native = default;
                return false;
            }
            native = _spline.Native;
            return native.IsCreated;
        }
    }
}
