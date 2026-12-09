using System;

namespace UniSplines.Editor
{
    [Serializable]
    public sealed class TerrainLevelSettings
    {
        public float BrushRadius = 2f;
        public float Feather = 3f;
        public float HeightOffset;
    }
}
