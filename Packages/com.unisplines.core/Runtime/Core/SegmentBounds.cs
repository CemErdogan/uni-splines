using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    static unsafe class SegmentBounds
    {
        public const int BlockShift = 5;
        public const int BlockSize = 1 << BlockShift;
        const float Third = 1f / 3f;

        public static void Update(SplineData* data, bool all, int first, int last, int segmentCount)
        {
            var blockCount = (segmentCount + BlockSize - 1) >> BlockShift;
            if (all || data->Boxes.Length != segmentCount)
            {
                data->Boxes.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                first = 0;
                last = segmentCount - 1;
                data->BlocksDirtyFrom = 0;
            }
            if (data->BlockBoxes.Length != blockCount)
            {
                data->BlocksDirtyFrom = math.min(data->BlocksDirtyFrom, math.max(math.min(data->BlockBoxes.Length, blockCount) - 1, 0));
                data->BlockBoxes.Resize(blockCount, NativeArrayOptions.UninitializedMemory);
            }
            var segments = data->WorldSegments;
            var boxes = data->Boxes.Ptr;
            var blocks = data->BlockBoxes.Ptr;
            var firstBlock = math.min(data->BlocksDirtyFrom, blockCount);
            var lastBlock = blockCount - 1;
            if (firstBlock == blockCount && last >= first) lastBlock = -1;
            for (var k = first; k <= last; k++)
            {
                var segment = SplineMath.Wrap(k, segmentCount);
                boxes[segment] = Box(segments[segment]);
                var block = segment >> BlockShift;
                firstBlock = math.min(firstBlock, block);
                lastBlock = math.max(lastBlock, block);
            }
            for (var block = firstBlock; block <= lastBlock; block++) blocks[block] = Merge(boxes, block, segmentCount);
            data->BlocksDirtyFrom = int.MaxValue;
        }

        static SegmentBox Box(in CubicSegment c)
        {
            var p0 = c.C0;
            var p1 = math.mad(c.C1, Third, p0);
            var p2 = math.mad(c.C1 + c.C2, Third, p1);
            var p3 = p0 + c.C1 + c.C2 + c.C3;
            return new SegmentBox
            {
                Min = math.min(math.min(p0, p1), math.min(p2, p3)),
                Max = math.max(math.max(p0, p1), math.max(p2, p3))
            };
        }

        static SegmentBox Merge(SegmentBox* boxes, int block, int segmentCount)
        {
            var start = block << BlockShift;
            var end = math.min(start + BlockSize, segmentCount);
            var merged = boxes[start];
            for (var i = start + 1; i < end; i++)
            {
                merged.Min = math.min(merged.Min, boxes[i].Min);
                merged.Max = math.max(merged.Max, boxes[i].Max);
            }
            return merged;
        }
    }
}
