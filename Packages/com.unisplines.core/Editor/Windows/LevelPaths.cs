using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public sealed class LevelPaths : IDisposable
    {
        public const int MaxSamplesPerSpline = 16384;

        NativeList<float4> _points = new NativeList<float4>(256, Allocator.Persistent);
        NativeList<int2> _segments = new NativeList<int2>(256, Allocator.Persistent);

        public NativeArray<float4> Points => _points.AsArray();

        public NativeArray<int2> Segments => _segments.AsArray();

        public int SegmentCount => _segments.Length;

        public void Clear()
        {
            _points.Clear();
            _segments.Clear();
        }

        public void AddPolyline(ReadOnlySpan<float4> points, bool closed)
        {
            if (points.Length == 0) return;
            var start = _points.Length;
            for (var i = 0; i < points.Length; i++) _points.Add(points[i]);
            if (points.Length == 1)
            {
                _segments.Add(new int2(start, start));
                return;
            }
            for (var i = 1; i < points.Length; i++) _segments.Add(new int2(start + i - 1, start + i));
            if (closed && points.Length > 2) _segments.Add(new int2(start + points.Length - 1, start));
        }

        public void AddSpline(NativeSpline spline, float spacing)
        {
            if (!spline.IsCreated || spline.PointCount == 0) return;
            var count = math.clamp((int)math.ceil(spline.Length / math.max(spacing, 1e-4f)) + 1, 2, MaxSamplesPerSpline);
            var samples = new NativeArray<CurveSample>(count, Allocator.Temp);
            var points = new NativeArray<float4>(count, Allocator.Temp);
            spline.EvaluateUniform(0.0, 1.0, samples);
            for (var i = 0; i < count; i++) points[i] = new float4(samples[i].Position, samples[i].Size);
            AddPolyline(points.AsReadOnlySpan(), false);
            samples.Dispose();
            points.Dispose();
        }

        public void Dispose()
        {
            if (_points.IsCreated) _points.Dispose();
            if (_segments.IsCreated) _segments.Dispose();
        }
    }
}
