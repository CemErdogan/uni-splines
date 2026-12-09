using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

namespace UniSplines
{
    static unsafe class TracerBatch
    {
        const int PhaseCount = 3;
        const int InitialCapacity = 64;

        sealed class Group
        {
            public readonly List<SplineTracker> Tracers = new List<SplineTracker>();
            public readonly List<SplineTracker> Late = new List<SplineTracker>();
            public readonly List<SplineTracker> Dispatching = new List<SplineTracker>();
            public TransformAccessArray Transforms;
            public NativeList<TracerState> States;
            public NativeList<TracerEvents> Events;
            public NativeList<TracerEvents> DispatchEvents;
            public NativeList<int> Pending;

            public bool IsCreated => States.IsCreated;

            public void Create()
            {
                Transforms = new TransformAccessArray(InitialCapacity);
                States = new NativeList<TracerState>(InitialCapacity, Allocator.Persistent);
                Events = new NativeList<TracerEvents>(InitialCapacity, Allocator.Persistent);
                DispatchEvents = new NativeList<TracerEvents>(InitialCapacity, Allocator.Persistent);
                Pending = new NativeList<int>(InitialCapacity, Allocator.Persistent);
            }

            public void Dispose()
            {
                if (Transforms.isCreated) Transforms.Dispose();
                if (States.IsCreated) States.Dispose();
                if (Events.IsCreated) Events.Dispose();
                if (DispatchEvents.IsCreated) DispatchEvents.Dispose();
                if (Pending.IsCreated) Pending.Dispose();
            }
        }

        static readonly Group[] Groups = { new Group(), new Group(), new Group() };
        static readonly List<SplineContainer> Splines = new List<SplineContainer>();
        static readonly List<int> SplineUses = new List<int>();
        static readonly List<int> FreeSlots = new List<int>();
        static readonly Dictionary<SplineContainer, int> SlotOf = new Dictionary<SplineContainer, int>();
        static NativeList<IntPtr> SplinePointers;
        static NativeList<int2> TriggerRanges;
        static NativeList<double> TriggerPositions;
        static bool Stepping;

        internal static ref TracerState StateAt(int phase, int index)
        {
            return ref UnsafeUtility.ArrayElementAsRef<TracerState>(Groups[phase].States.GetUnsafePtr(), index);
        }

        internal static void Join(SplineTracker tracer, int phase, SplineContainer spline)
        {
            var state = tracer.State;
            Leave(tracer);
            var group = Groups[phase];
            if (!group.IsCreated) group.Create();
            var slot = Acquire(spline);
            state.Slot = slot;
            tracer.BatchSlot = slot;
            tracer.BatchPhase = phase;
            tracer.BatchIndex = group.Tracers.Count;
            group.Tracers.Add(tracer);
            group.Transforms.Add(tracer.CachedTransform);
            group.States.Add(state);
            group.Events.Add(default);
            tracer.CopyState(state);
        }

        internal static void Leave(SplineTracker tracer)
        {
            var index = tracer.BatchIndex;
            if (index < 0) return;
            var group = Groups[tracer.BatchPhase];
            var state = group.States[index];
            var last = group.Tracers.Count - 1;
            var moved = group.Tracers[last];
            group.Tracers[index] = moved;
            moved.BatchIndex = index;
            group.Tracers.RemoveAt(last);
            group.Transforms.RemoveAtSwapBack(index);
            group.States.RemoveAtSwapBack(index);
            group.Events.RemoveAtSwapBack(index);
            Release(tracer.BatchSlot);
            tracer.BatchSlot = -1;
            tracer.BatchIndex = -1;
            tracer.BatchPhase = -1;
            state.Slot = -1;
            tracer.CopyState(state);
            if (group.Tracers.Count == 0 && !Stepping) DisposeIfIdle();
        }

        internal static void Rebind(SplineTracker tracer, SplineContainer spline)
        {
            if (tracer.BatchIndex < 0) return;
            var slot = Acquire(spline);
            Release(tracer.BatchSlot);
            tracer.BatchSlot = slot;
            StateAt(tracer.BatchPhase, tracer.BatchIndex).Slot = slot;
        }

        internal static void AddLate(SplineTracker tracer, int phase)
        {
            if (tracer.LatePhase == phase) return;
            RemoveLate(tracer);
            var list = Groups[phase].Late;
            tracer.LatePhase = phase;
            tracer.LateIndex = list.Count;
            list.Add(tracer);
        }

        internal static void RemoveLate(SplineTracker tracer)
        {
            if (tracer.LatePhase < 0) return;
            var list = Groups[tracer.LatePhase].Late;
            var last = list.Count - 1;
            var moved = list[last];
            list[tracer.LateIndex] = moved;
            moved.LateIndex = tracer.LateIndex;
            list.RemoveAt(last);
            tracer.LatePhase = -1;
            tracer.LateIndex = -1;
        }

        internal static void Step(UpdateMode phase)
        {
            if ((int)phase >= PhaseCount) return;
            var group = Groups[(int)phase];
            if (group.Tracers.Count == 0 && group.Late.Count == 0) return;
            Stepping = true;
            try
            {
                if (group.Tracers.Count > 0) Advance(group);
                var late = group.Late;
                for (var i = 0; i < late.Count; i++)
                {
                    var tracer = late[i];
                    tracer.RunLate();
                    if (i < late.Count && !ReferenceEquals(late[i], tracer)) i--;
                }
            }
            finally
            {
                Stepping = false;
            }
            DisposeIfIdle();
        }

        static void Advance(Group group)
        {
            var count = group.Tracers.Count;
            RefreshPointers();
            if (group.Pending.Capacity < count) group.Pending.Capacity = count;
            group.Pending.Clear();
            new TracerJob
            {
                States = (TracerState*)group.States.GetUnsafePtr(),
                Events = (TracerEvents*)group.Events.GetUnsafePtr(),
                Splines = (IntPtr*)SplinePointers.GetUnsafePtr(),
                TriggerRanges = (int2*)TriggerRanges.GetUnsafePtr(),
                TriggerPositions = (double*)TriggerPositions.GetUnsafePtr(),
                Pending = group.Pending.AsParallelWriter(),
                DeltaTime = Time.deltaTime
            }.Schedule(group.Transforms).Complete();
            var pending = group.Pending.Length;
            if (pending == 0) return;
            var indices = (int*)group.Pending.GetUnsafePtr();
            NativeSortExtension.Sort(indices, pending);
            group.DispatchEvents.ResizeUninitialized(pending);
            var events = (TracerEvents*)group.DispatchEvents.GetUnsafePtr();
            var source = (TracerEvents*)group.Events.GetUnsafePtr();
            group.Dispatching.Clear();
            for (var i = 0; i < pending; i++)
            {
                events[i] = source[indices[i]];
                group.Dispatching.Add(group.Tracers[indices[i]]);
            }
            for (var i = 0; i < pending; i++)
            {
                var tracer = group.Dispatching[i];
                if (tracer.BatchIndex < 0) continue;
                tracer.DispatchBatched(ref events[i]);
            }
            group.Dispatching.Clear();
        }

        static void RefreshPointers()
        {
            var pointers = (IntPtr*)SplinePointers.GetUnsafePtr();
            TriggerRanges.ResizeUninitialized(Splines.Count);
            TriggerPositions.Clear();
            for (var i = 0; i < Splines.Count; i++)
            {
                var spline = Splines[i];
                var live = !ReferenceEquals(spline, null) && spline.HasNative;
                if (live && spline.IsDirty) spline.Flush();
                pointers[i] = live ? (IntPtr)spline.Native.Data : IntPtr.Zero;
                var start = TriggerPositions.Length;
                if (live) GatherTriggers(spline);
                TriggerRanges[i] = new int2(start, TriggerPositions.Length - start);
            }
            if (TriggerPositions.Length == 0) TriggerPositions.Add(0.0);
        }

        static void GatherTriggers(SplineContainer spline)
        {
            for (var g = 0; g < spline.MarkerGroupCount; g++)
            {
                var group = spline.GetMarkerGroup(g);
                if (group == null || !group.Enabled) continue;
                for (var t = 0; t < group.TriggerCount; t++)
                {
                    var trigger = group.GetTrigger(t);
                    if (trigger.Enabled) TriggerPositions.Add(trigger.Position);
                }
            }
        }

        static int Acquire(SplineContainer spline)
        {
            if (SlotOf.TryGetValue(spline, out var slot))
            {
                SplineUses[slot]++;
                return slot;
            }
            if (!SplinePointers.IsCreated)
            {
                SplinePointers = new NativeList<IntPtr>(InitialCapacity, Allocator.Persistent);
                TriggerRanges = new NativeList<int2>(InitialCapacity, Allocator.Persistent);
                TriggerPositions = new NativeList<double>(InitialCapacity, Allocator.Persistent);
            }
            if (FreeSlots.Count > 0)
            {
                slot = FreeSlots[FreeSlots.Count - 1];
                FreeSlots.RemoveAt(FreeSlots.Count - 1);
                Splines[slot] = spline;
                SplineUses[slot] = 1;
            }
            else
            {
                slot = Splines.Count;
                Splines.Add(spline);
                SplineUses.Add(1);
                SplinePointers.Add(IntPtr.Zero);
            }
            SlotOf.Add(spline, slot);
            SplinePointers[slot] = spline.HasNative ? (IntPtr)spline.Native.Data : IntPtr.Zero;
            return slot;
        }

        static void Release(int slot)
        {
            if ((uint)slot >= (uint)Splines.Count) return;
            if (--SplineUses[slot] > 0) return;
            SlotOf.Remove(Splines[slot]);
            Splines[slot] = null;
            SplinePointers[slot] = IntPtr.Zero;
            FreeSlots.Add(slot);
        }

        static void DisposeIfIdle()
        {
            for (var i = 0; i < PhaseCount; i++)
            {
                if (Groups[i].Tracers.Count > 0) return;
            }
            if (Groups[0].IsCreated || Groups[1].IsCreated || Groups[2].IsCreated || SplinePointers.IsCreated) Dispose();
        }

        static void Drain()
        {
            for (var phase = 0; phase < PhaseCount; phase++)
            {
                var tracers = Groups[phase].Tracers;
                for (var i = tracers.Count - 1; i >= 0; i--)
                {
                    if (i < tracers.Count) Leave(tracers[i]);
                }
            }
            Dispose();
        }

        static void Dispose()
        {
            for (var i = 0; i < PhaseCount; i++) Groups[i].Dispose();
            if (SplinePointers.IsCreated) SplinePointers.Dispose();
            if (TriggerRanges.IsCreated) TriggerRanges.Dispose();
            if (TriggerPositions.IsCreated) TriggerPositions.Dispose();
            Splines.Clear();
            SplineUses.Clear();
            FreeSlots.Clear();
            SlotOf.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Initialize()
        {
            Stepping = false;
            for (var phase = 0; phase < PhaseCount; phase++)
            {
                var group = Groups[phase];
                for (var i = group.Tracers.Count - 1; i >= 0; i--)
                {
                    if (i < group.Tracers.Count && group.Tracers[i] == null) Leave(group.Tracers[i]);
                }
                for (var i = group.Late.Count - 1; i >= 0; i--)
                {
                    if (i < group.Late.Count && group.Late[i] == null) RemoveLate(group.Late[i]);
                }
            }
            DisposeIfIdle();
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void InitializeEditor()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Drain;
        }
#endif
    }
}
