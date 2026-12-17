using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    public sealed unsafe partial class SplineContainer
    {
        PolylineState _polyline;

        public bool SetPolyline(ReadOnlySpan<float3> polyline, in PolylineFit fit, SplineSpace space = SplineSpace.World)
        {
            if (!_native.IsCreated) return SetPolylineStored(polyline, fit, space);
            if (!_polyline.IsCreated) _polyline = PolylineState.Create();
            var conversion = space == _space ? 0 : _space == SplineSpace.World ? 1 : -1;
            var matrix = conversion != 0 ? TransformMatrix : float4x4.identity;
            var data = _native.Data;
            var state = _polyline;
            int applied;
            fixed (float3* input = polyline)
            {
                PolylineFitter.Apply(input, polyline.Length, fit, matrix, conversion, ref state, &data->Points, out applied);
            }
            _polyline = state;
            if (applied == 0) return false;
            data->AllDirty = true;
            TrimNodes(data->Points.Length);
            PointsReplaced();
            return true;
        }

        public bool SetPolyline(NativeArray<float3> polyline, in PolylineFit fit, SplineSpace space = SplineSpace.World)
        {
            return SetPolyline(polyline.AsReadOnlySpan(), fit, space);
        }

        bool SetPolylineStored(ReadOnlySpan<float3> polyline, in PolylineFit fit, SplineSpace space)
        {
            var state = PolylineState.Create();
            var points = new UnsafeList<ControlPoint>(polyline.Length, Allocator.Temp);
            fixed (float3* input = polyline)
            {
                PolylineFitter.Apply(input, polyline.Length, fit, float4x4.identity, 0, ref state, &points, out _);
            }
            SetPoints(new ReadOnlySpan<ControlPoint>(points.Ptr, points.Length), space);
            points.Dispose();
            state.Dispose();
            return true;
        }
    }
}
