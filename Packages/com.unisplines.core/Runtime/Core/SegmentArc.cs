using System.Runtime.InteropServices;

namespace UniSplines
{
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct SegmentArc
    {
        public const int CellCount = 8;

        public fixed float Cells[CellCount * 4];
        public float Length;
        public float SplitU;
        public int SolveCells;
        public int Padding;
    }
}
