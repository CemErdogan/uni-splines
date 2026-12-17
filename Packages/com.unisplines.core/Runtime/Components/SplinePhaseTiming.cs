#if UNISPLINES_PHASE_TIMING
using System.Diagnostics;

namespace UniSplines
{
    public static class SplinePhaseTiming
    {
        public static long Step;
        public static long Rebuild;
        public static long RebuildSerial;
        public static long RebuildPrepare;
        public static long RebuildJob;
        public static long RebuildFinish;
        public static long Samples;
        public static long Prepare;
        public static long MeshJob;
        public static long FinishJob;
        public static long JobWait;
        public static long UploadVertices;
        public static long UploadIndices;
        public static long UploadSubMeshes;

        public static int ParallelRebuildCost
        {
            get => SplineSystem.ParallelRebuildCost;
            set => SplineSystem.ParallelRebuildCost = value;
        }

        public static int DefaultParallelRebuildCost => SplineSystem.DefaultParallelRebuildCost;

        internal static long Now => Stopwatch.GetTimestamp();

        public static void Reset()
        {
            Step = 0;
            Rebuild = 0;
            RebuildSerial = 0;
            RebuildPrepare = 0;
            RebuildJob = 0;
            RebuildFinish = 0;
            Samples = 0;
            Prepare = 0;
            MeshJob = 0;
            FinishJob = 0;
            JobWait = 0;
            UploadVertices = 0;
            UploadIndices = 0;
            UploadSubMeshes = 0;
        }
    }
}
#endif
