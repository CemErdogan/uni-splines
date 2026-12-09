using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine.Jobs;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct TracerJob : IJobParallelForTransform
    {
        [NativeDisableUnsafePtrRestriction] public TracerState* States;
        [NativeDisableUnsafePtrRestriction] public TracerEvents* Events;
        [NativeDisableUnsafePtrRestriction] public IntPtr* Splines;
        [NativeDisableUnsafePtrRestriction] public int2* TriggerRanges;
        [NativeDisableUnsafePtrRestriction] public double* TriggerPositions;
        public NativeList<int>.ParallelWriter Pending;
        public float DeltaTime;

        public void Execute(int index, TransformAccess transform)
        {
            ref var state = ref States[index];
            var spline = (SplineData*)Splines[state.Slot];
            if (spline == null || !transform.isValid) return;
            var events = new TracerEvents { SkipsCrossings = (byte)((state.EventMask & (TracerState.TriggerInterest | TracerState.NodeInterest)) == 0 ? 1 : 0) };
            TracerKernel.Move(spline, ref state, &events, new TracerMove(TracerMoveKind.Auto, 0.0, DeltaTime));
            var pose = new TracerPose { Rotation = quaternion.identity, Scale = new float3(1f) };
            if (state.Motion.ReadsPosition) pose.Position = transform.position;
            if (state.Motion.ReadsRotation) pose.Rotation = transform.rotation;
            var writesScale = state.Motion.WritesScale;
            if (writesScale && !math.all(state.Motion.ApplyScale)) pose.Scale = transform.localScale;
            var sample = TracerKernel.Modified(state);
            TracerKernel.Solve(ref state, sample, ref pose);
            transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            if (writesScale) transform.localScale = pose.Scale;
            var mask = state.EventMask;
            if ((mask & TracerState.MotionInterest) == 0)
            {
                if (events.Count == 0) return;
                var wanted = ((mask & TracerState.NodeInterest) != 0 && events.HasCrossing) || ((mask & TracerState.BoundaryInterest) != 0 && events.HasBoundary) || ((mask & TracerState.TriggerInterest) != 0 && CrossesTrigger(events, TriggerRanges[state.Slot]));
                if (!wanted) return;
            }
            Events[index] = events;
            Pending.AddNoResize(index);
        }

        bool CrossesTrigger(in TracerEvents events, int2 range)
        {
            for (var i = 0; i < events.Count; i++)
            {
                if (events.Kind(i) != TracerEventKind.Crossing) continue;
                var low = math.min(events.From(i), events.To(i));
                var high = math.max(events.From(i), events.To(i));
                for (var k = 0; k < range.y; k++)
                {
                    var position = TriggerPositions[range.x + k];
                    if (position >= low && position <= high) return true;
                }
            }
            return false;
        }
    }
}
