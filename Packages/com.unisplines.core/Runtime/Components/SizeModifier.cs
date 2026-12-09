using System;

namespace UniSplines
{
    [Serializable]
    public struct SizeKey
    {
        public ModifierRegion Region;
        public float Size;

        public SizeKey(in ModifierRegion region, float size)
        {
            Region = region;
            Size = size;
        }
    }

    [Serializable]
    public sealed class SizeModifier : ModifierGroup<SizeKey>
    {
    }
}
