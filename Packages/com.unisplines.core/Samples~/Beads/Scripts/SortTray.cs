using System;
using UnityEngine;

namespace UniSplines.Samples.Beads
{
    [Serializable]
    public struct SortTray
    {
        public SplineContainer Entry;
        public SplineContainer Exit;
        public SplineBlend Block;
        public SplineSurface Surface;
        public MeshRenderer Renderer;
    }
}
