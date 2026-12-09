using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public struct SplineBlob
    {
        public BlobArray<ControlPoint> Points;
        public BlobArray<float> ValueEase;
        public BlobArray<float> NormalEase;
        public float4x4 LocalToWorld;
        public SplineType Type;
        public SampleMode SampleMode;
        public FrameMode FrameMode;
        public int SampleRate;
        public float AdaptiveAngle;
        public float KnotParameterization;
        public byte LocalSpace;
        public byte Closed;
        public byte LinearAverageDirection;
        public byte Is2D;
        public byte RefineArcLength;
        public byte BakeSamples;

        public static BlobAssetReference<SplineBlob> Create(SplineContainer container, Allocator allocator)
        {
            var builder = new BlobBuilder(Allocator.Temp);
            ref var root = ref builder.ConstructRoot<SplineBlob>();
            var points = builder.Allocate(ref root.Points, container.PointCount);
            for (var i = 0; i < points.Length; i++) points[i] = container.GetPoint(i, container.Space);
            BakeEase(ref builder, ref root.ValueEase, container.ValueEase);
            BakeEase(ref builder, ref root.NormalEase, container.NormalEase);
            root.LocalToWorld = container.transform.localToWorldMatrix;
            root.Type = container.Type;
            root.SampleMode = container.SampleMode;
            root.FrameMode = container.FrameMode;
            root.SampleRate = container.SampleRate;
            root.AdaptiveAngle = container.AdaptiveAngle;
            root.KnotParameterization = container.KnotParameterization;
            root.LocalSpace = (byte)(container.Space == SplineSpace.Local ? 1 : 0);
            root.Closed = (byte)(container.Closed ? 1 : 0);
            root.LinearAverageDirection = (byte)(container.LinearAverageDirection ? 1 : 0);
            root.Is2D = (byte)(container.Is2D ? 1 : 0);
            root.RefineArcLength = (byte)(container.RefineArcLength ? 1 : 0);
            root.BakeSamples = (byte)(container.BakeSamples ? 1 : 0);
            var blob = builder.CreateBlobAssetReference<SplineBlob>(allocator);
            builder.Dispose();
            return blob;
        }

        static unsafe void BakeEase(ref BlobBuilder builder, ref BlobArray<float> table, AnimationCurve curve)
        {
            var length = curve == null || curve.length < 2 ? 0 : CurveTable.EaseSize;
            var values = builder.Allocate(ref table, length);
            if (length > 0) CurveTable.Bake(curve, new System.Span<float>(values.GetUnsafePtr(), length));
        }

        public unsafe NativeSpline CreateSpline(in float4x4 localToWorld, AllocatorManager.AllocatorHandle allocator)
        {
            var spline = new NativeSpline(allocator);
            spline.Type = Type;
            spline.SampleMode = SampleMode;
            spline.SampleRate = SampleRate;
            spline.AdaptiveAngle = AdaptiveAngle;
            spline.Closed = Closed != 0;
            spline.KnotParameterization = KnotParameterization;
            spline.LinearAverageDirection = LinearAverageDirection != 0;
            spline.Is2D = Is2D != 0;
            spline.RefineArcLength = RefineArcLength != 0;
            spline.BakeSamples = BakeSamples != 0;
            spline.FrameMode = FrameMode;
            spline.SetValueEase(new System.ReadOnlySpan<float>(ValueEase.GetUnsafePtr(), ValueEase.Length));
            spline.SetNormalEase(new System.ReadOnlySpan<float>(NormalEase.GetUnsafePtr(), NormalEase.Length));
            spline.SetTransform(LocalSpace != 0 ? localToWorld : float4x4.identity);
            spline.SetPoints(new System.ReadOnlySpan<ControlPoint>(Points.GetUnsafePtr(), Points.Length));
            spline.Rebuild();
            return spline;
        }
    }
}
