using System.Collections;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class MeshBaseTests : MeshFixture
    {
        static void AssertMatchesSpline(SplineTube tube)
        {
            var vertices = tube.Mesh.vertices;
            var columns = tube.Sides + 1;
            tube.GetSample(2, out var sample);
            for (var j = 0; j < columns; j++)
            {
                float3 world = tube.transform.TransformPoint(vertices[2 * columns + j]);
                Assert.That(math.distance(world, sample.Position), Is.EqualTo(sample.Size * 0.5f).Within(1e-3f));
            }
        }

        [UnityTest]
        public IEnumerator GeneratorOnAnotherObjectFollowsBothTransforms([Values] SplineSpace space)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            spline.Space = space;
            var tube = CreateGenerator<SplineTube>(spline);
            yield return null;
            var builds = tube.GenerateCount;
            tube.transform.position = new Vector3(3f, 4f, 5f);
            tube.transform.rotation = Quaternion.Euler(0f, 45f, 10f);
            yield return null;
            Assert.That(tube.GenerateCount, Is.GreaterThan(builds));
            AssertMatchesSpline(tube);
            spline.transform.position = new Vector3(-6f, 2f, 1f);
            yield return null;
            yield return null;
            AssertMatchesSpline(tube);
            builds = tube.GenerateCount;
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(tube.GenerateCount, Is.EqualTo(builds), "no rebuild while nothing moves");
        }

        [Test]
        public void IndexFormatOverride([Values] MeshIndexFormat format)
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(4)));
            tube.IndexFormat = format;
            tube.RebuildImmediate();
            var expected = format == MeshIndexFormat.UInt32 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            Assert.That(tube.Mesh.indexFormat, Is.EqualTo(expected));
            Assert.That(tube.UsedIndexFormat, Is.EqualTo(expected));
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, MeshCheck.Surface);
        }

        [Test]
        public void AutoFallsBackTo32BitWhenThereAreTooManyVertices()
        {
            var points = new ControlPoint[300];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i, math.sin(i * 0.3f), 0f));
            var tube = CreateGenerator<SplineTube>(CreateSpline(points, SplineType.CatmullRom, 8));
            tube.Sides = 40;
            tube.IndexFormat = MeshIndexFormat.Auto;
            tube.RebuildImmediate();
            Assert.That(tube.VertexCount, Is.GreaterThan(65535));
            Assert.That(tube.Mesh.indexFormat, Is.EqualTo(IndexFormat.UInt32));
            var indices = tube.Mesh.GetIndices(0);
            Assert.That(indices[indices.Length - 1], Is.LessThan(tube.VertexCount));
        }

        [Test]
        public void LineShadersLoadFromResources()
        {
            Assert.That(Resources.Load<Shader>(SplineLine.ShaderResource), Is.Not.Null);
            Assert.That(Resources.Load<Shader>(SplineLine.OpaqueShaderResource), Is.Not.Null);
            Assert.That(Resources.Load<Shader>(SplineLine.ShaderResource).name, Is.EqualTo(SplineLine.ShaderName));
            Assert.That(SplineLine.DefaultMaterial.shader, Is.SameAs(Resources.Load<Shader>(SplineLine.ShaderResource)));
        }

        [Test]
        public void BakeReturnsAnIndependentStaticCopy([Values] bool doubleSided)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(5));
            var tube = CreateGenerator<SplineTube>(spline);
            tube.DoubleSided = doubleSided;
            tube.RebuildImmediate();
            var baked = tube.Bake();
            try
            {
                Assert.That(baked, Is.Not.SameAs(tube.Mesh));
                Assert.That(baked.hideFlags, Is.EqualTo(HideFlags.None));
                Assert.That(baked.vertexCount, Is.EqualTo(tube.Mesh.vertexCount));
                Assert.That(baked.subMeshCount, Is.EqualTo(tube.Mesh.subMeshCount));
                Assert.That(baked.indexFormat, Is.EqualTo(tube.Mesh.indexFormat));
                Assert.That(baked.bounds, Is.EqualTo(tube.Mesh.bounds));
                Assert.That(baked.GetIndices(0), Is.EqualTo(tube.Mesh.GetIndices(0)));
                var before = baked.vertices;
                spline.SetPointPosition(2, new float3(4f, 8f, 0f), SplineSpace.Local);
                spline.RebuildImmediate();
                tube.RebuildImmediate();
                Assert.That(tube.Mesh.vertices, Is.Not.EqualTo(before));
                Assert.That(baked.vertices, Is.EqualTo(before));
                MeshTestUtility.Validate(baked, baked.GetIndices(0).Length / 3, MeshCheck.Surface);
            }
            finally
            {
                Object.DestroyImmediate(baked);
            }
        }
    }
}
