using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Beads
{
    [BurstCompile]
    public struct BeadPlaceJob : IJobParallelFor
    {
        const float LateralPull = 0.5f;
        const float MinRimSq = 1e-4f;
        const float FallShare = 0.45f;

        public NativeSpline Main;
        public NativeSpline FirstFeeder;
        public NativeSpline SecondFeeder;
        [ReadOnly] public NativeArray<Bead> Beads;
        [WriteOnly] public NativeArray<Matrix4x4> Matrices;
        public BeadSide First;
        public BeadSide Second;
        public float Hole;
        public float HoleRadius;
        public float Loop;
        public float Travelled;
        public float Size;
        public float FallDepth;

        public void Execute(int index)
        {
            var bead = Beads[index];
            var first = bead.Side == 0;
            var side = first ? First : Second;
            var lane = bead.Lane;
            var rest = bead.Rest;
            if (lane == BeadLane.Main) rest -= Travelled;
            else
            {
                rest -= lane == BeadLane.Feeder ? side.FeederMoved(Travelled) : Travelled;
                if (rest <= 0f)
                {
                    lane = BeadLane.Main;
                    rest += side.Junction;
                }
            }

            CurveSample sample;
            var fall = 0f;
            var flow = side.MainFlow;
            if (lane == BeadLane.Feeder)
            {
                flow = side.FeederFlow;
                var distance = flow > 0f ? side.FeederLength - rest : rest;
                if (first) FirstFeeder.Evaluate(FirstFeeder.GetPercent(distance), out sample);
                else SecondFeeder.Evaluate(SecondFeeder.GetPercent(distance), out sample);
            }
            else
            {
                var remaining = lane == BeadLane.Main ? math.max(rest, 0f) : side.Junction + rest;
                var rim = math.sqrt(math.max(HoleRadius * HoleRadius - bead.Lateral * bead.Lateral, MinRimSq));
                fall = math.saturate((1f - remaining / rim) / FallShare);
                if (fall >= 1f)
                {
                    Matrices[index] = default;
                    return;
                }
                var distance = Hole - flow * remaining;
                if (Loop > 0f) distance -= Loop * math.floor(distance / Loop);
                Main.Evaluate(Main.GetPercent(distance), out sample);
            }
            var lateral = flow * bead.Lateral * (1f - LateralPull * fall);
            var height = 0.5f * Size - FallDepth * fall * fall;
            var position = sample.Position + sample.Right * lateral + sample.Up * height;
            Matrices[index] = float4x4.TRS(position, quaternion.identity, new float3(Size * (1f - fall * fall * fall)));
        }
    }
}
