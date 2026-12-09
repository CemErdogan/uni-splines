using Unity.Mathematics;

namespace UniSplines
{
    enum TracerKind : byte
    {
        Fixed,
        Follower,
        Positioner
    }

    unsafe struct TracerState
    {
        public const int TriggerInterest = 1;
        public const int NodeInterest = 2;
        public const int BoundaryInterest = 4;
        public const int MotionInterest = 8;

        public double ClipFrom;
        public double ClipTo;
        public double Distance;
        public double Target;
        public SpeedKey* SpeedKeys;
        public ModifierSet* Modifiers;
        public TracerClip Clip;
        public CurveSample Sample;
        public MotionData Motion;
        public quaternion BaseRotation;
        public float3 BasePosition;
        public uint Version;
        public int Slot;
        public int Direction;
        public int EventMask;
        public int SpeedKeyCount;
        public float SpeedBlend;
        public float Speed;
        public float Duration;
        public FollowMode FollowMode;
        public FollowWrap Wrap;
        public TracerKind Kind;
        public bool Stale;
        public bool Rebound;
        public bool Follow;
        public bool TargetIsPercent;
        public bool FaceDirection;
        public bool HasBase;
    }

    struct TracerClip
    {
        public double From;
        public double To;
        public double Origin;
        public double Total;
        public double Length;
        public bool Wraps;
    }

    struct TracerPose
    {
        public float3 Position;
        public quaternion Rotation;
        public float3 Scale;
    }

    enum TracerMoveKind : byte
    {
        Auto,
        Relative,
        Distance,
        Percent,
        Global,
        Nearest
    }

    struct TracerMove
    {
        public double Value;
        public float DeltaTime;
        public TracerMoveKind Kind;

        public TracerMove(TracerMoveKind kind, double value, float deltaTime = 0f)
        {
            Kind = kind;
            Value = value;
            DeltaTime = deltaTime;
        }
    }
}
