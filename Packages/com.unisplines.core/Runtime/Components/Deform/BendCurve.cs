using Unity.Collections.LowLevel.Unsafe;

namespace UniSplines
{
    unsafe struct BendCurve
    {
        [NativeDisableUnsafePtrRestriction] public CurveSample* Samples;
        [NativeDisableUnsafePtrRestriction] public float* Keys;
        public int Count;
        public float Min;
        public float KeyScale;
    }
}
