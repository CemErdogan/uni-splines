namespace UniSplines
{
    unsafe struct ArcLeaves
    {
        public double* Starts;
        public double* Distances;
        public double* Scales;
        public int Count;

        public static int Locate(double* keys, int count, double value)
        {
            var low = 0;
            var high = count - 1;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (keys[middle] <= value) low = middle;
                else high = middle - 1;
            }
            return low;
        }
    }
}
