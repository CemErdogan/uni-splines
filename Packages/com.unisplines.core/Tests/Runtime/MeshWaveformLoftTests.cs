using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class MeshWaveformLoftTests : MeshFixture
    {
        SplineContainer Wave()
        {
            var points = new[] { new ControlPoint(new float3(0f, 1f, 0f)), new ControlPoint(new float3(1f, 2f, 0f)), new ControlPoint(new float3(2f, 1.5f, 0f)), new ControlPoint(new float3(3f, 1f, 0f)) };
            return CreateSpline(points, SplineType.Linear, 2);
        }

        SplineContainer Line(float z, float y = 0f, int points = 5, float wobble = 0f)
        {
            var line = new ControlPoint[points];
            for (var i = 0; i < points; i++) line[i] = new ControlPoint(new float3(i * 2f, y + wobble * math.sin(i * 1.3f + z), z));
            return CreateSpline(line, SplineType.CatmullRom, 6);
        }

        [Test]
        public void WaveformFillsToTheBaselineOrMirrors([Values] bool symmetry, [Values(1, 3)] int slices)
        {
            var spline = Wave();
            var waveform = CreateGenerator<SplineWaveform>(spline);
            waveform.Symmetry = symmetry;
            waveform.Slices = slices;
            waveform.RebuildImmediate();
            var columns = slices + 1;
            var vertices = waveform.Mesh.vertices;
            var normals = waveform.Mesh.normals;
            var rings = waveform.RingArray;
            Assert.That(vertices.Length, Is.EqualTo(rings.Length * columns));
            Assert.That(waveform.TriangleCount, Is.EqualTo(Strips(waveform) * slices * 2));
            Assert.That(rings.Length, Is.GreaterThan(waveform.SampleCount), "corners are duplicated");
            for (var i = 0; i < rings.Length; i++)
            {
                var sample = rings[i];
                for (var r = 0; r <= slices; r++)
                {
                    var fraction = (float)r / slices;
                    var bottom = symmetry ? -sample.Position.y : 0f;
                    var expected = new float3(sample.Position.x, math.lerp(sample.Position.y, bottom, fraction), 0f);
                    Assert.That(math.distance(vertices[i * columns + r], expected), Is.LessThan(1e-4f));
                    Assert.That(Vector3.Distance(normals[i * columns + r], Vector3.back), Is.LessThan(1e-4f));
                }
            }
            var check = MeshCheck.Surface;
            check.Handedness = !(symmetry && slices == 1);
            MeshTestUtility.Validate(waveform.Mesh, waveform.TriangleCount, check);
        }

        [Test]
        public void WaveformBaselineFollowsTheGeneratorAxisAndPosition()
        {
            var waveform = CreateGenerator<SplineWaveform>(Wave());
            waveform.transform.position = new Vector3(0f, 0.5f, 0f);
            waveform.RebuildImmediate();
            var vertices = waveform.Mesh.vertices;
            for (var i = 1; i < vertices.Length; i += 2) Assert.That(waveform.transform.TransformPoint(vertices[i]).y, Is.EqualTo(0.5f).Within(1e-4f));
            var vertical = new[] { new ControlPoint(new float3(1f, 0f, 0f)), new ControlPoint(new float3(2f, 1f, 0f)), new ControlPoint(new float3(1.5f, 2f, 0f)), new ControlPoint(new float3(1f, 3f, 0f)) };
            waveform.Spline = CreateSpline(vertical, SplineType.Linear, 2);
            waveform.Axis = WaveformAxis.X;
            waveform.transform.position = new Vector3(-1f, 0f, 0f);
            waveform.RebuildImmediate();
            vertices = waveform.Mesh.vertices;
            for (var i = 1; i < vertices.Length; i += 2) Assert.That(waveform.transform.TransformPoint(vertices[i]).x, Is.EqualTo(-1f).Within(1e-4f));
            MeshTestUtility.Validate(waveform.Mesh, waveform.TriangleCount, new MeshCheck { Winding = true, Tangents = true, MinArea = 1e-9f });
        }

        [Test]
        public void WaveformNormalsFollowAUShapedSpline()
        {
            var points = new[] { new ControlPoint(new float3(0f, 1f, 0f)), new ControlPoint(new float3(3f, 1f, 0f)), new ControlPoint(new float3(5f, 1f, 2f)), new ControlPoint(new float3(3f, 1f, 4f)), new ControlPoint(new float3(0f, 1f, 4f)) };
            var waveform = CreateGenerator<SplineWaveform>(CreateSpline(points, SplineType.CatmullRom, 10));
            var normals = waveform.Mesh.normals;
            var rings = waveform.RingArray;
            for (var i = 0; i < rings.Length; i++)
            {
                var normal = (float3)normals[i * 2];
                Assert.That(math.abs(normal.y), Is.LessThan(1e-4f));
                Assert.That(math.abs(math.dot(normal, rings[i].Forward)), Is.LessThan(1e-3f), $"ring {i}");
            }
            Assert.That(math.dot(normals[0], normals[normals.Length - 1]), Is.LessThan(-0.9f));
            MeshTestUtility.Validate(waveform.Mesh, waveform.TriangleCount, new MeshCheck { Winding = true, Tangents = true, MinArea = 1e-9f });
        }

        [Test]
        public void WaveformUVWrapModes([Values] WaveformUVWrap wrap)
        {
            var waveform = CreateGenerator<SplineWaveform>(Wave());
            waveform.UVWrap = wrap;
            waveform.RebuildImmediate();
            var uvs = waveform.Mesh.uv;
            var rings = waveform.RingArray;
            var distance = 0f;
            for (var i = 0; i < rings.Length; i++)
            {
                if (i > 0) distance += math.distance(rings[i].Position, rings[i - 1].Position);
                var uniformX = wrap == WaveformUVWrap.UniformX || wrap == WaveformUVWrap.Uniform;
                var uniformY = wrap == WaveformUVWrap.UniformY || wrap == WaveformUVWrap.Uniform;
                Assert.That(uvs[i * 2].x, Is.EqualTo(uniformX ? distance : rings[i].Percent).Within(1e-4f));
                Assert.That(uvs[i * 2].y, Is.EqualTo(0f).Within(1e-5f));
                Assert.That(uvs[i * 2 + 1].y, Is.EqualTo(uniformY ? rings[i].Position.y : 1f).Within(1e-4f));
            }
            Assert.That(uvs[uvs.Length - 2].x, Is.EqualTo(UniformLength(wrap, distance)).Within(1e-4f));
            MeshTestUtility.Validate(waveform.Mesh, waveform.TriangleCount, MeshCheck.Surface);
        }

        static float UniformLength(WaveformUVWrap wrap, float distance)
        {
            return wrap == WaveformUVWrap.UniformX || wrap == WaveformUVWrap.Uniform ? distance : 1f;
        }

        SplineLoft Loft(int rails, int subdivisions, LoftInterpolation interpolation, float wobble = 0f)
        {
            var loft = CreateGenerator<SplineLoft>(Line(0f, 0f, 5, wobble));
            for (var r = 1; r < rails; r++) loft.AddRail(Line(r * 2f, 0f, 5, wobble));
            loft.Subdivisions = subdivisions;
            loft.Interpolation = interpolation;
            loft.RebuildImmediate();
            return loft;
        }

        [Test]
        public void StraightRailsGiveAPlanarLoft([Values] LoftInterpolation interpolation, [Values(0, 3)] int subdivisions, [Values] bool automaticNormals)
        {
            var loft = Loft(3, subdivisions, interpolation);
            loft.AutomaticNormals = automaticNormals;
            loft.RebuildImmediate();
            var rows = 2 * (subdivisions + 1) + 1;
            Assert.That(loft.RowCount, Is.EqualTo(rows));
            Assert.That(loft.Mesh.vertexCount, Is.EqualTo(rows * loft.ColumnCount));
            Assert.That(loft.TriangleCount, Is.EqualTo((rows - 1) * (loft.ColumnCount - 1) * 2));
            var vertices = loft.Mesh.vertices;
            var normals = loft.Mesh.normals;
            var up = normals[0].y > 0f ? 1f : -1f;
            for (var row = 0; row < rows; row++)
            {
                for (var j = 0; j < loft.ColumnCount; j++)
                {
                    var vertex = vertices[row * loft.ColumnCount + j];
                    Assert.That(vertex.y, Is.EqualTo(0f).Within(1e-4f));
                    Assert.That(vertex.z, Is.EqualTo(4f * row / (rows - 1)).Within(1e-3f));
                    Assert.That(vertex.x, Is.EqualTo(8f * j / (loft.ColumnCount - 1)).Within(1e-3f));
                    Assert.That(normals[row * loft.ColumnCount + j].y, Is.EqualTo(up).Within(1e-4f));
                }
            }
            if (!automaticNormals) Assert.That(up, Is.EqualTo(1f));
            MeshTestUtility.Validate(loft.Mesh, loft.TriangleCount, MeshCheck.Surface);
        }

        [Test]
        public void InterpolatingModesPassThroughEveryRail([Values] LoftInterpolation interpolation)
        {
            var loft = Loft(4, 3, interpolation, 1.5f);
            var vertices = loft.Mesh.vertices;
            var worst = 0f;
            for (var rail = 0; rail < 4; rail++)
            {
                var spline = rail == 0 ? loft.Spline : loft.GetRail(rail - 1);
                var row = rail * 4;
                var expected = new CurveSample[loft.ColumnCount];
                spline.EvaluateUniform(0.0, 1.0, expected);
                for (var j = 0; j < loft.ColumnCount; j++) worst = math.max(worst, math.distance(vertices[row * loft.ColumnCount + j], expected[j].Position));
            }
            if (interpolation == LoftInterpolation.BSpline) Assert.That(worst, Is.GreaterThan(1e-2f));
            else Assert.That(worst, Is.LessThan(1e-3f));
            MeshTestUtility.Validate(loft.Mesh, loft.TriangleCount, new MeshCheck { Winding = true, Tangents = true, MinArea = 1e-9f });
        }

        SplineContainer Ring(float y)
        {
            var points = new ControlPoint[8];
            for (var i = 0; i < points.Length; i++)
            {
                math.sincos(2f * math.PI * i / points.Length, out var sin, out var cos);
                points[i] = new ControlPoint(new float3(cos * 4f, y, sin * 4f));
            }
            return CreateSpline(points, SplineType.CatmullRom, 6, true);
        }

        [Test]
        public void LoftFollowsAWrappingClipOnAClosedSpline()
        {
            var loft = CreateGenerator<SplineLoft>(Ring(0f));
            loft.AddRail(Ring(2f));
            loft.Subdivisions = 0;
            loft.SetClipRange(0.8, 0.3);
            loft.RebuildImmediate();
            var vertices = loft.Mesh.vertices;
            var last = loft.ColumnCount - 1;
            Assert.That(math.distance(vertices[0], loft.Spline.EvaluatePosition(loft.ClipFrom)), Is.LessThan(1e-3f));
            Assert.That(math.distance(vertices[last], loft.Spline.EvaluatePosition(loft.ClipTo)), Is.LessThan(1e-3f));
        }

        [Test]
        public void LoftRebuildsWhenASecondaryRailChanges()
        {
            var loft = Loft(3, 1, LoftInterpolation.Linear);
            var builds = loft.GenerateCount;
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(loft.GenerateCount, Is.EqualTo(builds));
            var rail = loft.GetRail(1);
            rail.SetPointPosition(2, new float3(4f, 3f, 4f), SplineSpace.Local);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(loft.GenerateCount, Is.EqualTo(builds + 1));
            Assert.That(loft.Mesh.bounds.max.y, Is.GreaterThan(2.5f));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(loft.GenerateCount, Is.EqualTo(builds + 1));
        }

        [Test]
        public void SeparateMaterialIdsGiveOneSubMeshPerStrip([Values] bool doubleSided)
        {
            var loft = Loft(4, 2, LoftInterpolation.CatmullRom);
            loft.SeparateMaterialIds = true;
            loft.DoubleSided = doubleSided;
            loft.RebuildImmediate();
            Assert.That(loft.Mesh.subMeshCount, Is.EqualTo(3));
            var perStrip = 3 * (loft.ColumnCount - 1) * 6 * (doubleSided ? 2 : 1);
            for (var k = 0; k < 3; k++) Assert.That(loft.Mesh.GetIndices(k).Length, Is.EqualTo(perStrip));
            var vertices = loft.Mesh.vertices;
            var indices = loft.Mesh.GetIndices(1);
            for (var i = 0; i < indices.Length; i++)
            {
                Assert.That(vertices[indices[i]].z, Is.InRange(2f - 1e-3f, 4f + 1e-3f));
            }
            MeshTestUtility.Validate(loft.Mesh, loft.TriangleCount, MeshCheck.Surface);
        }
    }
}
