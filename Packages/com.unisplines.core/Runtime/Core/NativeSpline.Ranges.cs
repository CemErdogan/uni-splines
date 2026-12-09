using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public unsafe partial struct NativeSpline
    {
        public float3 EvaluatePositionAtPoint(int pointIndex)
        {
            SplineEvaluator.EvaluatePositionAtPoint(_data, pointIndex, out var position);
            return position;
        }

        public void Evaluate(Span<CurveSample> results, double from = 0.0, double to = 1.0)
        {
            EvaluateRange(results, from, to, ParameterWindow.None, false);
        }

        public void Evaluate(NativeArray<CurveSample> results, double from = 0.0, double to = 1.0)
        {
            EvaluateRange(results.AsSpan(), from, to, ParameterWindow.None, false);
        }

        public void EvaluatePositions(Span<float3> positions, double from = 0.0, double to = 1.0)
        {
            EvaluatePositionRange(positions, from, to, ParameterWindow.None, false);
        }

        public void EvaluatePositions(NativeArray<float3> positions, double from = 0.0, double to = 1.0)
        {
            EvaluatePositionRange(positions.AsSpan(), from, to, ParameterWindow.None, false);
        }

        internal void EvaluateRange(Span<CurveSample> results, double from, double to, in ParameterWindow window, bool cached)
        {
            fixed (CurveSample* output = results)
            {
                SplineRange.EvaluateRange(_data, from, to, window, cached ? (byte)1 : (byte)0, output, results.Length);
            }
        }

        internal void EvaluatePositionRange(Span<float3> positions, double from, double to, in ParameterWindow window, bool cached)
        {
            fixed (float3* output = positions)
            {
                SplineRange.EvaluatePositionRange(_data, from, to, window, cached ? (byte)1 : (byte)0, output, positions.Length);
            }
        }

        internal void EvaluateMappedPositions(ReadOnlySpan<double> percents, Span<float3> positions, in ParameterWindow window)
        {
            var count = math.min(percents.Length, positions.Length);
            fixed (double* input = percents)
            fixed (float3* output = positions)
            {
                SplineRange.EvaluateMappedPositions(_data, input, window, output, count);
            }
        }

        internal void EvaluateUniformRange(double from, double to, in ParameterWindow window, Span<CurveSample> samples)
        {
            fixed (CurveSample* output = samples)
            {
                SplineRange.EvaluateUniformRange(_data, from, to, window, output, samples.Length);
            }
        }
    }
}
