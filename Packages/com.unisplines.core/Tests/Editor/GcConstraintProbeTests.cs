using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;

namespace UniSplines.Tests
{
    public class GcConstraintProbeTests
    {
        static int _counter;

        [Test]
        public void UnityConstraintSometimesReportsAnEmptyDelegateAsAllocating()
        {
            const int Runs = 100000;
            TestDelegate nothing = () => _counter++;
            nothing();
            var constraint = new AllocatingGCMemoryConstraint();
            var reported = 0;
            for (var i = 0; i < Runs; i++)
            {
                if (constraint.ApplyTo(nothing).IsSuccess) reported++;
            }
            Debug.Log($"[accuracy] gc-constraint-probe empty delegate reported allocating {reported} of {Runs}");
        }
    }
}
