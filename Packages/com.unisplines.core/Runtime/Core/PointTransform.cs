using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class PointTransform
    {
        const float SingularDeterminant = 1e-12f;
        const float MinScale = 1e-12f;

        [BurstCompile]
        public static void ToWorld(in float4x4 localToWorld, ControlPoint* points, int count)
        {
            var linear = TransformParts.Linear(localToWorld);
            var normalMatrix = TransformParts.NormalMatrix(linear);
            var scale = TransformParts.MeanScale(linear);
            for (var i = 0; i < count; i++)
            {
                ref var point = ref points[i];
                point.Position = math.transform(localToWorld, point.Position);
                point.TangentIn = math.mul(linear, point.TangentIn);
                point.TangentOut = math.mul(linear, point.TangentOut);
                SplineMath.TryNormalize(math.mul(normalMatrix, point.Normal), out point.Normal);
                point.Size *= scale;
            }
        }

        [BurstCompile]
        public static void ToLocal(in float4x4 localToWorld, ControlPoint* points, int count)
        {
            var linear = TransformParts.Linear(localToWorld);
            var scale = TransformParts.MeanScale(linear);
            var singular = math.abs(math.determinant(linear)) <= SingularDeterminant * scale * scale * scale;
            var inverse = singular ? float3x3.identity : math.inverse(linear);
            var normalInverse = singular ? float3x3.identity : math.inverse(TransformParts.NormalMatrix(linear));
            var origin = localToWorld.c3.xyz;
            for (var i = 0; i < count; i++)
            {
                ref var point = ref points[i];
                point.Position = math.mul(inverse, point.Position - origin);
                point.TangentIn = math.mul(inverse, point.TangentIn);
                point.TangentOut = math.mul(inverse, point.TangentOut);
                SplineMath.TryNormalize(math.mul(normalInverse, point.Normal), out point.Normal);
                if (scale > MinScale) point.Size /= scale;
            }
        }
    }
}
