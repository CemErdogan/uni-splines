using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public unsafe partial struct NativeSpline
    {
        public double Project(float3 position, double from = 0.0, double to = 1.0)
        {
            SplineProjection.Project(_data, position, from, to, out var nearest);
            return nearest.Percent;
        }

        public NearestPoint ProjectPoint(float3 position, double from = 0.0, double to = 1.0)
        {
            SplineProjection.Project(_data, position, from, to, out var nearest);
            return nearest;
        }

        public void Project(float3 position, out CurveSample sample, double from = 0.0, double to = 1.0)
        {
            SplineProjection.ProjectSample(_data, position, from, to, out sample);
        }

        public void Project(float3* positions, NearestPoint* results, int count, double from = 0.0, double to = 1.0)
        {
            SplineProjection.ProjectBatch(_data, positions, results, count, from, to);
        }

        public void Project(ReadOnlySpan<float3> positions, Span<NearestPoint> results, double from = 0.0, double to = 1.0)
        {
            fixed (float3* input = positions)
            fixed (NearestPoint* output = results)
            {
                SplineProjection.ProjectBatch(_data, input, output, math.min(positions.Length, results.Length), from, to);
            }
        }

        public void Project(NativeArray<float3> positions, NativeArray<NearestPoint> results, double from = 0.0, double to = 1.0)
        {
            Project(positions.AsReadOnlySpan(), results.AsSpan(), from, to);
        }

        public double ProjectNear(float3 position, double hint, double from = 0.0, double to = 1.0)
        {
            SplineProjection.ProjectNear(_data, position, hint, from, to, out var nearest);
            return nearest.Percent;
        }

        public NearestPoint ProjectPointNear(float3 position, double hint, double from = 0.0, double to = 1.0)
        {
            SplineProjection.ProjectNear(_data, position, hint, from, to, out var nearest);
            return nearest;
        }

        public void ProjectNear(float3 position, double hint, out CurveSample sample, double from = 0.0, double to = 1.0)
        {
            SplineProjection.ProjectNearSample(_data, position, hint, from, to, out sample);
        }

        public double ProjectCached(float3 position, double from = 0.0, double to = 1.0)
        {
            CachedProjection.Project(_data, position, from, to, out var nearest);
            return nearest.Percent;
        }

        public NearestPoint ProjectPointCached(float3 position, double from = 0.0, double to = 1.0)
        {
            CachedProjection.Project(_data, position, from, to, out var nearest);
            return nearest;
        }

        public void ProjectCached(float3 position, out CurveSample sample, double from = 0.0, double to = 1.0)
        {
            CachedProjection.ProjectSample(_data, position, from, to, out sample);
        }

        public void ProjectCached(float3* positions, NearestPoint* results, int count, double from = 0.0, double to = 1.0)
        {
            CachedProjection.ProjectBatch(_data, positions, results, count, from, to);
        }

        public void ProjectCached(ReadOnlySpan<float3> positions, Span<NearestPoint> results, double from = 0.0, double to = 1.0)
        {
            fixed (float3* input = positions)
            fixed (NearestPoint* output = results)
            {
                CachedProjection.ProjectBatch(_data, input, output, math.min(positions.Length, results.Length), from, to);
            }
        }

        public void ProjectCached(NativeArray<float3> positions, NativeArray<NearestPoint> results, double from = 0.0, double to = 1.0)
        {
            ProjectCached(positions.AsReadOnlySpan(), results.AsSpan(), from, to);
        }
    }
}
