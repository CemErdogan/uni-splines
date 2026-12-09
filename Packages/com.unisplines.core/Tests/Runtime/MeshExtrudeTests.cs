using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class MeshExtrudeTests : MeshFixture
    {
        readonly List<Mesh> _meshes = new List<Mesh>();

        [TearDown]
        public void DestroyMeshes()
        {
            for (var i = 0; i < _meshes.Count; i++)
            {
                if (_meshes[i] != null) Object.DestroyImmediate(_meshes[i]);
            }
            _meshes.Clear();
        }

        Mesh Box(int segments = 4, float length = 2f, float half = 0.5f, bool caps = false, bool capSubMesh = false)
        {
            var mesh = MeshTestUtility.SegmentedBox(segments, length, half, caps, capSubMesh);
            _meshes.Add(mesh);
            return mesh;
        }

        SplineContainer Straight(float length)
        {
            return CreateSpline(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(0f, 0f, length)) }, SplineType.Linear, 8);
        }

        SplineContainer Arc(float radius, int points)
        {
            var arc = new ControlPoint[points];
            for (var i = 0; i < points; i++)
            {
                var angle = 0.5f * math.PI * i / (points - 1);
                arc[i] = new ControlPoint(new float3(radius * math.cos(angle), 0f, radius * math.sin(angle)));
            }
            return CreateSpline(arc, SplineType.CatmullRom, 16);
        }

        SplineExtrude Extrude(SplineContainer spline, Mesh mesh, ExtrudeType type = ExtrudeType.Extrude, int count = 1)
        {
            var extrude = CreateGenerator<SplineExtrude>(spline);
            var channel = extrude.AddChannel();
            channel.Type = type;
            channel.Count = count;
            channel.AddMesh(mesh);
            extrude.RebuildImmediate();
            return extrude;
        }

        static MeshCheck Check => new MeshCheck { Winding = true, Tangents = true, Handedness = true, MinArea = 1e-9f };

        [Test]
        public void StraightSplineLeavesTheMeshUnchanged()
        {
            var source = Box(5, 6f);
            var extrude = Extrude(Straight(6f), source);
            var mesh = extrude.Mesh;
            Assert.That(mesh.vertexCount, Is.EqualTo(source.vertexCount));
            var expected = source.vertices;
            var expectedNormals = source.normals;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.That(Vector3.Distance(vertices[i], expected[i]), Is.LessThan(1e-4f), $"vertex {i}");
                Assert.That(Vector3.Distance(normals[i], expectedNormals[i]), Is.LessThan(1e-4f), $"normal {i}");
            }
            Assert.That(mesh.GetIndices(0), Is.EqualTo(source.GetIndices(0)));
            MeshTestUtility.Validate(mesh, source.GetIndices(0).Length / 3, Check);
        }

        [Test]
        public void CircularArcMatchesTheAnalyticBend()
        {
            const float radius = 10f;
            var circle = new ControlPoint[64];
            for (var i = 0; i < circle.Length; i++)
            {
                var angle = 2f * math.PI * i / circle.Length;
                circle[i] = new ControlPoint(new float3(radius * math.cos(angle), 0f, radius * math.sin(angle)));
            }
            var spline = CreateSpline(circle, SplineType.CatmullRom, 16, true);
            var length = spline.Length;
            var source = Box(120, 5f, 0.8f);
            var extrude = Extrude(spline, source);
            var stretch = length / 5f;
            var vertices = extrude.Mesh.vertices;
            var normals = extrude.Mesh.normals;
            var sourceVertices = source.vertices;
            var sourceNormals = source.normals;
            var maxPosition = 0f;
            var maxNormal = 0f;
            for (var i = 0; i < sourceVertices.Length; i++)
            {
                var v = sourceVertices[i];
                var angle = stretch * v.z / radius;
                var outward = new float3(math.cos(angle), 0f, math.sin(angle));
                var tangent = new float3(-math.sin(angle), 0f, math.cos(angle));
                var expected = outward * (radius + v.x) + new float3(0f, v.y, 0f);
                var f = stretch * (radius + v.x) / radius;
                var n = sourceNormals[i];
                var expectedNormal = math.normalize(outward * (f * n.x) + new float3(0f, f * n.y, 0f) + tangent * n.z);
                maxPosition = math.max(maxPosition, math.distance(expected, vertices[i]));
                maxNormal = math.max(maxNormal, math.distance(expectedNormal, normals[i]));
            }
            Debug.Log($"[accuracy] extrude-arc-r10 position {maxPosition} normal {maxNormal}");
            Assert.That(maxPosition, Is.LessThan(2e-3f));
            Assert.That(maxNormal, Is.LessThan(2e-3f));
            MeshTestUtility.Validate(extrude.Mesh, extrude.TriangleCount, Check);
        }

        [Test]
        public void NormalsBendOnTheInsideOfATaperedBend()
        {
            var spline = Arc(3f, 9);
            var extrude = Extrude(spline, Box(30, 4f, 0.5f, true));
            extrude.GetChannel(0).Count = 2;
            extrude.MeshScaleRegion.Keys = new[] { new MeshScaleKey(new ModifierRegion(0.2, 0.8), new float3(2f, 0.5f, 1f)) };
            extrude.RebuildImmediate();
            MeshTestUtility.Validate(extrude.Mesh, extrude.TriangleCount, Check);
        }

        [Test]
        public void MeshScaleRegionsScaleTheCrossSection()
        {
            var extrude = Extrude(Straight(10f), Box(20, 10f, 0.5f));
            extrude.MeshScaleRegion.Keys = new[] { new MeshScaleKey(new ModifierRegion(0.4, 0.6), new float3(2f, 3f, 1f)) };
            extrude.Size = 1.5f;
            extrude.RebuildImmediate();
            var vertices = extrude.Mesh.vertices;
            var maxX = 0f;
            var maxY = 0f;
            for (var i = 0; i < vertices.Length; i++)
            {
                if (math.abs(vertices[i].z - 5f) > 1e-3f) continue;
                maxX = math.max(maxX, vertices[i].x);
                maxY = math.max(maxY, vertices[i].y);
            }
            Assert.That(maxX, Is.EqualTo(0.5f * 1.5f * 2f).Within(1e-3f));
            Assert.That(maxY, Is.EqualTo(0.5f * 1.5f * 3f).Within(1e-3f));
            Assert.That(vertices[0].x, Is.EqualTo(-0.75f).Within(1e-3f));
        }

        [Test]
        public void CountAutoCountAndSpacingLayCopiesAlongTheChannel()
        {
            var source = Box(2, 2f);
            var extrude = Extrude(Straight(10f), source);
            var channel = extrude.GetChannel(0);
            channel.AutoCount = true;
            extrude.RebuildImmediate();
            Assert.That(extrude.CopyCount, Is.EqualTo(5));
            Assert.That(extrude.VertexCount, Is.EqualTo(5 * source.vertexCount));
            channel.Spacing = 0.5f;
            extrude.RebuildImmediate();
            Assert.That(extrude.CopyCount, Is.EqualTo(4));
            AssertSlots(extrude, 8.5f / 4f, 0.5f, 0f);
            channel.AutoCount = false;
            channel.Count = 3;
            channel.Spacing = 1f;
            extrude.RebuildImmediate();
            Assert.That(extrude.CopyCount, Is.EqualTo(3));
            AssertSlots(extrude, 8f / 3f, 1f, 0f);
            var vertices = extrude.Mesh.vertices;
            var minZ = float.MaxValue;
            var maxZ = float.MinValue;
            for (var i = source.vertexCount; i < 2 * source.vertexCount; i++)
            {
                minZ = math.min(minZ, vertices[i].z);
                maxZ = math.max(maxZ, vertices[i].z);
            }
            Assert.That(minZ, Is.EqualTo(8f / 3f + 1f).Within(1e-4f));
            Assert.That(maxZ, Is.EqualTo(2f * 8f / 3f + 1f).Within(1e-4f));
            MeshTestUtility.Validate(extrude.Mesh, extrude.TriangleCount, Check);
        }

        static void AssertSlots(SplineExtrude extrude, float slot, float spacing, float start)
        {
            var copies = extrude.Copies;
            for (var i = 0; i < copies.Length; i++)
            {
                Assert.That(copies[i].SlotLength, Is.EqualTo(slot).Within(1e-4f));
                Assert.That(copies[i].SlotStart, Is.EqualTo(start + i * (slot + spacing)).Within(1e-4f));
            }
        }

        [Test]
        public void ChannelClipRangeLimitsTheCopies()
        {
            var extrude = Extrude(Straight(10f), Box(2, 1f), ExtrudeType.Extrude, 4);
            extrude.GetChannel(0).SetClipRange(0.2f, 0.6f);
            extrude.SetClipRange(0.0, 1.0);
            extrude.RebuildImmediate();
            var bounds = extrude.Mesh.bounds;
            Assert.That(bounds.min.z, Is.EqualTo(2f).Within(1e-4f));
            Assert.That(bounds.max.z, Is.EqualTo(6f).Within(1e-4f));
            extrude.SetClipRange(0.5, 1.0);
            extrude.RebuildImmediate();
            bounds = extrude.Mesh.bounds;
            Assert.That(bounds.min.z, Is.EqualTo(6f).Within(1e-3f));
            Assert.That(bounds.max.z, Is.EqualTo(8f).Within(1e-3f));
        }

        [Test]
        public void IterationOrderIsStable([Values] ExtrudeOrder order)
        {
            var spline = Straight(20f);
            var first = Extrude(spline, Box(2, 1f), ExtrudeType.Extrude, 12);
            first.GetChannel(0).AddMesh(Box(3, 2f));
            first.GetChannel(0).Order = order;
            first.GetChannel(0).OrderSeed = 7;
            first.RebuildImmediate();
            var picks = Picks(first);
            if (order == ExtrudeOrder.Ordered)
            {
                for (var i = 0; i < picks.Length; i++) Assert.That(picks[i], Is.EqualTo(i % 2));
            }
            first.RebuildImmediate();
            Assert.That(Picks(first), Is.EqualTo(picks));
            var second = Extrude(spline, Box(2, 1f), ExtrudeType.Extrude, 12);
            second.GetChannel(0).AddMesh(Box(3, 2f));
            second.GetChannel(0).Order = order;
            second.GetChannel(0).OrderSeed = 7;
            second.RebuildImmediate();
            Assert.That(Picks(second), Is.EqualTo(picks));
            if (order == ExtrudeOrder.Random)
            {
                var ones = 0;
                for (var i = 0; i < picks.Length; i++) ones += picks[i];
                Assert.That(ones, Is.GreaterThan(0).And.LessThan(picks.Length));
                second.GetChannel(0).OrderSeed = 8;
                second.RebuildImmediate();
                Assert.That(Picks(second), Is.Not.EqualTo(picks));
            }
        }

        static int[] Picks(SplineExtrude extrude)
        {
            var copies = extrude.Copies;
            var picks = new int[copies.Length];
            for (var i = 0; i < picks.Length; i++) picks[i] = copies[i].Source;
            return picks;
        }

        [Test]
        public void RandomRangesAreRespected([Values] bool uniform)
        {
            var extrude = Extrude(Straight(20f), Box(2, 1f), ExtrudeType.Place, 30);
            var channel = extrude.GetChannel(0);
            channel.MinOffset = new float3(-1f, 0f, 0f);
            channel.MaxOffset = new float3(1f, 2f, 0f);
            channel.MinRotation = new float3(0f, -30f, 0f);
            channel.MaxRotation = new float3(0f, 30f, 0f);
            channel.MinScale = new float3(0.5f, 1f, 1f);
            channel.MaxScale = new float3(2f, 3f, 1.5f);
            channel.UniformScale = uniform;
            channel.OffsetSeed = 1;
            channel.RotationSeed = 2;
            channel.ScaleSeed = 3;
            extrude.RebuildImmediate();
            var copies = extrude.Copies;
            var distinct = new HashSet<float>();
            for (var i = 0; i < copies.Length; i++)
            {
                var copy = copies[i];
                Assert.That(copy.Offset.x, Is.InRange(-1f, 1f));
                Assert.That(copy.Offset.y, Is.InRange(0f, 2f));
                Assert.That(copy.Offset.z, Is.EqualTo(0f));
                var angle = math.degrees(2f * math.acos(math.saturate(math.abs(copy.Rotation.value.w))));
                Assert.That(angle, Is.LessThanOrEqualTo(30.01f));
                Assert.That(math.abs(copy.Rotation.value.x) + math.abs(copy.Rotation.value.z), Is.LessThan(1e-5f));
                Assert.That(copy.Scale.x, Is.InRange(0.5f, 2f));
                Assert.That(copy.Scale.y, Is.InRange(1f, 3f));
                Assert.That(copy.Scale.z, Is.InRange(1f, 1.5f));
                if (uniform) Assert.That((copy.Scale.y - 1f) / 2f, Is.EqualTo((copy.Scale.x - 0.5f) / 1.5f).Within(1e-5f));
                distinct.Add(copy.Offset.x);
            }
            Assert.That(distinct.Count, Is.GreaterThan(20));
            MeshTestUtility.Validate(extrude.Mesh, extrude.TriangleCount, Check);
        }

        [Test]
        public void PlaceKeepsCopiesRigid()
        {
            var source = Box(3, 1f, 0.4f, true);
            var extrude = Extrude(Arc(6f, 9), source, ExtrudeType.Place, 5);
            var vertices = extrude.Mesh.vertices;
            var reference = source.vertices;
            var count = reference.Length;
            Assert.That(vertices.Length, Is.EqualTo(5 * count));
            for (var copy = 0; copy < 5; copy++)
            {
                for (var a = 0; a < count; a += 3)
                {
                    for (var b = a + 1; b < count; b += 5)
                    {
                        var expected = Vector3.Distance(reference[a], reference[b]);
                        Assert.That(Vector3.Distance(vertices[copy * count + a], vertices[copy * count + b]), Is.EqualTo(expected).Within(1e-4f));
                    }
                }
            }
            MeshTestUtility.Validate(extrude.Mesh, extrude.TriangleCount, Check);
        }

        [Test]
        public void RemoveInnerFacesDropsOnlyTheJoiningCaps()
        {
            var source = Box(2, 2f, 0.5f, true);
            var sideTriangles = 4 * 2 * 2;
            var extrude = Extrude(Straight(6f), source, ExtrudeType.Extrude, 3);
            Assert.That(extrude.TriangleCount, Is.EqualTo(3 * (sideTriangles + 4)));
            extrude.GetChannel(0).GetMesh(0).RemoveInnerFaces = true;
            extrude.RebuildImmediate();
            Assert.That(extrude.TriangleCount, Is.EqualTo(3 * sideTriangles + 4));
            MeshTestUtility.Validate(extrude.Mesh, extrude.TriangleCount, Check);
            MeshTestUtility.AssertWatertight(extrude.Mesh);
        }

        [Test]
        public void SubMeshMappingAndMaterialOverride()
        {
            var source = Box(2, 2f, 0.5f, true, true);
            var extrude = Extrude(Straight(4f), source, ExtrudeType.Extrude, 2);
            Assert.That(extrude.Mesh.subMeshCount, Is.EqualTo(2));
            Assert.That(extrude.Mesh.GetIndices(0).Length, Is.EqualTo(2 * 16 * 3));
            Assert.That(extrude.Mesh.GetIndices(1).Length, Is.EqualTo(2 * 4 * 3));
            extrude.GetChannel(0).GetMesh(0).SubMeshMaterials = new[] { 2, 0 };
            extrude.RebuildImmediate();
            Assert.That(extrude.Mesh.subMeshCount, Is.EqualTo(3));
            Assert.That(extrude.Mesh.GetIndices(0).Length, Is.EqualTo(2 * 4 * 3));
            Assert.That(extrude.Mesh.GetIndices(1).Length, Is.EqualTo(0));
            Assert.That(extrude.Mesh.GetIndices(2).Length, Is.EqualTo(2 * 16 * 3));
            extrude.DoubleSided = true;
            extrude.RebuildImmediate();
            Assert.That(extrude.Mesh.GetIndices(0).Length, Is.EqualTo(2 * 2 * 4 * 3));
            Assert.That(extrude.Mesh.GetIndices(2).Length, Is.EqualTo(2 * 2 * 16 * 3));
            MeshTestUtility.Validate(extrude.Mesh, extrude.TriangleCount, Check);
            extrude.DoubleSided = false;
            extrude.GetChannel(0).MaterialId = 1;
            extrude.RebuildImmediate();
            Assert.That(extrude.Mesh.subMeshCount, Is.EqualTo(2));
            Assert.That(extrude.Mesh.GetIndices(0).Length, Is.EqualTo(0));
            Assert.That(extrude.Mesh.GetIndices(1).Length, Is.EqualTo(2 * 20 * 3));
        }

        [Test]
        public void CustomHandlerRunsOncePerCopy()
        {
            var extrude = Extrude(Straight(10f), Box(2, 1f), ExtrudeType.Place, 4);
            var percents = new List<double>();
            extrude.GetChannel(0).Handler = (double percent, ref float3 offset, ref quaternion rotation, ref float3 scale) =>
            {
                percents.Add(percent);
                scale = new float3(2f);
            };
            extrude.RebuildImmediate();
            Assert.That(percents.Count, Is.EqualTo(4));
            for (var i = 0; i < 4; i++) Assert.That(percents[i], Is.EqualTo((i + 0.5) / 4.0).Within(1e-5));
            Assert.That(extrude.Mesh.bounds.size.x, Is.EqualTo(2f).Within(1e-4f));
            extrude.GetChannel(0).Handler = null;
            extrude.RebuildImmediate();
            Assert.That(extrude.Mesh.bounds.size.x, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void UnreadableSourceMeshIsReportedNotThrown()
        {
            var unreadable = Box(2, 1f);
            unreadable.UploadMeshData(true);
            Assert.That(unreadable.isReadable, Is.False);
            var extrude = Extrude(Straight(4f), unreadable);
            Assert.That(extrude.UnreadableMeshCount, Is.EqualTo(1));
            Assert.That(extrude.FirstUnreadableMesh, Is.SameAs(unreadable));
            Assert.That(extrude.VertexCount, Is.EqualTo(0));
            extrude.GetChannel(0).AddMesh(Box(2, 1f));
            extrude.RebuildImmediate();
            Assert.That(extrude.UnreadableMeshCount, Is.EqualTo(1));
            Assert.That(extrude.VertexCount, Is.GreaterThan(0));
        }

        [Test]
        public void ExtrudeIsValidWithEveryOption([Values] MirrorAxis mirror, [Values] ExtrudeUVMode uv, [Values] bool doubleSided, [Values] ExtrudeType type)
        {
            var extrude = Extrude(Arc(5f, 7), Box(6, 2f, 0.5f, true), type, 3);
            var channel = extrude.GetChannel(0);
            channel.UVMode = uv;
            channel.GetMesh(0).Mirror = mirror;
            channel.GetMesh(0).Rotation = new float3(0f, 0f, 30f);
            channel.GetMesh(0).Position = new float3(0.2f, 0.1f, 0f);
            extrude.DoubleSided = doubleSided;
            extrude.RebuildImmediate();
            var check = Check;
            check.Handedness = uv == ExtrudeUVMode.None;
            MeshTestUtility.Validate(extrude.Mesh, extrude.TriangleCount, check);
            if (mirror == MirrorAxis.X)
            {
                var plain = Extrude(Straight(2f), Box(1, 2f, 0.5f));
                plain.GetChannel(0).GetMesh(0).Position = new float3(1f, 0f, 0f);
                plain.GetChannel(0).GetMesh(0).Mirror = MirrorAxis.X;
                plain.RebuildImmediate();
                Assert.That(plain.Mesh.bounds.center.x, Is.EqualTo(1f).Within(1e-4f));
            }
        }

        [Test]
        public void CustomNormalFollowsTheFrame()
        {
            var extrude = Extrude(Arc(5f, 7), Box(6, 2f), ExtrudeType.Extrude, 2);
            extrude.GetChannel(0).OverrideNormal = true;
            extrude.GetChannel(0).CustomNormal = new float3(0f, 1f, 0f);
            extrude.RebuildImmediate();
            var normals = extrude.Mesh.normals;
            for (var i = 0; i < normals.Length; i++) Assert.That(Vector3.Distance(normals[i], Vector3.up), Is.LessThan(1e-4f));
        }

        [Test]
        public void PlaceKeepsNormalsFiniteWhenAScaleAxisIsZero([Values(0, 1, 2)] int axis)
        {
            var extrude = Extrude(Straight(10f), Box(2, 1f, 0.5f, true), ExtrudeType.Place, 3);
            var scale = new float3(1f);
            scale[axis] = 0f;
            extrude.MeshScaleRegion.Keys = new[] { new MeshScaleKey(new ModifierRegion(0.0, 1.0), scale) };
            extrude.RebuildImmediate();
            var normals = extrude.Mesh.normals;
            var tangents = extrude.Mesh.tangents;
            Assert.That(normals.Length, Is.GreaterThan(0));
            for (var i = 0; i < normals.Length; i++)
            {
                Assert.That(normals[i].magnitude, Is.EqualTo(1f).Within(1e-4f), $"normal {i}");
                Assert.That(((Vector3)tangents[i]).magnitude, Is.EqualTo(1f).Within(1e-4f), $"tangent {i}");
            }
        }
    }
}
