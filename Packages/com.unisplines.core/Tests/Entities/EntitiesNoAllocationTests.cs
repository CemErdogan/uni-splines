using NUnit.Framework;

namespace UniSplines.Tests
{
    public class EntitiesNoAllocationTests
    {
        static object _garbage;

        [Test]
        public void FailsWhenEveryCallAllocates()
        {
            TestDelegate allocate = () => _garbage = new object();
            allocate();
            Assert.Throws<AssertionException>(() => NoAllocation.Assert(allocate));
            Assert.That(_garbage, Is.Not.Null);
        }
    }
}
