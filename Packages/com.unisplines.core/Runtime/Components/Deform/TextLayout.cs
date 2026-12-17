using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class TextLayout
    {
        public const int QuadVertices = 4;
        const float MinFrameDeterminant = 1e-24f;
        const float StraightWriteTolerance = 1e-3f;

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
        public static void Place(CurveSample* samples, float* keys, int sampleCount, in TextPlacement placement, int* glyphs, float* centers, int glyphCount, float3* straight, float3* output, float3x4* frames)
        {
            var total = keys[sampleCount - 1];
            for (var g = 0; g < glyphCount; g++)
            {
                var start = glyphs[g];
                var center = centers[g];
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
                if (frames == null) continue;
                var pivot = origin - (forward * center + up * placement.Baseline) * placement.Scale;
                frames[g] = new float3x4(forward * placement.Scale, up * placement.Scale, normal * placement.Scale, pivot);
            }
        }

        [BurstCompile]
        public static void Unplace(in float4x4 worldToLocal, int* glyphs, float4* anchors, int glyphCount, float3x4* frames, float3* live, float3* uploaded, float3* straight)
        {
            if (math.abs(math.determinant(worldToLocal)) < MinFrameDeterminant) return;
            var localToWorld = math.inverse(worldToLocal);
            for (var g = 0; g < glyphCount; g++)
            {
                var start = glyphs[g];
                var edited = false;
                for (var v = 0; v < QuadVertices; v++) edited |= math.any(math.asuint(live[start + v]) != math.asuint(uploaded[start + v]));
                if (!edited) continue;
                var anchor = anchors[g];
                var tolerance = anchor.w * StraightWriteTolerance;
                var liveCentre = (live[start] + live[start + 1] + live[start + 2] + live[start + 3]) * (1f / QuadVertices);
                if (math.distancesq(liveCentre, anchor.xyz) <= tolerance * tolerance)
                {
                    for (var v = 0; v < QuadVertices; v++) straight[start + v] = live[start + v];
                    continue;
                }
                var frame = frames[g];
                var placement = new float4x4(new float4(frame.c0, 0f), new float4(frame.c1, 0f), new float4(frame.c2, 0f), new float4(frame.c3, 1f));
                if (math.abs(math.determinant(placement)) < MinFrameDeterminant) continue;
                var inverse = math.mul(math.inverse(placement), localToWorld);
                for (var v = 0; v < QuadVertices; v++) straight[start + v] = math.mul(inverse, new float4(live[start + v], 1f)).xyz;
            }
        }
    }
}
