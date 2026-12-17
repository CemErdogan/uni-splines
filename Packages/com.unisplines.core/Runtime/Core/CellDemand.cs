using System.Threading;
using Unity.Burst;

namespace UniSplines
{
    static class CellDemand
    {
        struct Key
        {
        }

        static readonly SharedStatic<int> Pending = SharedStatic<int>.GetOrCreate<Key>();

        public static bool Raised => Pending.Data != 0;

        public static void Raise()
        {
            Interlocked.Exchange(ref Pending.Data, 1);
        }

        public static bool Take()
        {
            return Interlocked.Exchange(ref Pending.Data, 0) != 0;
        }
    }
}
