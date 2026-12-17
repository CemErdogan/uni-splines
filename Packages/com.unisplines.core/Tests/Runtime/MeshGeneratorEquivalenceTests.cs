using NUnit.Framework;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class MeshGeneratorEquivalenceTests : MeshFixture
    {
        static readonly ModifierRegion Middle = new ModifierRegion(0.2, 0.7, 0.3f, 0.7f);

        static ControlPoint[] Circle(float radius = 4f, int count = 6)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = 2f * math.PI * i / count;
                points[i] = new ControlPoint(new float3(radius * math.cos(angle), 0f, radius * math.sin(angle)));
            }
            return points;
        }

        static ControlPoint[] Star(int count)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = 2f * math.PI * i / count;
                var radius = i % 2 == 0 ? 4f : 2.5f;
                points[i] = new ControlPoint(new float3(radius * math.cos(angle), 0.2f * math.sin(3f * angle), radius * math.sin(angle)));
            }
            return points;
        }

        static void ApplySurfaceOptions(SplineMeshGenerator generator, int scenario)
        {
            switch (scenario)
            {
                case 2:
                    generator.UVScale = new float2(2f, 0.5f);
                    generator.UVOffset = new float2(0.3f, -0.2f);
                    generator.UVRotation = 30f;
                    generator.UVMode = UVMode.Clamp;
                    break;
                case 3:
                    generator.UVMode = UVMode.UniformClamp;
                    generator.SetClipRange(0.1, 0.9);
                    generator.UVScale = new float2(1.5f, 3f);
                    break;
                case 4:
                    generator.UVMode = UVMode.UniformClip;
                    generator.UVScale = new float2(0f, 1f);
                    generator.UVRotation = 90f;
                    break;
                case 5:
                    generator.SizeModifier.AddKey(new SizeKey(Middle, 2f));
                    generator.ColorModifier.AddKey(new ColorKey(Middle, Color.red));
                    generator.OffsetModifier.AddKey(new OffsetKey(Middle, new float2(0.3f, -0.2f)));
                    generator.RotationModifier.AddKey(new RotationKey(Middle, new float3(0f, 0f, 40f)));
                    generator.Color = new Color(0.2f, 0.6f, 0.9f, 0.5f);
                    generator.MeshScaleRegion.Keys = new[] { new MeshScaleKey(new ModifierRegion(0.4, 0.9), new float3(2f, 0.5f, 1f)) };
                    break;
                case 6:
                    generator.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(20f, 40f, 10f));
                    generator.transform.localScale = new Vector3(1.5f, 0.5f, 2f);
                    break;
                case 7:
                    generator.MeshScaleRegion.Keys = new[]
                    {
                        new MeshScaleKey(new ModifierRegion(0.1, 0.4), new float3(0f, 1f, 1f)),
                        new MeshScaleKey(new ModifierRegion(0.6, 0.9), new float3(1f, 0f, 1f))
                    };
                    break;
                case 10:
                    generator.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(20f, 40f, 10f));
                    generator.transform.localScale = new Vector3(-1.5f, 0.5f, 2f);
                    generator.UVScale = new float2(-2f, 1.5f);
                    generator.UVMode = UVMode.UniformClip;
                    break;
                case 8:
                    generator.Offset = new float3(0.2f, 0.1f, 0f);
                    generator.Rotation = 30f;
                    generator.DoubleSided = true;
                    generator.FlipFaces = true;
                    break;
            }
        }

        static int CompareOptions(SplineMeshGenerator generator, ReferenceGenerate reference, bool degenerate, string label, int uvUlps = 1)
        {
            var compared = 0;
            for (var options = 0; options < 8; options++)
            {
                generator.Multithreaded = (options & 1) != 0;
                generator.CalculateTangents = (options & 2) != 0;
                generator.NormalMethod = (options & 4) != 0 ? NormalMethod.Recalculate : NormalMethod.SplineNormals;
                generator.RebuildImmediate();
                if (MeshEquivalence.Compare(generator, reference, degenerate, $"{label} options {options}", uvUlps)) compared++;
            }
            return compared;
        }

        [Test]
        public void PathMatchesReferenceImplementation([Values(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10)] int scenario, [Values(1, 4)] int slices, [Values] bool shape, [Values] bool compensate)
        {
            var closed = scenario == 1;
            var points = closed ? Circle() : scenario == 9 ? MeshTestUtility.Corner() : MeshTestUtility.Wave(6);
            var spline = CreateSpline(points, scenario == 9 ? SplineType.Linear : SplineType.CatmullRom, 10, closed);
            var path = CreateGenerator<SplinePathMesh>(spline);
            path.Size = 0.4f;
            path.Slices = slices;
            path.UseShapeCurve = shape;
            path.ShapeExposure = 0.6f;
            path.CompensateCorners = compensate;
            ApplySurfaceOptions(path, scenario);
            ReferenceGenerate reference = (in MeshTarget target, float* margins) => ReferencePathMeshJob.From(path.CreateJob(target), target, margins).Run();
            Assert.That(CompareOptions(path, reference, scenario == 7, $"path scenario {scenario} slices {slices} shape {shape} compensate {compensate}"), Is.EqualTo(8));
        }

        [Test]
        public void WaveformMatchesReferenceImplementation([Values(0, 1, 2, 3, 4, 5, 6, 7, 8)] int scenario, [Values] WaveformAxis axis, [Values] bool symmetry, [Values(1, 3)] int slices)
        {
            ControlPoint[] points;
            if (scenario == 1) points = new[] { new ControlPoint(new float3(0f, 1f, 0f)), new ControlPoint(new float3(1f, -1f, 0.5f)), new ControlPoint(new float3(2f, 0f, 0f)), new ControlPoint(new float3(3f, 1f, -0.5f)), new ControlPoint(new float3(4f, -0.5f, 1f)) };
            else if (scenario == 5) points = Circle();
            else if (scenario == 7) points = MeshTestUtility.Wave(6);
            else points = new[] { new ControlPoint(new float3(0f, 1f, 0f)), new ControlPoint(new float3(1f, 2f, 0f)), new ControlPoint(new float3(2f, 1.5f, 0f)), new ControlPoint(new float3(3f, 1f, 0f)) };
            var spline = CreateSpline(points, scenario == 0 || scenario == 1 ? SplineType.Linear : SplineType.CatmullRom, scenario == 0 ? 2 : 8, scenario == 5);
            var waveform = CreateGenerator<SplineWaveform>(spline);
            waveform.Axis = axis;
            waveform.Symmetry = symmetry;
            waveform.Slices = slices;
            switch (scenario)
            {
                case 2:
                    waveform.UVScale = new float2(2f, 0.5f);
                    waveform.UVOffset = new float2(0.3f, -0.2f);
                    waveform.UVRotation = 30f;
                    break;
                case 8:
                    waveform.transform.SetPositionAndRotation(new Vector3(0.5f, 0.3f, -0.2f), Quaternion.Euler(20f, 40f, 10f));
                    waveform.transform.localScale = new Vector3(1.5f, 0.5f, 2f);
                    break;
                case 3:
                    var rotation = Quaternion.Euler(20f, 40f, 10f);
                    waveform.transform.SetPositionAndRotation(rotation * Vector3.one * -10f, rotation);
                    waveform.transform.localScale = new Vector3(1.5f, 0.5f, 2f);
                    break;
                case 4:
                    waveform.ColorModifier.AddKey(new ColorKey(Middle, Color.red));
                    waveform.Color = new Color(0.2f, 0.6f, 0.9f, 0.5f);
                    waveform.UVScale = new float2(0f, 1f);
                    break;
                case 6:
                    waveform.DoubleSided = true;
                    waveform.FlipFaces = true;
                    break;
            }
            ReferenceGenerate reference = (in MeshTarget target, float* margins) => ReferenceWaveformMeshJob.From(waveform.CreateJob(target), target, margins).Run();
            var compared = 0;
            for (var wrap = 0; wrap < 4; wrap++)
            {
                waveform.UVWrap = (WaveformUVWrap)wrap;
                compared += CompareOptions(waveform, reference, scenario == 1 || scenario == 5 || scenario == 8, $"waveform scenario {scenario} axis {axis} symmetry {symmetry} slices {slices} wrap {(WaveformUVWrap)wrap}", 2);
            }
            Assert.That(compared, Is.EqualTo(32));
        }

        [Test]
        public void LoftMatchesReferenceImplementation([Values(0, 1, 2, 3, 4, 5, 6)] int scenario, [Values] LoftInterpolation interpolation, [Values] bool automaticNormals)
        {
            var railCount = scenario == 6 ? 2 : 4;
            var loft = CreateGenerator<SplineLoft>(Rail(0f, 0f, 0f));
            for (var r = 1; r < railCount; r++) loft.AddRail(Rail(r * 2f, 0.5f * r * r, 0.4f));
            loft.Interpolation = interpolation;
            loft.AutomaticNormals = automaticNormals;
            loft.Subdivisions = scenario == 6 ? 1 : 3;
            switch (scenario)
            {
                case 1:
                    loft.UVMode = UVMode.UniformClip;
                    loft.UVScale = new float2(2f, 0.5f);
                    loft.UVOffset = new float2(0.3f, -0.2f);
                    loft.UVRotation = 30f;
                    break;
                case 2:
                    loft.UVMode = UVMode.UniformClamp;
                    loft.UVScale = new float2(0f, 1f);
                    break;
                case 3:
                    loft.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(20f, 40f, 10f));
                    loft.transform.localScale = new Vector3(1.5f, 0.5f, 2f);
                    break;
                case 4:
                    loft.Color = new Color(0.2f, 0.6f, 0.9f, 0.5f);
                    loft.ColorModifier.AddKey(new ColorKey(Middle, Color.red));
                    break;
                case 5:
                    loft.DoubleSided = true;
                    loft.FlipFaces = true;
                    break;
            }
            ReferenceGenerate reference = (in MeshTarget target, float* margins) => ReferenceLoftSurfaceJob.From(loft.CreateSurfaceJob(target), target, margins).Run();
            Assert.That(CompareOptions(loft, reference, false, $"loft scenario {scenario} interpolation {interpolation} automatic {automaticNormals}"), Is.EqualTo(8));
        }

        SplineContainer Rail(float z, float y, float wobble)
        {
            var points = new ControlPoint[5];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, y + wobble * math.sin(i * 1.3f + z), z));
            return CreateSpline(points, SplineType.CatmullRom, 6);
        }

        [Test]
        public void SurfaceMatchesReferenceImplementation([Values(0, 1, 2, 3, 4, 5, 6, 7)] int scenario)
        {
            ControlPoint[] points;
            if (scenario == 6)
            {
                var star = Star(10);
                var list = new System.Collections.Generic.List<ControlPoint>();
                for (var i = 0; i < star.Length; i++)
                {
                    list.Add(star[i]);
                    if (i == 2 || i == 6) list.Add(star[i]);
                }
                points = list.ToArray();
            }
            else points = Star(scenario == 4 ? 8 : 12);
            var outline = CreateSpline(points, scenario == 6 ? SplineType.Linear : SplineType.CatmullRom, 6, true);
            if (scenario == 4) outline.Is2D = true;
            var surface = CreateGenerator<SplineSurface>(outline);
            switch (scenario)
            {
                case 1:
                    surface.Extrude = 2f;
                    break;
                case 2:
                    surface.ExtrudePath = CreateSpline(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(0f, 2f, 1f)), new ControlPoint(new float3(1f, 4f, 0f)), new ControlPoint(new float3(0f, 6f, -1f)) }, SplineType.CatmullRom, 5);
                    break;
                case 3:
                    surface.Expand = 0.5f;
                    surface.Extrude = -1.5f;
                    break;
                case 4:
                    surface.Extrude = 1f;
                    break;
                case 5:
                    surface.Extrude = 1.5f;
                    surface.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(20f, 40f, 10f));
                    surface.transform.localScale = new Vector3(1.5f, 0.5f, 2f);
                    surface.UVScale = new float2(2f, 0.5f);
                    surface.UVOffset = new float2(0.3f, -0.2f);
                    surface.UVRotation = 30f;
                    surface.SideUVScale = new float2(0.5f, 3f);
                    surface.SideUVOffset = new float2(0.1f, 0.2f);
                    break;
                case 6:
                    surface.Extrude = 1f;
                    break;
                case 7:
                    surface.Extrude = -2f;
                    surface.DoubleSided = true;
                    surface.FlipFaces = true;
                    surface.Color = new Color(0.2f, 0.6f, 0.9f, 0.5f);
                    surface.SideUVScale = new float2(0f, 1f);
                    break;
            }
            ReferenceGenerate reference = (in MeshTarget target, float* margins) => ReferenceSurfaceMeshJob.From(surface.CreateJob(target), target, margins).Run();
            Assert.That(CompareOptions(surface, reference, false, $"surface scenario {scenario}"), Is.EqualTo(8));
        }

        [Test]
        public void ExtrudeMatchesReferenceImplementation([Values(0, 1, 2, 3, 4, 5, 6)] int scenario, [Values] ExtrudeType type, [Values] ExtrudeUVMode uvMode)
        {
            var source = MeshTestUtility.SegmentedBox(4, 2f, 0.3f, true, false);
            var closed = scenario == 6;
            var spline = CreateSpline(closed ? Circle(6f, 8) : MeshTestUtility.Wave(6), SplineType.CatmullRom, 10, closed);
            var extrude = CreateGenerator<SplineExtrude>(spline);
            var channel = extrude.AddChannel();
            channel.Type = type;
            channel.Count = 4;
            channel.UVMode = uvMode;
            channel.AddMesh(source);
            switch (scenario)
            {
                case 1:
                    channel.MinOffset = new float3(-0.5f, 0f, 0f);
                    channel.MaxOffset = new float3(0.5f, 1f, 0f);
                    channel.MinRotation = new float3(0f, -30f, 0f);
                    channel.MaxRotation = new float3(0f, 30f, 10f);
                    channel.MinScale = new float3(0.5f, 1f, 1f);
                    channel.MaxScale = new float3(2f, 3f, 1.5f);
                    channel.OffsetSeed = 1;
                    channel.RotationSeed = 2;
                    channel.ScaleSeed = 3;
                    break;
                case 2:
                    channel.OverrideNormal = true;
                    channel.CustomNormal = new float3(0.3f, 1f, 0.2f);
                    break;
                case 3:
                    channel.GetMesh(0).Mirror = MirrorAxis.X;
                    channel.GetMesh(0).Rotation = new float3(0f, 0f, 30f);
                    channel.GetMesh(0).Position = new float3(0.2f, 0.1f, 0f);
                    break;
                case 4:
                    extrude.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(20f, 40f, 10f));
                    extrude.transform.localScale = new Vector3(1.5f, 0.5f, 2f);
                    extrude.UVScale = new float2(2f, 0.5f);
                    extrude.UVOffset = new float2(0.3f, -0.2f);
                    extrude.UVRotation = 30f;
                    break;
                case 5:
                    extrude.DoubleSided = true;
                    extrude.FlipFaces = true;
                    extrude.Color = new Color(0.2f, 0.6f, 0.9f, 0.5f);
                    break;
            }
            extrude.RebuildImmediate();
            ReferenceGenerate reference = (in MeshTarget target, float* margins) =>
            {
                ReferenceExtrudeMeshJob.From(extrude.CreateJob(target), target, margins).Run();
                extrude.CreateIndexJob(target.Indices).Run();
            };
            Assert.That(CompareOptions(extrude, reference, false, $"extrude scenario {scenario} type {type} uv {uvMode}"), Is.EqualTo(8));
            Object.DestroyImmediate(source);
        }
    }
}
