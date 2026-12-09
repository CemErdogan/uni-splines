using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class BendKernel
    {
        public static float3x3 AxisBasis(BendAxis axis)
        {
            switch (axis)
            {
                case BendAxis.X:
                    return new float3x3(new float3(0f, 0f, 1f), new float3(0f, 1f, 0f), new float3(-1f, 0f, 0f));
                case BendAxis.Y:
                    return new float3x3(new float3(1f, 0f, 0f), new float3(0f, 0f, 1f), new float3(0f, -1f, 0f));
                default:
                    return float3x3.identity;
            }
        }

        public static float3x3 Cofactor(in float3x3 matrix)
        {
            return new float3x3(math.cross(matrix.c1, matrix.c2), math.cross(matrix.c2, matrix.c0), math.cross(matrix.c0, matrix.c1));
        }

        public static float Determinant(in float3x3 matrix)
        {
            return math.dot(matrix.c0, math.cross(matrix.c1, matrix.c2));
        }

        public static void Deform(in BendCurve curve, float3 local, float sizeWeight, out float3 position, out float3x3 jacobian, out float scale)
        {
            var key = (local.z - curve.Min) * curve.KeyScale;
            SampleTrack.Evaluate(curve.Samples, curve.Keys, curve.Count, key, out var frame);
            scale = math.lerp(1f, frame.Size, sizeWeight);
            var scaleRate = frame.SizeRate * sizeWeight;
            var offset = local.x * frame.Right + local.y * frame.Up;
            position = frame.Position + scale * offset;
            var along = (frame.PositionRate + scaleRate * offset + scale * (local.x * frame.RightRate + local.y * frame.UpRate)) * curve.KeyScale;
            jacobian = new float3x3(scale * frame.Right, scale * frame.Up, along);
        }

        public static void DeformVertex(in BendCurve curve, in BendTargetData target, float3 position, float3 normal, float4 tangent, out float3 bentPosition, out float3 bentNormal, out float4 bentTangent)
        {
            var local = math.mul(target.RestToAxis, new float4(position, 1f)).xyz;
            Deform(curve, local, target.SizeWeight, out var world, out var jacobian, out _);
            bentPosition = math.mul(target.WorldToLocal, new float4(world, 1f)).xyz;
            var axisNormal = math.mul(target.RestNormal, normal);
            var worldNormal = axisNormal.x * math.cross(jacobian.c1, jacobian.c2) + axisNormal.y * math.cross(jacobian.c2, jacobian.c0) + axisNormal.z * math.cross(jacobian.c0, jacobian.c1);
            var sign = Determinant(jacobian) < 0f ? -target.Sign : target.Sign;
            bentNormal = math.normalizesafe(math.mul(target.LocalNormal, worldNormal) * sign);
            var axisTangent = math.mul(new float3x3(target.RestToAxis), tangent.xyz);
            var worldTangent = jacobian.c0 * axisTangent.x + jacobian.c1 * axisTangent.y + jacobian.c2 * axisTangent.z;
            bentTangent = new float4(math.normalizesafe(math.mul(new float3x3(target.WorldToLocal), worldTangent)), tangent.w * sign);
        }

        public static int FindTarget(BendTargetData* targets, int count, int vertex)
        {
            var low = 0;
            var high = count - 1;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (targets[middle].Start <= vertex) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        [BurstCompile]
        public static float BuildKeys(CurveSample* samples, int count, int byDistance, float* keys)
        {
            return SampleTrack.BuildKeys(samples, count, byDistance != 0, keys);
        }

        [BurstCompile]
        public static void TargetBounds(float3* positions, BendTargetData* targets, int targetCount, float3* minimums, float3* maximums)
        {
            for (var t = 0; t < targetCount; t++)
            {
                var start = targets[t].Start;
                var end = start + targets[t].Count;
                var low = new float3(float.MaxValue);
                var high = new float3(float.MinValue);
                for (var i = start; i < end; i++)
                {
                    low = math.min(low, positions[i]);
                    high = math.max(high, positions[i]);
                }
                if (end == start) low = high = float3.zero;
                minimums[t] = low;
                maximums[t] = high;
            }
        }

        [BurstCompile]
        public static void Extend(float3* positions, int count, in float4x4 matrix, ref float3 minimum, ref float3 maximum)
        {
            var low = minimum;
            var high = maximum;
            for (var i = 0; i < count; i++)
            {
                var point = math.mul(matrix, new float4(positions[i], 1f)).xyz;
                low = math.min(low, point);
                high = math.max(high, point);
            }
            minimum = low;
            maximum = high;
        }

        [BurstCompile]
        public static void Poses(in BendCurve curve, in float3x3 axis, in quaternion bender, BendPose* rest, BendPose* output, int count)
        {
            var axisRotation = new quaternion(axis);
            for (var i = 0; i < count; i++)
            {
                var pose = rest[i];
                Deform(curve, math.mul(axis, pose.Position), pose.SizeWeight, out var world, out var jacobian, out var scale);
                var rotation = pose.ApplyRotation != 0 ? math.mul(quaternion.LookRotationSafe(jacobian.c2, jacobian.c1), math.mul(axisRotation, pose.Rotation)) : math.mul(bender, pose.Rotation);
                output[i] = new BendPose { Position = world, Rotation = math.normalize(rotation), SizeWeight = pose.SizeWeight, ApplyRotation = pose.ApplyRotation, Scale = scale };
            }
        }

        [BurstCompile]
        public static void Points(in BendCurve curve, in float3x3 axis, ControlPoint* rest, float* sizeWeights, ControlPoint* output, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var point = rest[i];
                Deform(curve, math.mul(axis, point.Position), sizeWeights[i], out var world, out var jacobian, out var scale);
                point.Position = world;
                point.TangentIn = math.mul(jacobian, math.mul(axis, point.TangentIn));
                point.TangentOut = math.mul(jacobian, math.mul(axis, point.TangentOut));
                var normal = math.mul(jacobian, math.mul(axis, point.Normal));
                if (math.lengthsq(normal) > SplineMath.DirectionEpsilonSq) point.Normal = math.normalize(normal);
                point.Size *= scale;
                output[i] = point;
            }
        }
    }
}
