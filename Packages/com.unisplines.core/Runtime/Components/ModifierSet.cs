namespace UniSplines
{
    unsafe struct ModifierSet
    {
        public OffsetKey* Offsets;
        public int OffsetCount;
        public float OffsetBlend;
        public RotationData* Rotations;
        public int RotationCount;
        public float RotationBlend;
        public ColorKey* Colors;
        public int ColorCount;
        public float ColorBlend;
        public SizeKey* Sizes;
        public int SizeCount;
        public float SizeBlend;

        public bool IsEmpty => OffsetCount == 0 && RotationCount == 0 && ColorCount == 0 && SizeCount == 0;
    }
}
