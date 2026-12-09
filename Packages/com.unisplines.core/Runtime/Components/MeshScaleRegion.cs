using System;
using Unity.Mathematics;

namespace UniSplines
{
    [Serializable]
    public struct MeshScaleKey
    {
        public ModifierRegion Region;
        public float3 Scale;

        public MeshScaleKey(in ModifierRegion region, float3 scale)
        {
            Region = region;
            Scale = scale;
        }

        internal static unsafe float3 Blend(MeshScaleKey* keys, int count, float blend, double percent)
        {
            var scale = new float3(1f);
            for (var i = 0; i < count; i++)
            {
                var weight = keys[i].Region.Weight(percent) * blend;
                if (weight <= 0f) continue;
                scale *= math.lerp(new float3(1f), keys[i].Scale, weight);
            }
            return scale;
        }
    }

    [Serializable]
    public sealed class MeshScaleRegion : ModifierGroup<MeshScaleKey>
    {
    }
}
