using System.Collections.Generic;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public sealed class SvgSubpath
    {
        public readonly List<double2> Controls = new List<double2>();
        public bool Closed;
        public string Name;

        public int SegmentCount => Controls.Count > 0 ? (Controls.Count - 1) / 3 : 0;

        public void Transform(in SvgMatrix matrix)
        {
            for (var i = 0; i < Controls.Count; i++) Controls[i] = matrix.Apply(Controls[i]);
        }
    }
}
