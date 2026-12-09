using System.Collections;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class MeshLineTests : MeshFixture
    {
        static float3 Expand(Vector3 position, Vector3 normal, Vector4 tangent, float3 camera)
        {
            float3 center = position;
            var side = math.cross(camera - center, ((float4)tangent).xyz);
            if (math.lengthsq(side) < 1e-10f) side = math.cross(normal, ((float4)tangent).xyz);
            return center + math.normalize(side) * tangent.w;
        }

        [Test]
        public void VertexStreamsCarryTheDocumentedData([Values(1, 3)] int slices)
        {
            var line = CreateGenerator<SplineLine>(CreateSpline(MeshTestUtility.Wave(6)));
            line.Slices = slices;
            line.Size = 0.5f;
            line.RebuildImmediate();
            var mesh = line.Mesh;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var uvs = mesh.uv;
            var columns = slices + 1;
            Assert.That(line.RingCount, Is.EqualTo(line.SampleCount));
            MeshTestUtility.Validate(mesh, (line.RingCount - 1) * slices * 2, new MeshCheck { MinArea = -1f });
            for (var ring = 0; ring < line.RingCount; ring++)
            {
                line.GetSample(ring, out var sample);
                var halfWidth = 0.5f * sample.Size * 0.5f;
                for (var k = 0; k < columns; k++)
                {
                    var index = ring * columns + k;
                    var side = 2f * k / slices - 1f;
                    Assert.That(math.distance(vertices[index], sample.Position), Is.LessThan(1e-4f));
                    Assert.That(math.distance(((float4)tangents[index]).xyz, sample.Forward), Is.LessThan(1e-4f));
                    Assert.That(tangents[index].w, Is.EqualTo(side * halfWidth).Within(1e-4f));
                    Assert.That(math.distance((float3)normals[index], sample.Up), Is.LessThan(1e-4f));
                    Assert.That(uvs[index].x, Is.EqualTo((float)sample.Percent).Within(1e-5f));
                    Assert.That(uvs[index].y, Is.EqualTo((float)k / slices).Within(1e-5f));
                }
            }
            var max = 0f;
            for (var i = 0; i < tangents.Length; i++) max = math.max(max, math.abs(tangents[i].w));
            var bounds = mesh.bounds;
            for (var i = 0; i < vertices.Length; i++)
            {
                Assert.That(bounds.Contains(vertices[i] + Vector3.up * max * 0.999f), Is.True);
                Assert.That(bounds.Contains(vertices[i] - Vector3.forward * max * 0.999f), Is.True);
            }
        }

        [Test]
        public void ExpandedLineFacesEveryCamera()
        {
            var line = CreateGenerator<SplineLine>(CreateSpline(MeshTestUtility.Wave(6)));
            line.Slices = 2;
            line.RebuildImmediate();
            var mesh = line.Mesh;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var indices = mesh.GetIndices(0);
            var cameras = new[] { new float3(5f, 20f, 3f), new float3(5f, -20f, -3f), new float3(-10f, 25f, -30f), new float3(5f, 0.5f, 40f) };
            for (var c = 0; c < cameras.Length; c++)
            {
                var camera = cameras[c];
                for (var t = 0; t < indices.Length; t += 3)
                {
                    var a = Expand(vertices[indices[t]], normals[indices[t]], tangents[indices[t]], camera);
                    var b = Expand(vertices[indices[t + 1]], normals[indices[t + 1]], tangents[indices[t + 1]], camera);
                    var d = Expand(vertices[indices[t + 2]], normals[indices[t + 2]], tangents[indices[t + 2]], camera);
                    var face = math.cross(b - a, d - a);
                    Assert.That(math.length(face), Is.GreaterThan(1e-7f));
                    Assert.That(math.dot(face, camera - a), Is.GreaterThan(0f), $"camera {c} triangle {t / 3}");
                }
            }
        }

        [Test]
        public void AutoOrientOffMatchesThePathGeometry([Values(1, 4)] int slices)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(6));
            var line = CreateGenerator<SplineLine>(spline);
            line.AutoOrient = false;
            line.Slices = slices;
            line.Rotation = 30f;
            line.RebuildImmediate();
            var path = CreateGenerator<SplinePathMesh>(spline);
            path.Slices = slices;
            path.Rotation = 30f;
            path.RebuildImmediate();
            var lineVertices = line.Mesh.vertices;
            var pathVertices = path.Mesh.vertices;
            Assert.That(lineVertices.Length, Is.EqualTo(pathVertices.Length));
            Assert.That(line.Mesh.GetIndices(0), Is.EqualTo(path.Mesh.GetIndices(0)));
            var tangents = line.Mesh.tangents;
            for (var i = 0; i < lineVertices.Length; i++)
            {
                Assert.That(Vector3.Distance(lineVertices[i], pathVertices[i]), Is.LessThan(1e-4f));
                Assert.That(tangents[i].w, Is.EqualTo(0f));
            }
            MeshTestUtility.Validate(line.Mesh, (line.RingCount - 1) * slices * 2, new MeshCheck { Winding = true, MinArea = 1e-9f });
        }

        [Test]
        public void DefaultMaterialUsesTheLineShader()
        {
            var line = CreateGenerator<SplineLine>(CreateSpline(MeshTestUtility.Wave(4)));
            var material = line.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(material, Is.Not.Null);
            Assert.That(material.shader.name, Is.EqualTo(SplineLine.ShaderName));
            Assert.That(material.shader.isSupported, Is.True);
            Assert.That(Shader.Find(SplineLine.OpaqueShaderName), Is.Not.Null);
            var other = CreateGenerator<SplineLine>(CreateSpline(MeshTestUtility.Wave(4)));
            Assert.That(other.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(material));
            var custom = new Material(Shader.Find(SplineLine.OpaqueShaderName));
            var gameObject = CreateObject("Custom");
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = custom;
            gameObject.AddComponent<SplineLine>();
            Assert.That(gameObject.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(custom));
            Object.DestroyImmediate(custom);
        }

        [UnityTest]
        public IEnumerator LineIsBuiltOnceWhileTheCameraMoves()
        {
            var camera = CreateObject("Camera").AddComponent<Camera>();
            var second = CreateObject("Second").AddComponent<Camera>();
            second.orthographic = true;
            var line = CreateGenerator<SplineLine>(CreateSpline(MeshTestUtility.Wave(6)));
            camera.transform.LookAt(line.transform);
            yield return null;
            var builds = line.GenerateCount;
            for (var frame = 0; frame < 30; frame++)
            {
                camera.transform.position = new Vector3(frame, 5f + frame * 0.5f, -10f);
                camera.transform.LookAt(new Vector3(5f, 0f, 0f));
                second.transform.position = new Vector3(-frame, 10f, 0f);
                yield return null;
            }
            Assert.That(line.GenerateCount, Is.EqualTo(builds));
        }
    }
}
