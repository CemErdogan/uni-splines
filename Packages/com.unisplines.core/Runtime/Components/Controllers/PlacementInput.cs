using Unity.Mathematics;

namespace UniSplines
{
    unsafe struct PlacementInput
    {
        public ClipRange Clip;
        public bool FullLoop;
        public bool Closed;
        public double Origin;
        public double ClipLength;
        public SpawnMethod SpawnMethod;
        public Positioning Positioning;
        public bool Uniform;
        public double EvaluateOffset;
        public float MinDistance;
        public float MaxDistance;
        public float3 Offset;
        public float3 MinOffset;
        public float3 MaxOffset;
        public bool RandomizeOffset;
        public float3 Rotation;
        public float3 MinRotation;
        public float3 MaxRotation;
        public bool RandomizeRotation;
        public float3 Scale;
        public float3 MinScale;
        public float3 MaxScale;
        public bool RandomizeScale;
        public bool UniformScale;
        public bool ApplyRotation;
        public bool ApplyScale;
        public bool ShellOffset;
        public bool RotateByOffset;
        public uint Seed;
        public RuleData OffsetRule;
        public RuleData RotationRule;
        public RuleData ScaleRule;
        public float3 MeshCenter;
        public float3 MeshExtents;
        public ModifierSet* Modifiers;
    }
}
