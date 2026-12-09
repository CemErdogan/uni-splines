using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public sealed partial class SplineContainer
    {
        const float CloseWeldDistance = 1e-4f;
        const int MinClosedPoints = 3;
        const float SplitEndTolerance = 1e-5f;
        const double SplitSolveTolerance = 1e-9;

        public bool Close()
        {
            if (_closed) return true;
            var points = CopyStored();
            var welded = SplineOps.WeldClosingPoint(points, CloseWeldDistance);
            var closable = points.Length >= MinClosedPoints;
            if (closable)
            {
                if (welded)
                {
                    var removed = points.Length;
                    var node = GetNode(removed);
                    if (!ReferenceEquals(node, null) && ReferenceEquals(GetNode(0), null)) node.ShiftConnections(this, removed, -removed);
                    ReplaceStored(points.AsArray().AsReadOnlySpan());
                }
                Closed = true;
            }
            points.Dispose();
            return closable;
        }

        public void Break()
        {
            Break(0);
        }

        public void Break(int at)
        {
            if (!_closed) return;
            var count = PointCount;
            if (count > 0)
            {
                at = SplineMath.Wrap(at, count);
                var points = new NativeList<ControlPoint>(count + 1, Allocator.Temp);
                SplineOps.Break(StoredPoints, at, points);
                NodesRemapped(count, at, false);
                ReplaceStored(points.AsArray().AsReadOnlySpan());
                points.Dispose();
            }
            Closed = false;
        }

        public void Reverse()
        {
            var count = PointCount;
            if (count < 2) return;
            var points = CopyStored();
            SplineOps.Reverse(points.AsArray().AsSpan());
            NodesRemapped(count, 0, true);
            ReplaceStored(points.AsArray().AsReadOnlySpan());
            points.Dispose();
        }

        public void ConvertToBezier()
        {
            if (_type != SplineType.CatmullRom) return;
            var points = CopyStored();
            SplineOps.CatmullRomToBezier(points.AsArray().AsSpan(), _closed, _knotParameterization);
            ReplaceStored(points.AsArray().AsReadOnlySpan());
            points.Dispose();
            Type = SplineType.Bezier;
        }

        public void Split(double percent, SplineContainer destination)
        {
            if (!Ready() || _native.SegmentCount == 0) return;
            Locate(percent, out var segment, out var u);
            if (_closed)
            {
                OpenAt(segment, u);
                return;
            }
            if (destination == null || ReferenceEquals(destination, this)) return;
            var count = _native.PointCount;
            var first = new NativeList<ControlPoint>(count + 1, Allocator.Temp);
            var second = new NativeList<ControlPoint>(count + 1, Allocator.Temp);
            SplineOps.Split(StoredPoints, _type, false, _knotParameterization, segment, u, first, second);
            if (first.Length >= 2 && second.Length >= 2)
            {
                var splitIndex = first.Length - 1;
                if (first.Length + second.Length == count + 2) NodesInserted(splitIndex);
                NodesMoved(splitIndex, destination);
                if (_space == SplineSpace.Local) ConvertList(second, true);
                destination.Type = _type;
                destination.KnotParameterization = _knotParameterization;
                destination.Closed = false;
                destination.SetPoints(second.AsArray().AsReadOnlySpan(), SplineSpace.World);
                ReplaceStored(first.AsArray().AsReadOnlySpan());
            }
            first.Dispose();
            second.Dispose();
        }

        public void Merge(SplineContainer other, SplineOps.Endpoint thisEnd, SplineOps.Endpoint otherEnd, bool weld)
        {
            if (other == null || ReferenceEquals(other, this)) return;
            var count = PointCount;
            var otherPoints = new NativeList<ControlPoint>(other.PointCount, Allocator.Temp);
            other.GetPoints(otherPoints, SplineSpace.World);
            if (_space == SplineSpace.Local) ConvertList(otherPoints, false);
            var merged = new NativeList<ControlPoint>(count + otherPoints.Length, Allocator.Temp);
            SplineOps.Merge(StoredPoints, thisEnd, otherPoints.AsArray().AsReadOnlySpan(), otherEnd, weld, merged);
            if (thisEnd == SplineOps.Endpoint.Start) NodesShifted(merged.Length - count);
            ReplaceStored(merged.AsArray().AsReadOnlySpan());
            Closed = false;
            otherPoints.Dispose();
            merged.Dispose();
        }

        void OpenAt(int segment, float u)
        {
            if (u <= SplitEndTolerance || u >= 1f - SplitEndTolerance)
            {
                Break(u <= SplitEndTolerance ? segment : segment + 1);
                return;
            }
            var points = new NativeList<ControlPoint>(PointCount + 1, Allocator.Temp);
            var index = SplineOps.Insert(StoredPoints, _type, true, _knotParameterization, segment, u, points);
            NodesInserted(index);
            ReplaceStored(points.AsArray().AsReadOnlySpan());
            points.Dispose();
            Break(index);
        }

        void Locate(double percent, out int segment, out float u)
        {
            var segmentCount = _native.SegmentCount;
            percent = _closed ? percent - math.floor(percent) : math.clamp(percent, 0.0, 1.0);
            var distances = _native.SegmentDistances;
            var total = distances[segmentCount];
            if (_sampleMode != SampleMode.Uniform || total <= 0.0)
            {
                var scaled = percent * segmentCount;
                segment = math.clamp((int)scaled, 0, segmentCount - 1);
                u = (float)math.saturate(scaled - segment);
                return;
            }
            var distance = percent * total;
            var low = 0;
            var high = segmentCount - 1;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (distances[middle] <= distance) low = middle;
                else high = middle - 1;
            }
            segment = low;
            var arc = _native.Arcs[segment];
            double length = arc.Length;
            var local = distance - distances[segment];
            if (length <= 0.0 || local <= 0.0)
            {
                u = 0f;
                return;
            }
            if (local >= length)
            {
                u = 1f;
                return;
            }
            var curve = new ArcLength(_native.Segments[segment]);
            u = (float)math.saturate(curve.Solve(0.0, 1.0, local, arc.SplitU, local / length, SplitSolveTolerance * length));
        }

        NativeList<ControlPoint> CopyStored()
        {
            var source = StoredPoints;
            var points = new NativeList<ControlPoint>(source.Length, Allocator.Temp);
            points.ResizeUninitialized(source.Length);
            source.CopyTo(points.AsArray().AsSpan());
            return points;
        }

        void ConvertList(NativeList<ControlPoint> points, bool toWorld)
        {
            var matrix = TransformMatrix;
            var span = points.AsArray().AsSpan();
            for (var i = 0; i < span.Length; i++) span[i] = Convert(span[i], matrix, toWorld);
        }
    }
}
