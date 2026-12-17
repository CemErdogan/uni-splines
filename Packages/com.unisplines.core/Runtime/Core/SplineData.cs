using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    unsafe struct SplineData
    {
        public UnsafeList<ControlPoint> Points;
        public UnsafeList<CubicSegment> Segments;
        public UnsafeList<SegmentAttributes> Attributes;
        public UnsafeList<CubicSegment> RigidSegments;
        public UnsafeList<SegmentAttributes> RigidAttributes;
        public UnsafeList<SegmentArc> Arcs;
        public UnsafeList<float> DirectionThresholds;
        public UnsafeList<SegmentBox> Boxes;
        public UnsafeList<SegmentBox> BlockBoxes;
        public int BlocksDirtyFrom;
        public UnsafeList<double> Distances;
        public UnsafeList<int> Buckets;
        public UnsafeList<float> ValueEase;
        public UnsafeList<float> NormalEase;
        public UnsafeList<BakedSample> Samples;
        public UnsafeList<float3> SampleUps;
        public UnsafeList<BakedSample> RigidSamples;
        public UnsafeList<float3> RigidSampleUps;
        public UnsafeList<float4> SampleColors;
        public UnsafeList<double> SampleParameters;
        public UnsafeList<float> SampleLocalDistances;
        public UnsafeList<int> SegmentSampleStarts;
        public UnsafeList<SegmentFrame> Frames;
        public UnsafeList<SegmentFrame> RigidFrames;
        public AllocatorManager.AllocatorHandle Allocator;
        public float4x4 LocalToWorld;
        public TransformParts Transform;
        public float3 ShapeFallbackForward;
        public float3 ShapePlaneUp;
        public float3 WorldFallbackForward;
        public float3 WorldPlaneUp;
        public SplineType Type;
        public SampleMode SampleMode;
        public FrameMode FrameMode;
        public float KnotParameterization;
        public int SampleRate;
        public float AdaptiveAngle;
        public bool BakeSamples;
        public bool Closed;
        public bool LinearAverageDirection;
        public bool Is2D;
        public bool RefineArcLength;
        public bool AllDirty;
        public bool OutputChanged;
        public bool TransformChanged;
        public bool SampleCountChanged;
        public bool InverseCells;
        public bool MissingCells;
        public int CellsDemanded;
        public double BucketDrift;
        public int DirtyFirst;
        public int DirtyLast;
        public uint Version;

        public bool WantsCells => InverseCells || CellsDemanded != 0 || SampleMode == SampleMode.Uniform;

        public CubicSegment* WorldSegments => Transform.RigidIsIdentity ? Segments.Ptr : RigidSegments.Ptr;

        public SegmentAttributes* WorldAttributes => Transform.RigidIsIdentity ? Attributes.Ptr : RigidAttributes.Ptr;

        public BakedSample* WorldSamples => Transform.RigidIsIdentity ? Samples.Ptr : RigidSamples.Ptr;

        public float3* WorldSampleUps => Transform.RigidIsIdentity ? SampleUps.Ptr : RigidSampleUps.Ptr;

        public SegmentFrame* WorldFrames => Transform.RigidIsIdentity ? Frames.Ptr : RigidFrames.Ptr;

        public EvaluationSpace WorldSpace => new EvaluationSpace(WorldSegments, WorldAttributes, WorldFrames, DirectionThresholds.Ptr, WorldFallbackForward, WorldPlaneUp);

        public EvaluationSpace ShapeSpace => new EvaluationSpace(Segments.Ptr, Attributes.Ptr, Frames.Ptr, DirectionThresholds.Ptr, ShapeFallbackForward, ShapePlaneUp);

        public float3 Flatten(float3 value)
        {
            return Is2D ? new float3(value.xy, 0f) : value;
        }

        public float3 ToShape(float3 value)
        {
            return math.mul(Transform.Shape, Flatten(value));
        }

        public float3 ShapeNormal(float3 normal)
        {
            return math.mul(Transform.ShapeNormal, normal);
        }

        public float3 RigidPoint(float3 value)
        {
            return math.mul(Transform.Rotation, value) + Transform.Translation;
        }

        public float3 RigidVector(float3 value)
        {
            return math.mul(Transform.Rotation, value);
        }

        public void MarkPointDirty(int index)
        {
            if (index < DirtyFirst) DirtyFirst = index;
            if (index > DirtyLast) DirtyLast = index;
        }

        public void ClearDirty()
        {
            AllDirty = false;
            OutputChanged = false;
            SampleCountChanged = false;
            DirtyFirst = int.MaxValue;
            DirtyLast = int.MinValue;
        }
    }
}
