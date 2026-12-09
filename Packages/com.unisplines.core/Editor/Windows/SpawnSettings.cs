using System;
using UnityEngine;

namespace UniSplines.Editor
{
    public enum SpawnDistribution
    {
        Count,
        Spacing
    }

    public enum SpawnOrder
    {
        Ordered,
        Random
    }

    public enum SpawnAlignment
    {
        AlignToSpline,
        Upright
    }

    [Serializable]
    public sealed class SpawnSettings
    {
        public SpawnDistribution Distribution = SpawnDistribution.Count;
        public int Count = 10;
        public float Spacing = 2f;
        public SpawnOrder Order = SpawnOrder.Ordered;
        public uint Seed = 1;
        public SpawnAlignment Alignment = SpawnAlignment.AlignToSpline;
        public Vector3 PositionMin;
        public Vector3 PositionMax;
        public Vector3 RotationMin;
        public Vector3 RotationMax;
        public Vector3 ScaleMin = Vector3.one;
        public Vector3 ScaleMax = Vector3.one;
        public bool UniformScale = true;
    }
}
