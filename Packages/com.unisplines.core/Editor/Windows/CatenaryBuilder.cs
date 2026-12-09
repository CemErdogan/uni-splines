using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public static class CatenaryBuilder
    {
        public static void Build(ReadOnlySpan<ControlPoint> points, bool closed, SplineType type, ReadOnlySpan<int> selection, CatenarySettings settings, NativeList<ControlPoint> output)
        {
            output.Clear();
            var count = points.Length;
            var selected = new NativeArray<bool>(count, Allocator.Temp);
            var selectedCount = 0;
            for (var k = 0; k < selection.Length; k++)
            {
                var index = selection[k];
                if ((uint)index >= (uint)count || selected[index]) continue;
                selected[index] = true;
                selectedCount++;
            }
            if (selectedCount < 2 || selectedCount == count)
            {
                selected.Dispose();
                Whole(points, closed, type, settings, output);
                return;
            }
            var start = 0;
            if (closed)
            {
                for (var i = 0; i < count; i++)
                {
                    if (!selected[i] || selected[(i + count - 1) % count]) continue;
                    start = i;
                    break;
                }
            }
            var run = new NativeList<ControlPoint>(count, Allocator.Temp);
            var spans = new NativeList<ControlPoint>(count, Allocator.Temp);
            var firstOutput = 0;
            var cursor = 0;
            while (cursor < count)
            {
                var index = (start + cursor) % count;
                var end = cursor;
                while (end + 1 < count && selected[(start + end) % count] && selected[(start + end + 1) % count]) end++;
                if (index == 0) firstOutput = output.Length;
                if (end == cursor)
                {
                    output.Add(points[index]);
                    cursor++;
                    continue;
                }
                run.Clear();
                var zeroInRun = -1;
                for (var j = cursor; j <= end; j++)
                {
                    var runIndex = (start + j) % count;
                    if (runIndex == 0) zeroInRun = j - cursor;
                    run.Add(points[runIndex]);
                }
                Whole(run.AsArray().AsReadOnlySpan(), false, type, settings, spans);
                if (zeroInRun >= 0) firstOutput = output.Length + zeroInRun * (1 + (spans.Length - run.Length) / (run.Length - 1));
                for (var j = 0; j < spans.Length; j++) output.Add(spans[j]);
                cursor = end + 1;
            }
            if (firstOutput != 0) Rotate(output, firstOutput);
            run.Dispose();
            spans.Dispose();
            selected.Dispose();
        }

        static void Whole(ReadOnlySpan<ControlPoint> points, bool closed, SplineType type, CatenarySettings settings, NativeList<ControlPoint> output)
        {
            var pointsPerSpan = math.max(settings.PointsPerSpan, 1);
            if (settings.Mode == CatenaryMode.Slack) SplineOps.CatenaryBySlack(points, closed, type, settings.Gravity, settings.Amount, pointsPerSpan, output);
            else SplineOps.CatenaryBySag(points, closed, type, settings.Gravity, settings.Amount, pointsPerSpan, output);
        }

        static void Rotate(NativeList<ControlPoint> list, int first)
        {
            var copy = new NativeArray<ControlPoint>(list.AsArray(), Allocator.Temp);
            var length = list.Length;
            for (var i = 0; i < length; i++) list[i] = copy[(first + i) % length];
            copy.Dispose();
        }
    }
}
