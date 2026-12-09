using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Beads
{
    [BurstCompile]
    public struct SortPlaceJob : IJobParallelFor
    {
        const float RoamShare = 0.85f;
        const float GustShare = 0.3f;
        const float GustWave = 1.1f;
        const float GustRate = 2.4f;

        public NativeSpline Road;
        public NativeSpline FirstExit;
        public NativeSpline FirstEntry;
        public NativeSpline SecondExit;
        public NativeSpline SecondEntry;
        [ReadOnly] public NativeArray<SortBead> Beads;
        [WriteOnly] public NativeArray<Matrix4x4> Matrices;
        public SortStream First;
        public SortStream Second;
        public float Loop;
        public float GateFade;
        public float Loosen;
        public float Time;
        public float Wander;
        public float Surge;
        public float Flatten;
        public float Size;
        public float Lift;

        public void Execute(int index)
        {
            var bead = Beads[index];
            var first = bead.Stream == 0;
            var stream = first ? First : Second;
            var moved = math.clamp(stream.Progress - bead.Delay, 0f, stream.End);
            var loose = math.saturate(math.min(moved, stream.End - moved) / Loosen);
            var swing = math.sin(Time * bead.Rate + bead.Phase);
            var travelled = moved - bead.Offset + Surge * loose * (0.7f * swing.x + 0.3f * swing.y);
            var scale = Size;
            CurveSample sample;
            if (travelled < stream.Leave)
            {
                var distance = stream.Park + travelled;
                if (first) FirstExit.Evaluate(FirstExit.GetPercent(distance), out sample);
                else SecondExit.Evaluate(SecondExit.GetPercent(distance), out sample);
            }
            else if (travelled < stream.Arrive)
            {
                var distance = stream.Join + travelled - stream.Leave;
                distance -= Loop * math.floor(distance / Loop);
                Road.Evaluate(Road.GetPercent(distance), out sample);
                scale *= math.saturate(math.min(distance, Loop - distance) / GateFade);
            }
            else
            {
                var distance = travelled - stream.Arrive;
                if (first) SecondEntry.Evaluate(SecondEntry.GetPercent(distance), out sample);
                else FirstEntry.Evaluate(FirstEntry.GetPercent(distance), out sample);
            }
            var position = sample.Position + sample.Right * Lateral(bead, swing, travelled, loose) + sample.Up * (0.5f * Size + Lift + Height(bead, swing, loose));
            Matrices[index] = float4x4.TRS(position, quaternion.identity, new float3(scale));
        }

        float Lateral(in SortBead bead, float4 swing, float travelled, float loose)
        {
            var gust = GustShare * Wander * math.sin(GustWave * travelled - GustRate * Time);
            var roam = Wander * (0.65f * swing.z + 0.35f * swing.w);
            return math.lerp(bead.Lateral, roam + gust, loose * RoamShare);
        }

        float Height(in SortBead bead, float4 swing, float loose)
        {
            var hop = 0.5f * Size * math.max(swing.y * swing.z, 0f);
            return bead.Height * (1f - Flatten * loose) + hop * loose;
        }
    }
}
