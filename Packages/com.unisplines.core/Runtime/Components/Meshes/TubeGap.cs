using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class TubeGap
    {
        const float Snap = 1e-5f;

        [BurstCompile]
        public static void Cut([NoAlias] UnsafeList<SweepRing>* rings, float from, float to, out int head, out int stripCount)
        {
            var count = rings->Length;
            var list = rings->Ptr;
            var end = 0;
            while (end < count && list[end].Percent < from - Snap) end++;
            var headCount = end;
            var headEdge = false;
            if (end > 0 && end < count)
            {
                if (list[end].Percent <= from + Snap) headCount = end + 1;
                else headEdge = true;
            }
            var start = count - 1;
            while (start >= 0 && list[start].Percent > to + Snap) start--;
            var tailFrom = start + 1;
            var tailEdge = false;
            if (start >= 0 && start < count - 1)
            {
                if (list[start].Percent >= to - Snap) tailFrom = start;
                else tailEdge = true;
            }
            var headRing = headEdge ? Edge(list[end - 1], list[end], from) : default;
            var tailRing = tailEdge ? Edge(list[start], list[start + 1], to) : default;
            var tailCount = count - tailFrom;
            head = headCount + (headEdge ? 1 : 0);
            var destination = head + (tailEdge ? 1 : 0);
            var total = destination + tailCount;
            if (total > count)
            {
                rings->Resize(total);
                list = rings->Ptr;
            }
            if (tailCount > 0 && destination != tailFrom) UnsafeUtility.MemMove(list + destination, list + tailFrom, (long)tailCount * sizeof(SweepRing));
            if (headEdge) list[headCount] = headRing;
            if (tailEdge) list[head] = tailRing;
            rings->Resize(total);
            if (total > head) list[head].Strip = -1;
            stripCount = 0;
            for (var i = 0; i < total; i++)
            {
                if (list[i].Strip >= 0) list[i].Strip = stripCount++;
            }
        }

        static SweepRing Edge(in SweepRing a, in SweepRing b, float percent)
        {
            var span = b.Percent - a.Percent;
            var t = span > 0f ? math.saturate((percent - a.Percent) / span) : 1f;
            var ring = b;
            ring.Position = math.lerp(a.Position, b.Position, t);
            ring.Forward = SplineMath.UnitOr(math.lerp(a.Forward, b.Forward, t), b.Forward);
            ring.Up = SplineMath.OrthonormalUp(ring.Forward, math.lerp(a.Up, b.Up, t));
            ring.Right = math.cross(ring.Up, ring.Forward);
            ring.Scale = math.lerp(a.Scale, b.Scale, t);
            ring.Color = math.lerp(a.Color, b.Color, t);
            ring.Radius = math.lerp(a.Radius, b.Radius, t);
            ring.U = math.lerp(a.U, b.U, t);
            ring.SpeedU = math.lerp(a.SpeedU, b.SpeedU, t);
            ring.Miter = math.lerp(a.Miter, b.Miter, t);
            ring.MiterLimit = math.lerp(a.MiterLimit, b.MiterLimit, t);
            ring.Percent = percent;
            ring.Strip = 0;
            return ring;
        }
    }
}
