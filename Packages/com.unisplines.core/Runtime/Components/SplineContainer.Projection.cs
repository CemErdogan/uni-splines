using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public sealed partial class SplineContainer
    {
        public CurveSample Project(float3 position, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            Project(position, out var sample, from, to, mode);
            return sample;
        }

        public void Project(float3 position, out CurveSample sample, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            if (!Ready())
            {
                sample = default;
                return;
            }
            if (mode == EvaluateMode.Cached) _native.ProjectCached(position, out sample, from, to);
            else _native.Project(position, out sample, from, to);
        }

        public CurveSample ProjectNear(float3 position, double previousPercent, double from = 0.0, double to = 1.0)
        {
            ProjectNear(position, previousPercent, out var sample, from, to);
            return sample;
        }

        public void ProjectNear(float3 position, double previousPercent, out CurveSample sample, double from = 0.0, double to = 1.0)
        {
            if (!Ready())
            {
                sample = default;
                return;
            }
            _native.ProjectNear(position, previousPercent, out sample, from, to);
        }

        public void Project(ReadOnlySpan<float3> positions, Span<NearestPoint> results, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            var count = math.min(positions.Length, results.Length);
            if (!Ready())
            {
                results.Slice(0, count).Clear();
                return;
            }
            if (mode == EvaluateMode.Cached) _native.ProjectCached(positions.Slice(0, count), results, from, to);
            else _native.Project(positions.Slice(0, count), results, from, to);
        }

        public void Project(NativeArray<float3> positions, NativeArray<NearestPoint> results, double from = 0.0, double to = 1.0, EvaluateMode mode = EvaluateMode.Exact)
        {
            Project(positions.AsReadOnlySpan(), results.AsSpan(), from, to, mode);
        }
    }
}
