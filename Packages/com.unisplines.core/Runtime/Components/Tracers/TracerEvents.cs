namespace UniSplines
{
    enum TracerEventKind : byte
    {
        Crossing,
        End,
        Beginning
    }

    unsafe struct TracerEvents
    {
        public const int Capacity = 8;
        public const double Seam = 1e-9;

        public int Count;
        public byte SkipsCrossings;
        fixed byte _kinds[Capacity];
        fixed double _from[Capacity];
        fixed double _to[Capacity];

        public TracerEventKind Kind(int index)
        {
            return (TracerEventKind)_kinds[index];
        }

        public double From(int index)
        {
            return _from[index];
        }

        public double To(int index)
        {
            return _to[index];
        }

        public bool HasCrossing
        {
            get
            {
                for (var i = 0; i < Count; i++)
                {
                    if (_kinds[i] == (byte)TracerEventKind.Crossing) return true;
                }
                return false;
            }
        }

        public bool HasBoundary
        {
            get
            {
                for (var i = 0; i < Count; i++)
                {
                    if (_kinds[i] != (byte)TracerEventKind.Crossing) return true;
                }
                return false;
            }
        }

        public void AddCrossing(double from, double to, bool inclusive, bool forward)
        {
            if (inclusive) from = forward ? from - Seam : from + Seam;
            else if (from == to) return;
            Add(TracerEventKind.Crossing, from, to);
        }

        public void AddBoundary(bool end)
        {
            Add(end ? TracerEventKind.End : TracerEventKind.Beginning, 0.0, 0.0);
        }

        void Add(TracerEventKind kind, double from, double to)
        {
            if (Count >= Capacity) return;
            _kinds[Count] = (byte)kind;
            _from[Count] = from;
            _to[Count] = to;
            Count++;
        }
    }
}
