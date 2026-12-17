using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace UniSplines
{
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct SegmentArc
    {
        public const int CellCount = 8;
        public const int NoCells = -1;

        public fixed float Cells[CellCount * 4];
        public float Length;
        public float SplitU;
        public int SolveCells;
        public int Padding;
        internal double3 QuarterOffsets;
        internal float4 QuarterCorrections;

        internal bool Smooth => QuarterOffsets.x > 0f;
    }
}
