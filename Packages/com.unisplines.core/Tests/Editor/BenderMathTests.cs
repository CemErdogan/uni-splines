using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class BenderMathTests
    {
        NativeArray<CurveSample> _samples;
        NativeArray<float> _keys;

        [TearDown]
        public void TearDown()
        {
            if (_samples.IsCreated) _samples.Dispose();
            if (_keys.IsCreated) _keys.Dispose();
        }

        BendCurve Curve(float extentMin, float extent, bool byDistance = true)
        {
            _keys = new NativeArray<float>(_samples.Length, Allocator.Persistent);
            var total = BendKernel.BuildKeys((CurveSample*)_samples.GetUnsafePtr(), _samples.Length, byDistance ? 1 : 0, (float*)_keys.GetUnsafePtr());
            return new BendCurve
            {
                Samples = (CurveSample*)_samples.GetUnsafePtr(),
                Keys = (float*)_keys.GetUnsafePtr(),
                Count = _samples.Length,
                Min = extentMin,
                KeyScale = total / extent
            };
        }

        void Straight(float3 start, float3 forward, float3 up, float length, int count)
        {
            _samples = new NativeArray<CurveSample>(count, Allocator.Persistent);
            for (var i = 0; i < count; i++)
            {
                var f = i / (float)(count - 1);
                _samples[i] = new CurveSample { Position = start + forward * (length * f), Forward = forward, Up = up, Size = 1f, Color = Color.white, Percent = f };
            }
        }

        void Arc(float radius, float angle, int count, float taper = 0f)
        {
            _samples = new NativeArray<CurveSample>(count, Allocator.Persistent);
            for (var i = 0; i < count; i++)
            {
                var f = i / (float)(count - 1);
                var theta = angle * f;
                _samples[i] = new CurveSample
                {
                    Position = ArcPosition(radius, theta),
                    Forward = new float3(math.sin(theta), 0f, math.cos(theta)),
                    Up = new float3(0f, 1f, 0f),
                    Size = 1f + taper * f,
                    Color = Color.white,
                    Percent = f
                };
            }
        }

        static float3 ArcPosition(float radius, float theta)
        {
            return new float3(radius * (1f - math.cos(theta)), 0f, radius * math.sin(theta));
        }

        static float3 ArcRight(float theta)
        {
            return new float3(math.cos(theta), 0f, -math.sin(theta));
        }

        static float3x3 FiniteJacobian(in BendCurve curve, float3 local, float sizeWeight, float step)
        {
            var columns = new float3[3];
            for (var axis = 0; axis < 3; axis++)
            {
                var delta = float3.zero;
                delta[axis] = step;
                BendKernel.Deform(curve, local + delta, sizeWeight, out var plus, out _, out _);
                BendKernel.Deform(curve, local - delta, sizeWeight, out var minus, out _, out _);
                columns[axis] = (plus - minus) / (2f * step);
            }
            return new float3x3(columns[0], columns[1], columns[2]);
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance, string label)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"{label}: expected {expected} actual {actual}");
        }

        static BendTargetData Target(float4x4 restToAxis, float4x4 worldToLocal, int count)
        {
            var rest = new float3x3(restToAxis);
            var local = new float3x3(worldToLocal);
            return new BendTargetData
            {
                RestToAxis = restToAxis,
                RestNormal = BendKernel.Cofactor(rest),
                WorldToLocal = worldToLocal,
                LocalNormal = BendKernel.Cofactor(local),
                Sign = BendKernel.Determinant(rest) * BendKernel.Determinant(local) < 0f ? -1f : 1f,
                SizeWeight = 1f,
                Start = 0,
                Count = count
            };
        }

        void DeformBatch(in BendCurve curve, BendTargetData target, float3[] positions, float3[] normals, float4[] tangents, out float3[] bentPositions, out float3[] bentNormals, out float4[] bentTangents)
        {
            var count = positions.Length;
            bentPositions = new float3[count];
            bentNormals = new float3[count];
            bentTangents = new float4[count];
            for (var i = 0; i < count; i++) BendKernel.DeformVertex(curve, target, positions[i], normals[i], tangents[i], out bentPositions[i], out bentNormals[i], out bentTangents[i]);
        }

        static void RandomVertices(uint seed, int count, float3 low, float3 high, out float3[] positions, out float3[] normals, out float4[] tangents)
        {
            var random = new Unity.Mathematics.Random(seed);
            positions = new float3[count];
            normals = new float3[count];
            tangents = new float4[count];
            for (var i = 0; i < count; i++)
            {
                positions[i] = random.NextFloat3(low, high);
                normals[i] = random.NextFloat3Direction();
                var tangent = math.normalize(math.cross(normals[i], random.NextFloat3Direction()));
                tangents[i] = new float4(tangent, random.NextBool() ? 1f : -1f);
            }
        }

        [Test]
        public void StraightSplineAlongTheAxisIsTheIdentity()
        {
            Straight(new float3(0f, 0f, -2f), new float3(0f, 0f, 1f), new float3(0f, 1f, 0f), 6f, 17);
            var curve = Curve(-2f, 6f);
            RandomVertices(3, 500, new float3(-1.5f, -1.5f, -2f), new float3(1.5f, 1.5f, 4f), out var positions, out var normals, out var tangents);
            DeformBatch(curve, Target(float4x4.identity, float4x4.identity, positions.Length), positions, normals, tangents, out var bent, out var bentNormals, out var bentTangents);
            for (var i = 0; i < positions.Length; i++)
            {
                AssertClose(positions[i], bent[i], 1e-4f, "position");
                AssertClose(normals[i], bentNormals[i], 1e-4f, "normal");
                AssertClose(tangents[i].xyz, bentTangents[i].xyz, 1e-4f, "tangent");
                Assert.That(bentTangents[i].w, Is.EqualTo(tangents[i].w));
            }
        }

        [Test]
        public void StraightSplineIsTheIdentityThroughRotatedAndScaledTargets()
        {
            Straight(new float3(0f, 0f, -3f), new float3(0f, 0f, 1f), new float3(0f, 1f, 0f), 8f, 9);
            var curve = Curve(-3f, 8f);
            var meshToRest = float4x4.TRS(new float3(0.3f, -0.2f, 0.5f), quaternion.Euler(0.4f, -0.7f, 1.1f), new float3(0.5f, 1.5f, -0.8f));
            RandomVertices(5, 300, new float3(-1f), new float3(1f), out var positions, out var normals, out var tangents);
            DeformBatch(curve, Target(meshToRest, math.inverse(meshToRest), positions.Length), positions, normals, tangents, out var bent, out var bentNormals, out var bentTangents);
            for (var i = 0; i < positions.Length; i++)
            {
                AssertClose(positions[i], bent[i], 1e-4f, "position");
                AssertClose(normals[i], bentNormals[i], 1e-4f, "normal");
                AssertClose(tangents[i].xyz, bentTangents[i].xyz, 1e-4f, "tangent");
                Assert.That(bentTangents[i].w, Is.EqualTo(tangents[i].w));
            }
        }

        [Test]
        public void EveryAxisMapsAStraightSplineToTheIdentity([Values] BendAxis axis)
        {
            float3 forward;
            float3 up;
            switch (axis)
            {
                case BendAxis.X:
                    forward = new float3(1f, 0f, 0f);
                    up = new float3(0f, 1f, 0f);
                    break;
                case BendAxis.Y:
                    forward = new float3(0f, 1f, 0f);
                    up = new float3(0f, 0f, -1f);
                    break;
                default:
                    forward = new float3(0f, 0f, 1f);
                    up = new float3(0f, 1f, 0f);
                    break;
            }
            Straight(-forward, forward, up, 4f, 9);
            var curve = Curve(-1f, 4f);
            var basis = BendKernel.AxisBasis(axis);
            Assert.That(BendKernel.Determinant(basis), Is.EqualTo(1f).Within(1e-6f));
            RandomVertices(7, 200, new float3(-1f), new float3(1f), out var positions, out var normals, out var tangents);
            var axisMatrix = new float4x4(basis, float3.zero);
            DeformBatch(curve, Target(axisMatrix, float4x4.identity, positions.Length), positions, normals, tangents, out var bent, out var bentNormals, out var bentTangents);
            for (var i = 0; i < positions.Length; i++)
            {
                AssertClose(positions[i], bent[i], 1e-4f, "position");
                AssertClose(normals[i], bentNormals[i], 1e-4f, "normal");
                AssertClose(tangents[i].xyz, bentTangents[i].xyz, 1e-4f, "tangent");
            }
            var rest = new NativeArray<BendPose>(1, Allocator.Temp);
            var output = new NativeArray<BendPose>(1, Allocator.Temp);
            var rotation = quaternion.Euler(0.3f, 0.2f, -0.5f);
            rest[0] = new BendPose { Position = new float3(0.2f, -0.3f, 0.4f), Rotation = rotation, SizeWeight = 1f, ApplyRotation = 1 };
            BendKernel.Poses(curve, basis, quaternion.identity, (BendPose*)rest.GetUnsafePtr(), (BendPose*)output.GetUnsafePtr(), 1);
            AssertClose(rest[0].Position, output[0].Position, 1e-4f, "pose position");
            Assert.That(math.abs(math.dot(rotation, output[0].Rotation)), Is.GreaterThan(1f - 1e-5f));
            rest.Dispose();
            output.Dispose();
        }

        [Test]
        public void ArcMapsVerticesToAnalyticPositionsNormalsAndTangents()
        {
            const float radius = 5f;
            const float angle = math.PI * 0.5f;
            var length = radius * angle;
            Arc(radius, angle, 257);
            var curve = Curve(0f, length);
            RandomVertices(11, 1000, new float3(-1f, -1f, 0f), new float3(1f, 1f, length), out var positions, out var normals, out var tangents);
            DeformBatch(curve, Target(float4x4.identity, float4x4.identity, positions.Length), positions, normals, tangents, out var bent, out var bentNormals, out var bentTangents);
            var worst = 0f;
            var worstNormal = 0f;
            for (var i = 0; i < positions.Length; i++)
            {
                var p = positions[i];
                var theta = p.z / radius;
                var right = ArcRight(theta);
                var up = new float3(0f, 1f, 0f);
                var forward = new float3(math.sin(theta), 0f, math.cos(theta));
                var expected = ArcPosition(radius, theta) + p.x * right + p.y * up;
                var stretch = 1f - p.x / radius;
                var n = normals[i];
                var expectedNormal = math.normalize(stretch * (n.x * right + n.y * up) + n.z * forward);
                var t = tangents[i].xyz;
                var expectedTangent = math.normalize(t.x * right + t.y * up + t.z * stretch * forward);
                worst = math.max(worst, math.distance(expected, bent[i]));
                worstNormal = math.max(worstNormal, math.distance(expectedNormal, bentNormals[i]));
                AssertClose(expected, bent[i], 1e-4f, "position");
                AssertClose(expectedNormal, bentNormals[i], 2e-4f, "normal");
                AssertClose(expectedTangent, bentTangents[i].xyz, 2e-4f, "tangent");
            }
            Debug.Log($"[accuracy] bender-arc-position-max-error {worst:E2} units (radius 5, 257 samples)");
            Debug.Log($"[accuracy] bender-arc-normal-max-error {worstNormal:E2}");
        }

        [Test]
        public void JacobianMatchesFiniteDifferencesOnATaperedArc([Values(0f, 1f)] float sizeWeight)
        {
            const float radius = 4f;
            const float angle = 2f;
            const int count = 33;
            var length = radius * angle;
            Arc(radius, angle, count, 0.8f);
            var curve = Curve(0f, length);
            var random = new Unity.Mathematics.Random(19);
            var spacing = length / (count - 1);
            var worst = 0f;
            for (var i = 0; i < 200; i++)
            {
                var interval = random.NextInt(0, count - 1);
                var local = new float3(random.NextFloat(-1f, 1f), random.NextFloat(-1f, 1f), (interval + random.NextFloat(0.3f, 0.7f)) * spacing);
                BendKernel.Deform(curve, local, sizeWeight, out _, out var jacobian, out _);
                var finite = FiniteJacobian(curve, local, sizeWeight, spacing * 0.05f);
                for (var c = 0; c < 3; c++)
                {
                    worst = math.max(worst, math.distance(finite[c], jacobian[c]));
                    AssertClose(finite[c], jacobian[c], 2e-3f, $"column {c}");
                }
                var normal = random.NextFloat3Direction();
                var expected = math.normalize(math.mul(BendKernel.Cofactor(finite), normal));
                var target = Target(float4x4.identity, float4x4.identity, 1);
                target.SizeWeight = sizeWeight;
                BendKernel.DeformVertex(curve, target, local, normal, new float4(1f, 0f, 0f, 1f), out _, out var bentNormal, out _);
                AssertClose(expected, bentNormal, 2e-3f, "normal");
                var tangent = random.NextFloat3Direction();
                var expectedTangent = math.normalize(math.mul(finite, tangent));
                BendKernel.DeformVertex(curve, target, local, normal, new float4(tangent, 1f), out _, out _, out var bentTangent);
                AssertClose(expectedTangent, bentTangent.xyz, 2e-3f, "tangent");
            }
            Debug.Log($"[accuracy] bender-jacobian-vs-finite-difference-max {worst:E2} (size weight {sizeWeight})");
        }

        [Test]
        public void PercentMappingFollowsSamplePercents()
        {
            Straight(float3.zero, new float3(0f, 0f, 1f), new float3(0f, 1f, 0f), 10f, 11);
            for (var i = 0; i < _samples.Length; i++)
            {
                var sample = _samples[i];
                var f = i / 10f;
                sample.Position = new float3(0f, 0f, 10f * f * f);
                _samples[i] = sample;
            }
            var curve = Curve(0f, 10f, false);
            BendKernel.Deform(curve, new float3(0f, 0f, 5f), 0f, out var percentMapped, out _, out _);
            var distanceCurve = Curve(0f, 10f);
            BendKernel.Deform(distanceCurve, new float3(0f, 0f, 5f), 0f, out var distanceMapped, out _, out _);
            Assert.That(percentMapped.z, Is.EqualTo(2.5f).Within(0.05f));
            Assert.That(distanceMapped.z, Is.EqualTo(5f).Within(1e-3f));
        }

        [Test]
        public void ControlPointsAreMappedThroughTheDeformation()
        {
            const float radius = 5f;
            const float angle = 1.5f;
            Arc(radius, angle, 129);
            var length = radius * angle;
            var curve = Curve(0f, length);
            var rest = new NativeArray<ControlPoint>(2, Allocator.Temp);
            var output = new NativeArray<ControlPoint>(2, Allocator.Temp);
            var weights = new NativeArray<float>(2, Allocator.Temp);
            rest[0] = new ControlPoint(new float3(0f, 0.5f, 0f)) { TangentOut = new float3(0f, 0f, 1f) };
            rest[1] = new ControlPoint(new float3(0f, 0f, length)) { TangentIn = new float3(0f, 0f, -1f), Normal = new float3(1f, 0f, 0f) };
            BendKernel.Points(curve, float3x3.identity, (ControlPoint*)rest.GetUnsafePtr(), (float*)weights.GetUnsafePtr(), (ControlPoint*)output.GetUnsafePtr(), 2);
            AssertClose(new float3(0f, 0.5f, 0f), output[0].Position, 1e-4f, "start");
            AssertClose(new float3(0f, 0f, 1f), output[0].TangentOut, 1e-3f, "start tangent");
            AssertClose(ArcPosition(radius, angle), output[1].Position, 1e-4f, "end");
            AssertClose(-new float3(math.sin(angle), 0f, math.cos(angle)), output[1].TangentIn, 1e-3f, "end tangent");
            AssertClose(ArcRight(angle), output[1].Normal, 1e-3f, "end normal");
            rest.Dispose();
            output.Dispose();
            weights.Dispose();
        }
    }
}
