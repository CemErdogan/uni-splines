using System;
using Unity.Mathematics;

namespace UniSplines
{
    [Serializable]
    public struct OffsetKey
    {
        public ModifierRegion Region;
        public float2 Offset;

        public OffsetKey(in ModifierRegion region, float2 offset)
        {
            Region = region;
            Offset = offset;
        }
    }

    [Serializable]
    public sealed class OffsetModifier : ModifierGroup<OffsetKey>
    {
    }
}
