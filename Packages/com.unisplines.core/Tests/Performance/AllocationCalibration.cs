using NUnit.Framework;
using Unity.PerformanceTesting;

namespace UniSplines.Tests.Performance
{
    public class AllocationCalibration
    {
        static object _sink;

        [Test, Performance]
        public void KnownAllocations()
        {
            BenchmarkSplines.ReportAlloc("calibration-nothing", () => { }, 1000);
            BenchmarkSplines.ReportAlloc("calibration-object", () => _sink = new object(), 1000);
            BenchmarkSplines.ReportAlloc("calibration-byte1000", () => _sink = new byte[1000], 1000);
            BenchmarkSplines.ReportAlloc("calibration-byte100000", () => _sink = new byte[100000], 100);
            Assert.That(_sink, Is.Not.Null);
        }
    }
}
