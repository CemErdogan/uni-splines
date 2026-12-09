using Unity.Mathematics;

namespace UniSplines.Editor
{
    internal static class RegionMath
    {
        public static double Percent(in ModifierRegion region, float t)
        {
            return Range(region).Unclip(t);
        }

        public static float Fraction(in ModifierRegion region, double percent)
        {
            return (float)Range(region).Clip(percent);
        }

        public static ModifierRegion Slide(in ModifierRegion region, double delta)
        {
            var result = region;
            if (delta == 0.0) return result;
            var span = Range(region).Span;
            if (span >= 1.0 - 1e-9) return result;
            result.Start = Wrap(region.Start + delta);
            result.End = Wrap(result.Start + span);
            return result;
        }

        public static ModifierRegion SetStart(in ModifierRegion region, double percent, bool allowWrap)
        {
            var result = region;
            result.Start = math.clamp(percent, 0.0, 1.0);
            if (!allowWrap && result.Start > result.End) result.Start = result.End;
            return result;
        }

        public static ModifierRegion SetEnd(in ModifierRegion region, double percent, bool allowWrap)
        {
            var result = region;
            result.End = math.clamp(percent, 0.0, 1.0);
            if (!allowWrap && result.End < result.Start) result.End = result.Start;
            return result;
        }

        static ClipRange Range(in ModifierRegion region)
        {
            return new ClipRange(region.Start, region.End);
        }

        static double Wrap(double percent)
        {
            if (percent >= 0.0 && percent <= 1.0) return percent;
            return percent - math.floor(percent);
        }
    }
}
