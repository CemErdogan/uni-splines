using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public sealed partial class SplineContainer
    {
        public float Length => Ready() ? _native.Length : 0f;

        public CurveSample Evaluate(double percent, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (!Ready()) return default;
            return mode == EvaluateMode.Cached ? _native.EvaluateCached(percent) : _native.Evaluate(percent);
        }

        public void Evaluate(double percent, out CurveSample sample, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (!Ready())
            {
                sample = default;
                return;
            }
            if (mode == EvaluateMode.Cached) _native.EvaluateCached(percent, out sample);
            else _native.Evaluate(percent, out sample);
        }

        public CurveSample EvaluateAtPoint(int pointIndex)
        {
            return Ready() ? _native.EvaluateAtPoint(pointIndex) : default;
        }

        public float3 EvaluatePosition(double percent, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (!Ready()) return float3.zero;
            return mode == EvaluateMode.Cached ? _native.EvaluateCached(percent).Position : _native.EvaluatePosition(percent);
        }

        public void Evaluate(ReadOnlySpan<double> percents, Span<CurveSample> samples, EvaluateMode mode = EvaluateMode.Exact)
        {
            var count = math.min(percents.Length, samples.Length);
            if (!Ready())
            {
                samples.Slice(0, count).Clear();
                return;
            }
            if (mode == EvaluateMode.Cached) _native.EvaluateCached(percents.Slice(0, count), samples);
            else _native.Evaluate(percents.Slice(0, count), samples);
        }

        public void Evaluate(NativeArray<double> percents, NativeArray<CurveSample> samples, EvaluateMode mode = EvaluateMode.Exact)
        {
            Evaluate(percents.AsReadOnlySpan(), samples.AsSpan(), mode);
        }

        public void EvaluatePositions(ReadOnlySpan<double> percents, Span<float3> positions)
        {
            var count = math.min(percents.Length, positions.Length);
            if (!Ready())
            {
                positions.Slice(0, count).Clear();
                return;
            }
            _native.EvaluatePositions(percents.Slice(0, count), positions);
        }

        public void EvaluatePositions(NativeArray<double> percents, NativeArray<float3> positions)
        {
            EvaluatePositions(percents.AsReadOnlySpan(), positions.AsSpan());
        }

        public float3 EvaluatePositionAtPoint(int pointIndex)
        {
            return Ready() ? _native.EvaluatePositionAtPoint(pointIndex) : float3.zero;
        }

        public void Evaluate(Span<CurveSample> results, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (!Ready())
            {
                results.Clear();
                return;
            }
            _native.EvaluateRange(results, from, to, ParameterWindow.None, mode == EvaluateMode.Cached);
        }

        public void Evaluate(NativeArray<CurveSample> results, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            Evaluate(results.AsSpan(), from, to, mode);
        }

        public void EvaluatePositions(Span<float3> positions, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (!Ready())
            {
                positions.Clear();
                return;
            }
            _native.EvaluatePositionRange(positions, from, to, ParameterWindow.None, mode == EvaluateMode.Cached);
        }

        public void EvaluatePositions(NativeArray<float3> positions, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            EvaluatePositions(positions.AsSpan(), from, to, mode);
        }

        public void EvaluateUniform(double from, double to, Span<CurveSample> samples)
        {
            if (!Ready())
            {
                samples.Clear();
                return;
            }
            _native.EvaluateUniform(from, to, samples);
        }

        public void EvaluateUniform(double from, double to, NativeArray<CurveSample> samples)
        {
            EvaluateUniform(from, to, samples.AsSpan());
        }

        public void EvaluateAtDistance(double distance, out CurveSample sample)
        {
            sample = default;
            if (Ready()) _native.EvaluateAtDistance(MemoryMarshal.CreateReadOnlySpan(ref distance, 1), MemoryMarshal.CreateSpan(ref sample, 1));
        }

        public float3 EvaluatePositionAtDistance(double distance)
        {
            var position = float3.zero;
            if (Ready()) _native.EvaluatePositionsAtDistance(MemoryMarshal.CreateReadOnlySpan(ref distance, 1), MemoryMarshal.CreateSpan(ref position, 1));
            return position;
        }

        public void EvaluateAtDistance(ReadOnlySpan<double> distances, Span<CurveSample> samples)
        {
            var count = math.min(distances.Length, samples.Length);
            if (!Ready())
            {
                samples.Slice(0, count).Clear();
                return;
            }
            _native.EvaluateAtDistance(distances.Slice(0, count), samples);
        }

        public void EvaluateAtDistance(NativeArray<double> distances, NativeArray<CurveSample> samples)
        {
            EvaluateAtDistance(distances.AsReadOnlySpan(), samples.AsSpan());
        }

        public void EvaluatePositionsAtDistance(ReadOnlySpan<double> distances, Span<float3> positions)
        {
            var count = math.min(distances.Length, positions.Length);
            if (!Ready())
            {
                positions.Slice(0, count).Clear();
                return;
            }
            _native.EvaluatePositionsAtDistance(distances.Slice(0, count), positions);
        }

        public void EvaluatePositionsAtDistance(NativeArray<double> distances, NativeArray<float3> positions)
        {
            EvaluatePositionsAtDistance(distances.AsReadOnlySpan(), positions.AsSpan());
        }

        public float CalculateLength(double from = 0.0, double to = 1.0)
        {
            return Ready() ? _native.CalculateLength(from, to) : 0f;
        }

        public double GetPercent(double distance)
        {
            return Ready() ? _native.GetPercent(distance) : 0.0;
        }

        public double GetDistance(double percent)
        {
            return Ready() ? _native.GetDistance(percent) : 0.0;
        }

        public double Travel(double start, float distance, Direction direction = Direction.Forward)
        {
            if (!Ready()) return start;
            return _native.Travel(start, distance * (int)direction);
        }

        public double Travel(double start, float distance, out float moved, Direction direction = Direction.Forward)
        {
            if (!Ready())
            {
                moved = 0f;
                return start;
            }
            var percent = _native.Travel(start, distance * (int)direction, out moved);
            moved *= (int)direction;
            return percent;
        }

        public void GetSamples(SampleBuffer buffer)
        {
            if (buffer == null || !buffer.IsCreated) return;
            if (!Ready())
            {
                buffer.Clear();
                return;
            }
            buffer.CopyFrom(_native, _closed);
        }
    }
}
