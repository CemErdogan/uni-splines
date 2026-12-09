using NUnit.Framework;

namespace UniSplines.Tests
{
    public class NoAllocationTests
    {
        static object _garbage;
        static int _counter;

        [Test]
        public void FailsWhenEveryCallAllocates()
        {
            TestDelegate allocate = () => _garbage = new object();
            allocate();
            Assert.Throws<AssertionException>(() => NoAllocation.Assert(allocate));
            Assert.That(_garbage, Is.Not.Null);
        }

        [Test]
        public void NeverFailsOnAnAllocationFreeDelegate()
        {
            const int Runs = 20000;
            TestDelegate nothing = () => _counter++;
            nothing();
            for (var i = 0; i < Runs; i++) NoAllocation.Assert(nothing);
            Assert.That(_counter, Is.GreaterThan(Runs));
        }
    }
}
