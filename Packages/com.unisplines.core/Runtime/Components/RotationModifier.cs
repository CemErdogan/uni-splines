using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    public struct RotationKey
    {
        public ModifierRegion Region;
        public float3 Rotation;
        public Transform Target;

        public RotationKey(in ModifierRegion region, float3 rotation)
        {
            Region = region;
            Rotation = rotation;
            Target = null;
        }

        public RotationKey(in ModifierRegion region, Transform target)
        {
            Region = region;
            Rotation = float3.zero;
            Target = target;
        }
    }

    [Serializable]
    public sealed class RotationModifier : ModifierGroup<RotationKey>
    {
    }

    struct RotationData
    {
        public ModifierRegion Region;
        public float3 Rotation;
        public float3 Target;
        public int HasTarget;
    }
}
