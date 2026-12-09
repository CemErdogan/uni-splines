using System.Collections;
using NUnit.Framework;
using UnityEngine.Profiling;

namespace UniSplines.Tests
{
    sealed class FrameAllocationWindow
    {
        const int Attempts = 3;
        const int Frames = 60;
        readonly Recorder _recorder = Recorder.Get("GC.Alloc");

        public bool Measuring { get; private set; }
        public long Allocated { get; private set; }
        public int MeasuredFrames { get; private set; }

        public void Begin()
        {
            _recorder.enabled = false;
            _recorder.FilterToCurrentThread();
            _recorder.enabled = true;
        }

        public int Read()
        {
            _recorder.enabled = false;
            _recorder.CollectFromAllThreads();
            return _recorder.sampleBlockCount;
        }

        public int End()
        {
            var blocks = Read();
            if (Measuring)
            {
                Allocated += blocks;
                MeasuredFrames++;
            }
            return blocks;
        }

        public void AssertNoAllocation()
        {
            Assert.That(Allocated, Is.EqualTo(0), $"allocated in every one of {Attempts} windows of {Frames} frames");
        }

        public IEnumerator Measure()
        {
            for (var attempt = 0; attempt < Attempts; attempt++)
            {
                Allocated = 0;
                MeasuredFrames = 0;
                Measuring = true;
                for (var i = 0; i < Frames; i++) yield return null;
                Measuring = false;
                if (Allocated == 0) yield break;
            }
        }
    }
}
