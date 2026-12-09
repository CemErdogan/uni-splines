using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public sealed unsafe partial class SplineContainer
    {
        const double PointIndexTolerance = 1e-9;

        public int PointCount => _native.IsCreated ? _native.PointCount : _points.Length;

        ReadOnlySpan<ControlPoint> StoredPoints => _native.IsCreated ? _native.Points : _points;

        public ControlPoint GetPoint(int index, SplineSpace space = SplineSpace.World)
        {
            var points = StoredPoints;
            if ((uint)index >= (uint)points.Length) return default;
            if (space == _space) return points[index];
            return Convert(points[index], TransformMatrix, _space == SplineSpace.Local);
        }

        public void SetPoint(int index, in ControlPoint point, SplineSpace space = SplineSpace.World)
        {
            var stored = space == _space ? point : Convert(point, TransformMatrix, _space == SplineSpace.World);
            if (!_native.IsCreated)
            {
                if ((uint)index >= (uint)_points.Length || _points[index].Equals(stored)) return;
                _points[index] = stored;
                if (_nodes.Count != 0) SyncNode(index);
                return;
            }
            if ((uint)index >= (uint)_native.PointCount || _native.Points[index].Equals(stored)) return;
            _native.SetPoint(index, stored);
            if (Application.isPlaying) _pointsDiverged = true;
            else if ((uint)index < (uint)_points.Length) _points[index] = stored;
            MarkDirty();
            if (_nodes.Count != 0) SyncNode(index);
        }

        public int GetPoints(Span<ControlPoint> destination, SplineSpace space = SplineSpace.World)
        {
            var points = StoredPoints;
            var count = math.min(points.Length, destination.Length);
            points.Slice(0, count).CopyTo(destination);
            if (space == _space) return count;
            fixed (ControlPoint* converted = destination)
            {
                Convert(converted, count, TransformMatrix, _space == SplineSpace.Local);
            }
            return count;
        }

        public void GetPoints(NativeList<ControlPoint> destination, SplineSpace space = SplineSpace.World)
        {
            destination.ResizeUninitialized(PointCount);
            GetPoints(destination.AsArray().AsSpan(), space);
        }

        public ControlPoint[] GetPointsArray(SplineSpace space = SplineSpace.World)
        {
            var points = new ControlPoint[PointCount];
            GetPoints(points, space);
            return points;
        }

        public void SetPoints(ReadOnlySpan<ControlPoint> points, SplineSpace space = SplineSpace.World)
        {
            TrimNodes(points.Length);
            if (!_native.IsCreated)
            {
                _points = points.ToArray();
                if (space != _space) ConvertSerialized(_space == SplineSpace.World);
                return;
            }
            _native.SetPoints(points);
            if (space != _space) ConvertNative(_space == SplineSpace.World);
            PointsReplaced();
        }

        public void SetPoints(NativeArray<ControlPoint> points, SplineSpace space = SplineSpace.World)
        {
            SetPoints(points.AsReadOnlySpan(), space);
        }

        public void AddPoint(in ControlPoint point, SplineSpace space = SplineSpace.World)
        {
            InsertPoint(PointCount, point, space);
        }

        public void InsertPoint(int index, in ControlPoint point, SplineSpace space = SplineSpace.World)
        {
            var stored = space == _space ? point : Convert(point, TransformMatrix, _space == SplineSpace.World);
            var source = StoredPoints;
            var count = source.Length;
            index = math.clamp(index, 0, count);
            var buffer = new NativeArray<ControlPoint>(count + 1, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var target = buffer.AsSpan();
            source.Slice(0, index).CopyTo(target);
            target[index] = stored;
            NodesInserted(index);
            source.Slice(index).CopyTo(target.Slice(index + 1));
            ReplaceStored(target);
            buffer.Dispose();
        }

        public void RemovePoint(int index)
        {
            var source = StoredPoints;
            var count = source.Length;
            if ((uint)index >= (uint)count) return;
            var buffer = new NativeArray<ControlPoint>(count - 1, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var target = buffer.AsSpan();
            source.Slice(0, index).CopyTo(target);
            source.Slice(index + 1).CopyTo(target.Slice(index));
            NodesRemoved(index);
            ReplaceStored(target);
            buffer.Dispose();
        }

        public float3 GetPointPosition(int index, SplineSpace space = SplineSpace.World)
        {
            return GetPoint(index, space).Position;
        }

        public void SetPointPosition(int index, float3 position, SplineSpace space = SplineSpace.World)
        {
            if ((uint)index >= (uint)PointCount) return;
            var point = GetPoint(index, space);
            point.Position = position;
            SetPoint(index, point, space);
        }

        public float3 GetPointTangentIn(int index, SplineSpace space = SplineSpace.World)
        {
            return GetPoint(index, space).TangentIn;
        }

        public void SetPointTangentIn(int index, float3 tangent, SplineSpace space = SplineSpace.World)
        {
            if ((uint)index >= (uint)PointCount) return;
            var point = GetPoint(index, space);
            point.SetTangentIn(tangent);
            SetPoint(index, point, space);
        }

        public float3 GetPointTangentOut(int index, SplineSpace space = SplineSpace.World)
        {
            return GetPoint(index, space).TangentOut;
        }

        public void SetPointTangentOut(int index, float3 tangent, SplineSpace space = SplineSpace.World)
        {
            if ((uint)index >= (uint)PointCount) return;
            var point = GetPoint(index, space);
            point.SetTangentOut(tangent);
            SetPoint(index, point, space);
        }

        public void SetPointTangents(int index, float3 tangentIn, float3 tangentOut, SplineSpace space = SplineSpace.World)
        {
            if ((uint)index >= (uint)PointCount) return;
            var point = GetPoint(index, space);
            point.TangentIn = tangentIn;
            point.TangentOut = tangentOut;
            point.Mode = SplineOps.Relax(point.Mode, tangentIn, tangentOut);
            SetPoint(index, point, space);
        }

        public float3 GetPointNormal(int index, SplineSpace space = SplineSpace.World)
        {
            return GetPoint(index, space).Normal;
        }

        public void SetPointNormal(int index, float3 normal, SplineSpace space = SplineSpace.World)
        {
            if ((uint)index >= (uint)PointCount) return;
            var point = GetPoint(index, space);
            point.Normal = normal;
            SetPoint(index, point, space);
        }

        public float GetPointSize(int index, SplineSpace space = SplineSpace.World)
        {
            return GetPoint(index, space).Size;
        }

        public void SetPointSize(int index, float size, SplineSpace space = SplineSpace.World)
        {
            if ((uint)index >= (uint)PointCount) return;
            var point = GetPoint(index, space);
            point.Size = size;
            SetPoint(index, point, space);
        }

        public Color GetPointColor(int index)
        {
            return GetPoint(index, _space).Color;
        }

        public void SetPointColor(int index, Color color)
        {
            if ((uint)index >= (uint)PointCount) return;
            var point = GetPoint(index, _space);
            point.Color = color;
            SetPoint(index, point, _space);
        }

        public double GetPointPercent(int index)
        {
            if (!Ready()) return 0.0;
            var segmentCount = _native.SegmentCount;
            if (segmentCount == 0) return 0.0;
            index = math.clamp(index, 0, _native.PointCount - 1);
            if (_sampleMode != SampleMode.Uniform) return (double)index / segmentCount;
            var distances = _native.SegmentDistances;
            var total = distances[segmentCount];
            return total > 0.0 ? distances[index] / total : (double)index / segmentCount;
        }

        public int PercentToPointIndex(double percent, Direction direction = Direction.Forward)
        {
            if (!Ready()) return 0;
            var segmentCount = _native.SegmentCount;
            var pointCount = _native.PointCount;
            if (segmentCount == 0) return 0;
            percent = _closed ? percent - math.floor(percent) : math.clamp(percent, 0.0, 1.0);
            var position = PointPosition(percent, segmentCount);
            var nearest = math.round(position);
            if (math.abs(position - nearest) < PointIndexTolerance) position = nearest;
            var index = (int)(direction == Direction.Forward ? math.floor(position) : math.ceil(position));
            if (_closed) return SplineMath.Wrap(index, pointCount);
            return math.clamp(index, 0, pointCount - 1);
        }

        double PointPosition(double percent, int segmentCount)
        {
            if (_sampleMode != SampleMode.Uniform) return percent * segmentCount;
            var distances = _native.SegmentDistances;
            var total = distances[segmentCount];
            if (total <= 0.0) return percent * segmentCount;
            var distance = percent * total;
            var low = 0;
            var high = segmentCount - 1;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (distances[middle] <= distance) low = middle;
                else high = middle - 1;
            }
            var length = distances[low + 1] - distances[low];
            return low + (length > 0.0 ? math.saturate((distance - distances[low]) / length) : 0.0);
        }

        float4x4 TransformMatrix => CachedTransform.localToWorldMatrix;

        static ControlPoint Convert(ControlPoint point, in float4x4 matrix, bool toWorld)
        {
            Convert(&point, 1, matrix, toWorld);
            return point;
        }

        static void Convert(ControlPoint* points, int count, in float4x4 matrix, bool toWorld)
        {
            if (toWorld) PointTransform.ToWorld(matrix, points, count);
            else PointTransform.ToLocal(matrix, points, count);
        }

        void ConvertStoredPoints(bool toWorld)
        {
            if (_native.IsCreated)
            {
                ConvertNative(toWorld);
                PointsReplaced();
                return;
            }
            ConvertSerialized(toWorld);
        }

        void ConvertNative(bool toWorld)
        {
            var data = _native.Data;
            Convert(data->Points.Ptr, data->Points.Length, TransformMatrix, toWorld);
            data->AllDirty = true;
        }

        void ConvertSerialized(bool toWorld)
        {
            fixed (ControlPoint* points = _points)
            {
                Convert(points, _points.Length, TransformMatrix, toWorld);
            }
        }

        void ReplaceStored(ReadOnlySpan<ControlPoint> points)
        {
            TrimNodes(points.Length);
            if (!_native.IsCreated)
            {
                _points = points.ToArray();
                return;
            }
            _native.SetPoints(points);
            PointsReplaced();
        }

        void PointsReplaced()
        {
            if (Application.isPlaying) _pointsDiverged = true;
            else StoreNativePoints();
            MarkDirty();
            if (_nodes.Count != 0) SyncNodes();
        }

        void StoreNativePoints()
        {
            var source = _native.Points;
            if (_points == null || _points.Length != source.Length) _points = new ControlPoint[source.Length];
            source.CopyTo(_points);
            _pointsDiverged = false;
        }
    }
}
