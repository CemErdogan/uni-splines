namespace UniSplines.Editor
{
    public static class MorphWeights
    {
        public static void ShowOnly(SplineBlend morph, int selected)
        {
            for (var i = 1; i < morph.ChannelCount; i++) morph.SetWeight(i, i == selected ? 1f : 0f);
        }

        public static bool Mismatch(SplineBlend morph, int channel)
        {
            var spline = morph.Spline;
            return spline != null && morph.GetPointCount(channel) != spline.PointCount;
        }
    }
}
