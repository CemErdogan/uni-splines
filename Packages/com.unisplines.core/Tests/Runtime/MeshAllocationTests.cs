using System.Collections;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class MeshAllocationTests : MeshFixture
    {
        Mesh _box;

        [TearDown]
        public void DestroyBox()
        {
            if (_box != null) Object.DestroyImmediate(_box);
        }

        static ControlPoint[] Ring(int count, float radius)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(new float3(radius * math.cos(2f * math.PI * i / count), 0f, radius * math.sin(2f * math.PI * i / count)));
            return points;
        }

        static ControlPoint[] Shifted(ControlPoint[] points, float3 offset)
        {
            for (var i = 0; i < points.Length; i++) points[i].Position += offset;
            return points;
        }

        [Test]
        public void NewGeneratorsMatchAcrossThreadingModes([Values(0, 1, 2, 3)] int kind)
        {
            var generator = Create(kind, CreateSpline(MeshTestUtility.Wave(8)), CreateSpline(Ring(8, 4f), SplineType.CatmullRom, 10, true));
            generator.Multithreaded = false;
            generator.RebuildImmediate();
            var single = generator.Vertices.ToArray();
            var singleIndices = MeshTestUtility.AllIndices(generator.Mesh);
            generator.Multithreaded = true;
            generator.RebuildImmediate();
            var parallel = generator.Vertices.ToArray();
            Assert.That(MeshTestUtility.AllIndices(generator.Mesh), Is.EqualTo(singleIndices));
            Assert.That(parallel.Length, Is.EqualTo(single.Length));
            for (var i = 0; i < single.Length; i++) Assert.That(math.all(parallel[i].Position == single[i].Position) && math.all(parallel[i].Normal == single[i].Normal) && math.all(parallel[i].Uv == single[i].Uv), Is.True, $"vertex {i}");
        }

        SplineMeshGenerator Create(int kind, SplineContainer open, SplineContainer closed)
        {
            switch (kind)
            {
                case 0:
                    var surface = CreateGenerator<SplineSurface>(closed);
                    surface.Extrude = 1f;
                    surface.Expand = 0.2f;
                    return surface;
                case 1:
                    if (_box == null) _box = MeshTestUtility.SegmentedBox(4, 2f, 0.3f, true, true);
                    var extrude = CreateGenerator<SplineExtrude>(open);
                    var channel = extrude.AddChannel();
                    channel.AddMesh(_box).RemoveInnerFaces = true;
                    channel.AutoCount = true;
                    channel.Handler = (double percent, ref float3 offset, ref quaternion rotation, ref float3 scale) => offset.y = (float)percent;
                    var placed = extrude.AddChannel();
                    placed.Type = ExtrudeType.Place;
                    placed.Count = 5;
                    placed.Order = ExtrudeOrder.Random;
                    placed.MaxScale = new float3(2f);
                    placed.AddMesh(_box);
                    return extrude;
                case 2:
                    var waveform = CreateGenerator<SplineWaveform>(open);
                    waveform.Slices = 3;
                    waveform.Symmetry = true;
                    return waveform;
                default:
                    var loft = CreateGenerator<SplineLoft>(open);
                    loft.AddRail(CreateSpline(Shifted(MeshTestUtility.Wave(8), new float3(0f, 0f, 4f))));
                    loft.AddRail(CreateSpline(Shifted(MeshTestUtility.Wave(8), new float3(0f, 2f, 8f))));
                    loft.SeparateMaterialIds = true;
                    return loft;
            }
        }

        [UnityTest]
        public IEnumerator SixtyFramesOfRebuildingNewGeneratorsDoNotAllocate()
        {
            var open = CreateSpline(MeshTestUtility.Wave(12));
            var closed = CreateSpline(Ring(12, 5f), SplineType.CatmullRom, 10, true);
            var path = CreateSpline(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(0f, -3f, 1f)), new ControlPoint(new float3(2f, -6f, 2f)) }, SplineType.CatmullRom, 6);
            var generators = new SplineMeshGenerator[5];
            for (var i = 0; i < 4; i++)
            {
                generators[i] = Create(i, open, closed);
                generators[i].Multithreaded = i % 2 == 0;
            }
            var swept = CreateGenerator<SplineSurface>(closed);
            swept.ExtrudePath = path;
            generators[4] = swept;
            var loft = (SplineLoft)generators[3];
            var probe = CreateObject("Probe").AddComponent<PhaseProbe>();
            var frame = 0;
            var buildsBefore = 0;
            var allocateOnce = false;
            var sanity = 0;
            object garbage = null;
            var window = new FrameAllocationWindow();
            probe.OnUpdate = () =>
            {
                frame++;
                window.Begin();
                if (allocateOnce) garbage = new object[16];
                open.SetPointPosition(frame % 12, new float3((frame % 12) * 2f, 1f + frame * 0.01f, 0f), SplineSpace.Local);
                closed.SetPointPosition(frame % 12, new float3(5f * math.cos(frame % 12 * 0.5236f), 0f, 5f * math.sin(frame % 12 * 0.5236f)) * (1f + 0.001f * frame), SplineSpace.Local);
                path.SetPointPosition(2, new float3(2f, -6f - frame * 0.001f, 2f), SplineSpace.Local);
                loft.GetRail(1).SetPointPosition(3, new float3(6f, 1f + frame * 0.01f, 0f), SplineSpace.Local);
                SplineSystem.Step(UpdateMode.Update);
                var blocks = window.End();
                if (allocateOnce)
                {
                    allocateOnce = false;
                    sanity = blocks;
                }
            };
            for (var i = 0; i < 30; i++) yield return null;
            allocateOnce = true;
            yield return null;
            Assert.That(sanity, Is.GreaterThan(0));
            Assert.That(garbage, Is.Not.Null);
            for (var i = 0; i < generators.Length; i++) buildsBefore += generators[i].GenerateCount;
            yield return window.Measure();
            probe.OnUpdate = null;
            var builds = -buildsBefore;
            for (var i = 0; i < generators.Length; i++) builds += generators[i].GenerateCount;
            Debug.Log($"[perf] playmode-new-mesh-generators-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames, {builds} rebuilds");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(builds, Is.GreaterThanOrEqualTo(window.MeasuredFrames * generators.Length));
            for (var i = 0; i < generators.Length; i++) Assert.That(generators[i].VertexCount, Is.GreaterThan(0), generators[i].GetType().Name);
            window.AssertNoAllocation();
        }
    }
}
