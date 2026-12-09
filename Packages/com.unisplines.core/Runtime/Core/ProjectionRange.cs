namespace UniSplines
{
    struct ProjectionRange
    {
        public int First;
        public float FirstU;
        public int Last;
        public float LastU;

        public float Start(int segment)
        {
            return segment == First ? FirstU : 0f;
        }

        public float End(int segment)
        {
            return segment == Last ? LastU : 1f;
        }
    }
}
