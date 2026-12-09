using System.Collections.Generic;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Tests
{
    public class EditorWindowToolTests
    {
        const string PrefabFolder = "Assets/UniSplinesWindowTestPrefabs";

        readonly List<Object> _objects = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(PrefabFolder);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
            Undo.ClearAll();
            AssetDatabase.DeleteAsset(PrefabFolder);
        }

        SplineContainer CreateSpline(string name, int pointCount)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            var container = gameObject.AddComponent<SplineContainer>();
            var points = new ControlPoint[pointCount];
            for (var i = 0; i < pointCount; i++) points[i] = new ControlPoint(new float3(i * 2f, 0f, 0f));
            container.SetPoints(points);
            return container;
        }

        static ControlPoint[] Poles()
        {
            return new[]
            {
                new ControlPoint(new float3(0f, 5f, 0f)),
                new ControlPoint(new float3(10f, 6f, 0f)),
                new ControlPoint(new float3(20f, 5f, 3f)),
                new ControlPoint(new float3(30f, 4f, 0f)),
                new ControlPoint(new float3(40f, 5f, -2f))
            };
        }

        [Test]
        public void CatenaryWithoutSelectionEqualsSplineOps([Values] CatenaryMode mode, [Values(SplineType.Bezier, SplineType.CatmullRom)] SplineType type, [Values] bool closed)
        {
            var points = Poles();
            var settings = new CatenarySettings { Mode = mode, Amount = 1.5f, PointsPerSpan = 3, Gravity = new Vector3(0f, -2f, 0f) };
            var preview = new NativeList<ControlPoint>(Allocator.Temp);
            var expected = new NativeList<ControlPoint>(Allocator.Temp);
            CatenaryBuilder.Build(points, closed, type, System.ReadOnlySpan<int>.Empty, settings, preview);
            if (mode == CatenaryMode.Sag) SplineOps.CatenaryBySag(points, closed, type, settings.Gravity, 1.5f, 3, expected);
            else SplineOps.CatenaryBySlack(points, closed, type, settings.Gravity, 1.5f, 3, expected);
            Assert.That(preview.Length, Is.EqualTo(expected.Length));
            for (var i = 0; i < expected.Length; i++) Assert.That(preview[i].Equals(expected[i]), Is.True, $"point {i}");
            preview.Dispose();
            expected.Dispose();
        }

        [Test]
        public void CatenaryBetweenSelectedPointsKeepsOtherSpans()
        {
            var points = Poles();
            var settings = new CatenarySettings { Amount = 2f, PointsPerSpan = 3 };
            var output = new NativeList<ControlPoint>(Allocator.Temp);
            CatenaryBuilder.Build(points, false, SplineType.CatmullRom, new[] { 2, 1 }, settings, output);
            Assert.That(output.Length, Is.EqualTo(8));
            Assert.That(output[0].Position, Is.EqualTo(points[0].Position));
            Assert.That(output[1].Position, Is.EqualTo(points[1].Position));
            Assert.That(output[5].Position, Is.EqualTo(points[2].Position));
            Assert.That(output[7].Position, Is.EqualTo(points[4].Position));
            for (var i = 2; i <= 4; i++) Assert.That(output[i].Position.y, Is.LessThan(5f));
            CatenaryBuilder.Build(points, true, SplineType.CatmullRom, new[] { 4, 0, 1 }, settings, output);
            Assert.That(output.Length, Is.EqualTo(11));
            Assert.That(output[0].Position, Is.EqualTo(points[0].Position));
            Assert.That(output[4].Position, Is.EqualTo(points[1].Position));
            Assert.That(output[5].Position, Is.EqualTo(points[2].Position));
            Assert.That(output[7].Position, Is.EqualTo(points[4].Position));
            for (var i = 8; i <= 10; i++) Assert.That(output[i].Position.y, Is.LessThan(5f));
            output.Dispose();
        }

        static NativeSpline Line(bool closed)
        {
            var points = closed
                ? new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(10f, 0f, 0f)), new ControlPoint(new float3(10f, 0f, 10f)), new ControlPoint(new float3(0f, 0f, 10f)) }
                : new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(10f, 0f, 0f)) };
            return TestSplines.Create(points, SplineType.Linear, closed);
        }

        [Test]
        public void CatenaryApplyIsOneUndoStep()
        {
            var spline = CreateSpline("Cable", 3);
            var preview = new ShapePreview();
            try
            {
                Undo.ClearAll();
                var points = PointEdit.Read(spline, SplineSpace.World);
                CatenaryBuilder.Build(points, false, spline.Type, System.ReadOnlySpan<int>.Empty, new CatenarySettings { PointsPerSpan = 2 }, preview.Buffer);
                preview.Show(spline.Type, false, SplineSpace.World, float4x4.identity);
                preview.Apply(spline, "Catenary");
                Assert.That(spline.PointCount, Is.EqualTo(7));
                Assert.That(spline.GetPoint(1).Position.y, Is.LessThan(0f));
                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                Undo.PerformUndo();
                Assert.That(spline.PointCount, Is.EqualTo(3));
                Assert.That(spline.GetPoint(1).Position, Is.EqualTo(new float3(2f, 0f, 0f)));
            }
            finally
            {
                preview.Dispose();
            }
        }

        [Test]
        public void SpawnPosesForCountAndSpacing()
        {
            var line = Line(false);
            var square = Line(true);
            var poses = new List<SpawnPose>();
            try
            {
                var settings = new SpawnSettings { Count = 3, PositionMin = new Vector3(0f, 1f, 0f), PositionMax = new Vector3(0f, 1f, 0f) };
                SpawnLayout.Compute(line, settings, 2, poses);
                Assert.That(poses.Count, Is.EqualTo(3));
                for (var i = 0; i < 3; i++)
                {
                    Assert.That(math.distance(poses[i].Position, new float3(5f * i, 1f, 0f)), Is.LessThan(1e-4f));
                    Assert.That(poses[i].Prefab, Is.EqualTo(i % 2));
                    Assert.That(math.distance(math.mul(poses[i].Rotation, new float3(0f, 0f, 1f)), new float3(1f, 0f, 0f)), Is.LessThan(1e-4f));
                    Assert.That(poses[i].Scale, Is.EqualTo(new float3(1f)));
                }
                settings.Distribution = SpawnDistribution.Spacing;
                settings.Spacing = 4f;
                SpawnLayout.Compute(line, settings, 1, poses);
                Assert.That(poses.Count, Is.EqualTo(3));
                Assert.That(poses[2].Position.x, Is.EqualTo(8f).Within(1e-4f));
                SpawnLayout.Compute(square, settings, 1, poses);
                Assert.That(poses.Count, Is.EqualTo(10));
                Assert.That(math.distance(poses[9].Position, new float3(0f, 1f, 4f)), Is.LessThan(1e-3f));
                settings.Distribution = SpawnDistribution.Count;
                settings.Count = 4;
                SpawnLayout.Compute(square, settings, 1, poses);
                Assert.That(math.distance(poses[3].Position, new float3(0f, 1f, 10f)), Is.LessThan(1e-3f));
            }
            finally
            {
                line.Dispose();
                square.Dispose();
            }
        }

        [Test]
        public void SpawnRandomisationIsSeededAndBounded()
        {
            var line = Line(false);
            var first = new List<SpawnPose>();
            var second = new List<SpawnPose>();
            try
            {
                var settings = new SpawnSettings
                {
                    Count = 20,
                    Order = SpawnOrder.Random,
                    Seed = 42,
                    Alignment = SpawnAlignment.Upright,
                    PositionMin = new Vector3(-1f, 0f, 0f),
                    PositionMax = new Vector3(1f, 0f, 0f),
                    RotationMin = new Vector3(0f, -30f, 0f),
                    RotationMax = new Vector3(0f, 30f, 0f),
                    ScaleMin = new Vector3(0.5f, 0.5f, 0.5f),
                    ScaleMax = new Vector3(2f, 2f, 2f)
                };
                SpawnLayout.Compute(line, settings, 3, first);
                SpawnLayout.Compute(line, settings, 3, second);
                var used = new bool[3];
                for (var i = 0; i < first.Count; i++)
                {
                    Assert.That(first[i].Position, Is.EqualTo(second[i].Position));
                    Assert.That(first[i].Prefab, Is.EqualTo(second[i].Prefab));
                    used[first[i].Prefab] = true;
                    Assert.That(first[i].Scale.x, Is.InRange(0.5f, 2f));
                    Assert.That(first[i].Scale.x, Is.EqualTo(first[i].Scale.y));
                    Assert.That(math.abs(first[i].Position.z), Is.LessThanOrEqualTo(1f + 1e-4f));
                    Assert.That(first[i].Position.y, Is.EqualTo(0f).Within(1e-4f));
                    var up = math.mul(first[i].Rotation, new float3(0f, 1f, 0f));
                    Assert.That(up.y, Is.EqualTo(1f).Within(1e-4f));
                }
                Assert.That(used[0] && used[1] && used[2], Is.True);
                settings.Seed = 43;
                SpawnLayout.Compute(line, settings, 3, second);
                Assert.That(first[0].Position.Equals(second[0].Position) && first[1].Position.Equals(second[1].Position), Is.False);
            }
            finally
            {
                line.Dispose();
            }
        }

        [Test]
        public void SpawnerInstantiatesPrefabsAndRespawnReplacesBatch()
        {
            Assert.That(PresetLibrary.EnsureFolder(PrefabFolder), Is.True);
            var source = new GameObject("Probe");
            var prefab = PrefabUtility.SaveAsPrefabAsset(source, PrefabFolder + "/Probe.prefab");
            Object.DestroyImmediate(source);
            var spline = CreateSpline("Spawn Spline", 3);
            var parent = new GameObject("Spawn Parent");
            _objects.Add(parent);
            var batch = new List<GameObject>();
            Undo.ClearAll();
            ObjectSpawner.Spawn(spline, new[] { prefab }, parent.transform, new SpawnSettings { Count = 3 }, batch);
            Assert.That(batch.Count, Is.EqualTo(3));
            var undone = new List<GameObject>(batch);
            Undo.PerformUndo();
            for (var i = 0; i < undone.Count; i++) Assert.That(undone[i] == null, Is.True);
            ObjectSpawner.Spawn(spline, new[] { prefab }, parent.transform, new SpawnSettings { Count = 3 }, batch);
            Assert.That(batch.Count, Is.EqualTo(3));
            var first = batch[0];
            for (var i = 0; i < batch.Count; i++)
            {
                Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(batch[i]), Is.EqualTo(prefab));
                Assert.That(batch[i].transform.parent, Is.EqualTo(parent.transform));
            }
            Assert.That(batch[2].transform.position.x, Is.EqualTo(4f).Within(1e-4f));
            ObjectSpawner.Spawn(spline, new[] { prefab }, null, new SpawnSettings { Count = 2 }, batch);
            Assert.That(batch.Count, Is.EqualTo(2));
            Assert.That(first == null, Is.True);
            Assert.That(parent.transform.childCount, Is.EqualTo(0));
            for (var i = 0; i < batch.Count; i++) _objects.Add(batch[i]);
        }

        [Test]
        public void UpdateAllRebuildsDirtyContainersAndUsers()
        {
            var spline = CreateSpline("Dirty Spline", 3);
            var user = spline.gameObject.AddComponent<SplineAnchor>();
            user.Spline = spline;
            spline.UpdateMode = UpdateMode.None;
            spline.SetPointPosition(1, new float3(2f, 5f, 0f));
            user.Rebuild();
            Assert.That(spline.IsDirty, Is.True);
            Assert.That(user.IsDirty, Is.True);
            var rebuilt = SceneSplines.Rebuild(new List<SplineContainer> { spline }, new List<SplineConsumer> { user });
            Assert.That(rebuilt, Is.EqualTo(2));
            Assert.That(spline.IsDirty, Is.False);
            Assert.That(user.IsDirty, Is.False);
            spline.SetPointPosition(1, new float3(2f, 6f, 0f));
            Assert.That(spline.IsDirty, Is.True);
            SceneSplines.UpdateAll();
            Assert.That(spline.IsDirty, Is.False);
            Assert.That(spline.Native.EvaluateAtPoint(1).Position.y, Is.EqualTo(6f).Within(1e-4f));
        }

        [Test]
        public void ExplorerRowsAndFilter()
        {
            var a = CreateSpline("Road A", 3);
            var b = CreateSpline("river", 4);
            var c = CreateSpline("Side ROAD", 2);
            c.Type = SplineType.Linear;
            var user = b.gameObject.AddComponent<SplineAnchor>();
            user.Spline = b;
            var containers = new List<SplineContainer> { a, b, c, null };
            var rows = new List<ExplorerRow>();
            SplineExplorer.Build(containers, null, rows);
            Assert.That(rows.Count, Is.EqualTo(3));
            Assert.That(rows[1].Name, Is.EqualTo("river"));
            Assert.That(rows[1].Points, Is.EqualTo(4));
            Assert.That(rows[1].Users, Is.EqualTo(1));
            Assert.That(rows[1].Length, Is.EqualTo(6f).Within(1e-3f));
            Assert.That(rows[2].Type, Is.EqualTo(SplineType.Linear));
            SplineExplorer.Build(containers, "road", rows);
            Assert.That(rows.Count, Is.EqualTo(2));
            Assert.That(rows[0].Container, Is.EqualTo(a));
            Assert.That(rows[1].Container, Is.EqualTo(c));
            var scene = new List<SplineContainer>();
            SceneSplines.Collect(scene);
            Assert.That(scene.Contains(a) && scene.Contains(b) && scene.Contains(c), Is.True);
            SplineExplorer.SetAlwaysDraw(containers, true);
            Assert.That(a.AlwaysDraw && b.AlwaysDraw && c.AlwaysDraw, Is.True);
            SplineExplorer.SetAlwaysDraw(containers, false);
            Assert.That(a.AlwaysDraw || b.AlwaysDraw || c.AlwaysDraw, Is.False);
        }

        [Test]
        public void ImporterCreatesOneParentInOneUndoStep()
        {
            var splines = new List<ImportedSpline>();
            SvgImport.Read("<svg><path id=\"one\" d=\"M0 0 L1 0\"/><path d=\"M0 1 L1 1 L1 2 Z\"/></svg>", 2f, SplineOps.Axis.Z, splines);
            Undo.ClearAll();
            var root = SplineImporter.Create("drawing", splines, true);
            _objects.Add(root);
            Assert.That(root.name, Is.EqualTo("drawing"));
            Assert.That(root.transform.childCount, Is.EqualTo(2));
            var second = root.transform.GetChild(1).GetComponent<SplineContainer>();
            Assert.That(second.Closed, Is.True);
            Assert.That(second.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(second.AlwaysDraw, Is.True);
            Assert.That(second.GetPoint(2).Position.y, Is.EqualTo(-4f).Within(1e-5f));
            Undo.PerformUndo();
            Assert.That(root == null, Is.True);
        }
    }
}
