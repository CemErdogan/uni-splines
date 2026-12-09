using System;

namespace UniSplines
{
    public enum SpeedModifierMode
    {
        Add,
        Multiply
    }

    [Serializable]
    public struct SpeedKey
    {
        public ModifierRegion Region;
        public float Value;
        public SpeedModifierMode Mode;

        public SpeedKey(in ModifierRegion region, float value, SpeedModifierMode mode = SpeedModifierMode.Add)
        {
            Region = region;
            Value = value;
            Mode = mode;
        }
    }

    [Serializable]
    public sealed class SpeedModifier : ModifierGroup<SpeedKey>
    {
    }
}
