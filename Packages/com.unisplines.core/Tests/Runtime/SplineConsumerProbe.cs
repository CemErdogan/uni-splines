using System;
using Unity.Collections;

namespace UniSplines.Tests
{
    public sealed class SplineConsumerProbe : SplineConsumer
    {
        public int Builds;
        public int PostBuilds;
        public int Runs;
        public int CustomModifications;
        public bool RunEveryTick;
        public bool SkipSamples;
        public float CustomSizeOffset;
        public Action OnRun;

        protected override bool RunsEveryTick => RunEveryTick;

        protected override bool UsesSamples => !SkipSamples;

        public NativeArray<CurveSample> BuiltSamples => Samples;

        public bool Dirty => IsDirty;

        protected override void Build()
        {
            Builds++;
        }

        protected override void PostBuild()
        {
            PostBuilds++;
        }

        protected override void Run()
        {
            Runs++;
            OnRun?.Invoke();
        }

        protected override void ModifySamples(NativeArray<CurveSample> samples)
        {
            CustomModifications++;
            if (CustomSizeOffset == 0f) return;
            for (var i = 0; i < samples.Length; i++)
            {
                var sample = samples[i];
                sample.Size += CustomSizeOffset;
                samples[i] = sample;
            }
        }
    }
}
