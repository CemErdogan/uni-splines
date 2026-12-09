namespace UniSplines
{
    struct SourceMeshPart
    {
        public const int Body = 0;
        public const int StartCap = 1;
        public const int EndCap = 2;

        public int MaterialId;
        public int Kind;
        public int IndexStart;
        public int IndexCount;
    }
}
