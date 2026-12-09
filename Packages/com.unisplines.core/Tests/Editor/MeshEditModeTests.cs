using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Tests
{
    public class MeshEditModeTests
    {
        readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        T Add<T>(string name) where T : Component
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject.AddComponent<T>();
        }

        SplineContainer Spline(float z = 0f)
        {
            var spline = Add<SplineContainer>("Spline");
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, z)), new ControlPoint(new float3(3f, 1f, z)), new ControlPoint(new float3(6f, 0f, z + 1f)) }, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        static void EditorStep()
        {
            SplineSystem.Step(UpdateMode.All);
        }

        [Test]
        public void EditModeRebuildsWhenTheGeneratorMoves()
        {
            var tube = Add<SplineTube>("Tube");
            tube.Spline = Spline();
            tube.RebuildImmediate();
            EditorStep();
            var builds = tube.GenerateCount;
            EditorStep();
            Assert.That(tube.GenerateCount, Is.EqualTo(builds));
            tube.transform.position = new Vector3(0f, 10f, 0f);
            EditorStep();
            Assert.That(tube.GenerateCount, Is.EqualTo(builds + 1));
            Assert.That(tube.Mesh.bounds.center.y, Is.LessThan(-5f));
        }

        [Test]
        public void EditModeRebuildsWhenARailOrPathChanges()
        {
            var loft = Add<SplineLoft>("Loft");
            loft.Spline = Spline();
            var rail = Spline(3f);
            loft.AddRail(rail);
            loft.RebuildImmediate();
            var surface = Add<SplineSurface>("Surface");
            surface.Spline = Spline();
            var path = Spline(5f);
            surface.ExtrudePath = path;
            surface.RebuildImmediate();
            EditorStep();
            var loftBuilds = loft.GenerateCount;
            var surfaceBuilds = surface.GenerateCount;
            EditorStep();
            Assert.That(loft.GenerateCount, Is.EqualTo(loftBuilds));
            Assert.That(surface.GenerateCount, Is.EqualTo(surfaceBuilds));
            rail.SetPointPosition(1, new float3(3f, 4f, 3f), SplineSpace.Local);
            path.SetPointPosition(2, new float3(6f, -2f, 6f), SplineSpace.Local);
            EditorStep();
            Assert.That(loft.GenerateCount, Is.EqualTo(loftBuilds + 1));
            Assert.That(surface.GenerateCount, Is.EqualTo(surfaceBuilds + 1));
        }

        [Test]
        public void TubeSidesAreCappedFromTheSetterAndTheInspector()
        {
            var tube = Add<SplineTube>("Tube");
            tube.Sides = int.MaxValue;
            Assert.That(tube.Sides, Is.EqualTo(4096));
            tube.Sides = 12;
            var serialized = new SerializedObject(tube);
            serialized.FindProperty("_sides").intValue = 1000000;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(tube.Sides, Is.EqualTo(4096));
        }

        [Test]
        public void GeneratorsWithoutASplineDoNotRebuildEveryTick()
        {
            var loft = Add<SplineLoft>("Loft");
            loft.AddRail(Spline());
            var surface = Add<SplineSurface>("Surface");
            surface.ExtrudePath = Spline();
            var extrude = Add<SplineExtrude>("Extrude");
            var empty = new Mesh();
            _objects.Add(empty);
            extrude.AddChannel().AddMesh(empty);
            var generators = new SplineMeshGenerator[] { loft, surface, extrude };
            EditorStep();
            var builds = new int[3];
            for (var i = 0; i < 3; i++) builds[i] = generators[i].GenerateCount;
            for (var frame = 0; frame < 5; frame++) EditorStep();
            for (var i = 0; i < 3; i++) Assert.That(generators[i].GenerateCount, Is.EqualTo(builds[i]), generators[i].GetType().Name);
        }
    }
}
