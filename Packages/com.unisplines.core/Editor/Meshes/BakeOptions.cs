using System;

namespace UniSplines.Editor
{
    [Serializable]
    public struct BakeOptions
    {
        public BakeFormat Format;
        public bool GenerateLightmapUVs;
        public bool MakeStatic;
        public bool Permanent;
        public bool RemoveSpline;

        public static BakeOptions Default => new BakeOptions { Format = BakeFormat.MeshAsset };
    }
}
