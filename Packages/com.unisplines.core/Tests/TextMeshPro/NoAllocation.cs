using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    static class NoAllocation
    {
        const int Attempts = 5;

        public static void Assert(TestDelegate call)
        {
            for (var attempt = 1; attempt < Attempts; attempt++)
            {
                if (!new AllocatingGCMemoryConstraint().ApplyTo(call).IsSuccess) return;
            }
            NUnit.Framework.Assert.That(call, Is.Not.AllocatingGCMemory(), $"allocated on every one of {Attempts} attempts");
        }
    }
}
