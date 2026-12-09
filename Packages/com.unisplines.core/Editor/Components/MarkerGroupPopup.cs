using System.Collections.Generic;

namespace UniSplines.Editor
{
    public static class MarkerGroupPopup
    {
        public const string AllLabel = "All";

        public static int Build(SplineContainer spline, int stored, List<string> labels)
        {
            labels.Clear();
            labels.Add(AllLabel);
            var count = spline != null ? spline.MarkerGroupCount : 0;
            for (var i = 0; i < count; i++)
            {
                var name = spline.GetMarkerGroup(i).Name;
                labels.Add(string.IsNullOrEmpty(name) ? "Group " + i : i + ": " + name);
            }
            if (stored < 0) return 0;
            if (stored < count) return stored + 1;
            labels.Add("Group " + stored + " (missing)");
            return labels.Count - 1;
        }

        public static int ToGroup(int selected, int groupCount, int stored)
        {
            if (selected <= 0) return -1;
            if (selected <= groupCount) return selected - 1;
            return stored;
        }
    }
}
