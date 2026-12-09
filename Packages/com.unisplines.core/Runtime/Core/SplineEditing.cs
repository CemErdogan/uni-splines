using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class SplineEditing
    {
        const int MinShiftedPoints = 4;
        const int NearbyPoints = 4;

        [BurstCompile]
        public static void InsertPoint(SplineData* data, int index, in ControlPoint point)
        {
            FlushDistantEdits(data, index);
            var inserted = point;
            var oldCount = data->Points.Length;
            var keep = CanShift(data, oldCount, oldCount + 1);
            data->Points.InsertRange(index, 1);
            data->Points.Ptr[index] = inserted;
            if (!keep)
            {
                data->AllDirty = true;
                return;
            }
            var slot = data->Closed ? index : System.Math.Min(index, oldCount - 1);
            InsertSegmentSlot(data, slot);
            if (data->DirtyFirst <= data->DirtyLast)
            {
                if (data->DirtyFirst >= index) data->DirtyFirst++;
                if (data->DirtyLast >= index) data->DirtyLast++;
            }
            data->MarkPointDirty(index);
        }

        [BurstCompile]
        public static void RemovePoint(SplineData* data, int index)
        {
            FlushDistantEdits(data, index);
            var oldCount = data->Points.Length;
            var keep = CanShift(data, oldCount, oldCount - 1);
            data->Points.RemoveAt(index);
            if (!keep)
            {
                data->AllDirty = true;
                return;
            }
            var oldSegmentCount = data->Segments.Length;
            var slot = data->Closed ? index : System.Math.Min(index, oldSegmentCount - 1);
            RemoveSegmentSlot(data, slot);
            if (data->DirtyFirst <= data->DirtyLast)
            {
                if (data->DirtyFirst > index) data->DirtyFirst--;
                if (data->DirtyLast >= index) data->DirtyLast--;
            }
            var newCount = oldCount - 1;
            data->MarkPointDirty(data->Closed || index > 0 ? index - 1 : 0);
            data->MarkPointDirty(System.Math.Min(index, newCount - 1));
        }

        static void FlushDistantEdits(SplineData* data, int index)
        {
            if (data->AllDirty || data->DirtyFirst > data->DirtyLast) return;
            if (index >= data->DirtyFirst - NearbyPoints && index <= data->DirtyLast + NearbyPoints) return;
            SplineBuilder.Rebuild(data);
        }

        static bool CanShift(SplineData* data, int oldCount, int newCount)
        {
            if (data->AllDirty || oldCount < MinShiftedPoints || newCount < MinShiftedPoints) return false;
            var segmentCount = data->Closed ? oldCount : oldCount - 1;
            return data->Segments.Length == segmentCount
                && data->Arcs.Length == segmentCount
                && data->Distances.Length == segmentCount + 1;
        }

        static void InsertSegmentSlot(SplineData* data, int slot)
        {
            var segmentCount = data->Segments.Length;
            Insert(ref data->Segments, segmentCount, slot);
            Insert(ref data->Attributes, segmentCount, slot);
            Insert(ref data->Arcs, segmentCount, slot);
            Insert(ref data->DirectionThresholds, segmentCount, slot);
            Insert(ref data->Boxes, segmentCount, slot);
            data->BlocksDirtyFrom = System.Math.Min(data->BlocksDirtyFrom, slot >> SegmentBounds.BlockShift);
            Insert(ref data->RigidSegments, segmentCount, slot);
            Insert(ref data->RigidAttributes, segmentCount, slot);
            Insert(ref data->Frames, segmentCount, slot);
            Insert(ref data->RigidFrames, segmentCount, slot);
            var lastDistance = data->Distances.Ptr[segmentCount];
            data->Distances.Add(lastDistance);
            data->Buckets.Add(0);
            data->BucketDrift = double.MaxValue;
            if (data->SegmentSampleStarts.Length == segmentCount + 1)
            {
                data->SegmentSampleStarts.InsertRange(slot, 1);
                data->SegmentSampleStarts.Ptr[slot] = data->SegmentSampleStarts.Ptr[slot + 1];
                data->SampleCountChanged = true;
            }
        }

        static void RemoveSegmentSlot(SplineData* data, int slot)
        {
            var segmentCount = data->Segments.Length;
            Remove(ref data->Segments, segmentCount, slot);
            Remove(ref data->Attributes, segmentCount, slot);
            Remove(ref data->Arcs, segmentCount, slot);
            Remove(ref data->DirectionThresholds, segmentCount, slot);
            Remove(ref data->Boxes, segmentCount, slot);
            data->BlocksDirtyFrom = System.Math.Min(data->BlocksDirtyFrom, slot >> SegmentBounds.BlockShift);
            Remove(ref data->RigidSegments, segmentCount, slot);
            Remove(ref data->RigidAttributes, segmentCount, slot);
            Remove(ref data->Frames, segmentCount, slot);
            Remove(ref data->RigidFrames, segmentCount, slot);
            data->Distances.Resize(segmentCount, Unity.Collections.NativeArrayOptions.UninitializedMemory);
            data->Buckets.Resize(System.Math.Max(segmentCount - 1, 1), Unity.Collections.NativeArrayOptions.UninitializedMemory);
            data->BucketDrift = double.MaxValue;
            if (data->SegmentSampleStarts.Length == segmentCount + 1)
            {
                data->SegmentSampleStarts.RemoveAt(slot == 0 ? 1 : slot);
                data->SampleCountChanged = true;
            }
        }

        static void Insert<T>(ref UnsafeList<T> list, int segmentCount, int slot) where T : unmanaged
        {
            if (list.Length == segmentCount) list.InsertRange(slot, 1);
        }

        static void Remove<T>(ref UnsafeList<T> list, int segmentCount, int slot) where T : unmanaged
        {
            if (list.Length == segmentCount) list.RemoveAt(slot);
        }
    }
}
