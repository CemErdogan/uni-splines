using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct ExtrudeIndexJob : IJob, IJobFor
    {
        [NativeDisableUnsafePtrRestriction] public ExtrudeBlock* Blocks;
        [NativeDisableUnsafePtrRestriction] public ExtrudeCopy* Copies;
        [NativeDisableUnsafePtrRestriction] public int* SourceIndices;
        [NativeDisableUnsafePtrRestriction] public int* Indices;
        public int BlockCount;

        public void Execute()
        {
            for (var i = 0; i < BlockCount; i++) Execute(i);
        }

        public void Execute(int index)
        {
            var block = Blocks[index];
            var offset = Copies[block.Copy].VertexStart;
            var source = SourceIndices + block.SourceIndexStart;
            var output = Indices + block.OutputStart;
            for (var i = 0; i < block.IndexCount; i++) output[i] = source[i] + offset;
        }
    }
}
