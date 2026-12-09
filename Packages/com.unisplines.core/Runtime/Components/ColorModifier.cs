using System;
using UnityEngine;

namespace UniSplines
{
    public enum ColorModifierMode
    {
        Lerp,
        Multiply,
        Add,
        Subtract
    }

    [Serializable]
    public struct ColorKey
    {
        public ModifierRegion Region;
        public Color Color;
        public ColorModifierMode Mode;

        public ColorKey(in ModifierRegion region, Color color, ColorModifierMode mode = ColorModifierMode.Lerp)
        {
            Region = region;
            Color = color;
            Mode = mode;
        }
    }

    [Serializable]
    public sealed class ColorModifier : ModifierGroup<ColorKey>
    {
    }
}
