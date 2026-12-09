using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public sealed class ShapePreview : IDisposable
    {
        NativeSpline _spline;
        NativeList<ControlPoint> _points;
        SplineSpace _space;

        public bool Active { get; private set; }

        public SplineType Type { get; private set; }

        public bool Closed { get; private set; }

        public SplineSpace Space => _space;

        public ReadOnlySpan<ControlPoint> Points => _points.IsCreated ? _points.AsArray().AsReadOnlySpan() : ReadOnlySpan<ControlPoint>.Empty;

        public ReadOnlySpan<CubicSegment> Segments => Active ? _spline.Segments : ReadOnlySpan<CubicSegment>.Empty;

        public NativeList<ControlPoint> Buffer
        {
            get
            {
                if (!_points.IsCreated) _points = new NativeList<ControlPoint>(16, Allocator.Persistent);
                return _points;
            }
        }

        public void Show(SplineType type, bool closed, SplineSpace space, float4x4 localToWorld)
        {
            if (!_spline.IsCreated) _spline = new NativeSpline(Allocator.Persistent);
            Type = type;
            Closed = closed;
            _space = space;
            _spline.Type = type;
            _spline.Closed = closed;
            _spline.BakeSamples = false;
            _spline.SetTransform(space == SplineSpace.Local ? localToWorld : float4x4.identity);
            _spline.SetPoints(Points);
            _spline.Rebuild();
            Active = true;
        }

        public void Apply(SplineContainer container, string name)
        {
            if (!Active || container == null) return;
            SplineUndo.Record(container, name);
            container.Type = Type;
            container.SetPoints(Points, _space);
            container.Closed = Closed;
            SplineUndo.Finish(container);
            Active = false;
        }

        public void Revert()
        {
            Active = false;
        }

        public void Dispose()
        {
            Active = false;
            if (_spline.IsCreated) _spline.Dispose();
            if (_points.IsCreated) _points.Dispose();
        }
    }
}
