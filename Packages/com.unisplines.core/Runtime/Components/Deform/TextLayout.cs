using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class TextLayout
    {
        public const int QuadVertices = 4;

        public static void Anchor(SplineTextAlignment alignment, float left, float right, float total, float startOffset, ref TextPlacement placement)
        {
            switch (alignment)
            {
                case SplineTextAlignment.Center:
                    placement.Origin = (left + right) * 0.5f;
                    placement.Start = total * 0.5f + startOffset;
                    break;
                case SplineTextAlignment.Right:
                    placement.Origin = right;
                    placement.Start = total + startOffset;
                    break;
                default:
                    placement.Origin = left;
                    placement.Start = startOffset;
                    break;
            }
        }

        [BurstCompile]
        public static void Place(CurveSample* samples, float* keys, int sampleCount, in TextPlacement placement, int* glyphs, int glyphCount, float3* straight, float3* output)
        {
            var total = keys[sampleCount - 1];
            for (var g = 0; g < glyphCount; g++)
            {
                var start = glyphs[g];
                var center = (straight[start].x + straight[start + 3].x) * 0.5f;
                var distance = math.clamp(placement.Start + (center - placement.Origin) * placement.Scale, 0f, total);
                SampleTrack.Evaluate(samples, keys, sampleCount, distance, out var frame);
                var forward = SplineMath.TryNormalize(frame.PositionRate, out var direction) ? direction : samples[0].Forward;
                var up = SplineMath.OrthonormalUp(forward, frame.Up);
                var normal = math.cross(forward, up);
                var origin = frame.Position + up * placement.VerticalOffset;
                for (var v = 0; v < QuadVertices; v++)
                {
                    var local = straight[start + v];
                    var world = origin + (forward * (local.x - center) + up * (local.y - placement.Baseline) + normal * local.z) * placement.Scale;
                    output[start + v] = math.mul(placement.WorldToLocal, new float4(world, 1f)).xyz;
                }
            }
        }
    }
}
