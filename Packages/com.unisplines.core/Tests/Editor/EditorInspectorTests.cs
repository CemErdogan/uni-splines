using System;
using System.Collections.Generic;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class EditorInspectorTests
    {
        const string TestFolder = "Assets/UniSplinesEditorTestPresets";
        const string TestPrefix = "UniSplines.Tests.";

        readonly List<Object> _objects = new List<Object>();
        string _savedPrefix;

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(TestFolder);
            _savedPrefix = SplinePreferences.KeyPrefix;
            SplinePreferences.KeyPrefix = TestPrefix;
            SplinePreferences.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
            SplinePreferences.ResetToDefaults();
            SplinePreferences.KeyPrefix = _savedPrefix;
            SplinePreferences.Reload();
            AssetDatabase.DeleteAsset(TestFolder);
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        void AssertEditorLifecycle(Object component, Type expected)
        {
            var editor = UnityEditor.Editor.CreateEditor(component);
            Assert.That(editor, Is.Not.Null);
            Assert.That(expected.IsInstanceOfType(editor), Is.True, editor.GetType().FullName);
            Object.DestroyImmediate(editor);
        }

        [Test]
        public void CustomEditorsCreateAndDestroyCleanly()
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)) });
            AssertEditorLifecycle(spline, typeof(SplineContainerEditor));
            AssertEditorLifecycle(Create("Node").AddComponent<SplineNode>(), typeof(SplineNodeEditor));
            var multi = UnityEditor.Editor.CreateEditor(new Object[] { spline, Create("Second").AddComponent<SplineContainer>() });
            Assert.That(multi, Is.InstanceOf<SplineContainerEditor>());
            Object.DestroyImmediate(multi);
        }

        [Test]
        public void DeleteCommandPassesThroughWithoutSelectedPoints()
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)) });
            var editor = UnityEditor.Editor.CreateEditor(spline);
            var handle = typeof(SplineContainerEditor).GetMethod("HandleCommands", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var selection = new PointSelection();
            var empty = new Event { type = EventType.ValidateCommand, commandName = "SoftDelete" };
            handle.Invoke(editor, new object[] { spline, selection, empty });
            Assert.That(empty.type, Is.EqualTo(EventType.ValidateCommand));
            selection.Set(1);
            var selected = new Event { type = EventType.ValidateCommand, commandName = "SoftDelete" };
            handle.Invoke(editor, new object[] { spline, selection, selected });
            Assert.That(selected.type, Is.EqualTo(EventType.Used));
            Object.DestroyImmediate(editor);
        }

        [Test]
        public void SplineConsumerSubclassesUseBaseInspector()
        {
            var types = new List<Type>();
            foreach (var type in TypeCache.GetTypesDerivedFrom<SplineConsumer>())
            {
                if (!type.IsAbstract && !type.IsGenericType && type.Assembly == typeof(SplineConsumer).Assembly) types.Add(type);
            }
            if (types.Count == 0) Assert.Ignore("No concrete SplineConsumer in the runtime assembly yet.");
            types.Sort((a, b) => string.CompareOrdinal(a.FullName, b.FullName));
            for (var i = 0; i < types.Count; i++)
            {
                var user = (SplineConsumer)Create(types[i].Name).AddComponent(types[i]);
                if (user == null) continue;
                AssertEditorLifecycle(user, typeof(SplineConsumerEditor));
            }
        }

        [Test]
        public void PreferencesDefaultsRoundTrip()
        {
            Assert.That(SplinePreferences.Type, Is.EqualTo(SplinePreferences.DefaultType));
            Assert.That(SplinePreferences.SampleRate, Is.EqualTo(SplinePreferences.DefaultSampleRate));
            Assert.That(SplinePreferences.HandleSize, Is.EqualTo(SplinePreferences.DefaultHandleSize));
            Assert.That(SplinePreferences.SelectionColor, Is.EqualTo(SplinePreferences.DefaultSelectionColor));
            Assert.That(SplinePreferences.StartInCreateMode, Is.EqualTo(SplinePreferences.DefaultStartInCreateMode));
            SplinePreferences.Type = SplineType.Bezier;
            SplinePreferences.Space = SplineSpace.World;
            SplinePreferences.SampleRate = 24;
            SplinePreferences.SplineColor = new Color(0.2f, 0.4f, 0.6f, 1f);
            SplinePreferences.PointSize = 2.5f;
            SplinePreferences.AlwaysDraw = true;
            SplinePreferences.StartInCreateMode = true;
            SplinePreferences.Reload();
            Assert.That(SplinePreferences.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(SplinePreferences.Space, Is.EqualTo(SplineSpace.World));
            Assert.That(SplinePreferences.SampleRate, Is.EqualTo(24));
            Assert.That(SplinePreferences.SplineColor.b, Is.EqualTo(0.6f).Within(0.01f));
            Assert.That(SplinePreferences.PointSize, Is.EqualTo(2.5f));
            Assert.That(SplinePreferences.AlwaysDraw, Is.True);
            Assert.That(SplinePreferences.StartInCreateMode, Is.True);
            var spline = Create("Spline").AddComponent<SplineContainer>();
            SplinePreferences.ApplyDefaults(spline);
            Assert.That(spline.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(spline.Space, Is.EqualTo(SplineSpace.World));
            Assert.That(spline.SampleRate, Is.EqualTo(24));
            Assert.That(spline.AlwaysDraw, Is.True);
            Assert.That(SplinePreferences.NewPoint(Vector3.one, Vector3.up).Size, Is.EqualTo(2.5f));
            SplinePreferences.ResetToDefaults();
            Assert.That(SplinePreferences.Type, Is.EqualTo(SplinePreferences.DefaultType));
            Assert.That(SplinePreferences.SampleRate, Is.EqualTo(SplinePreferences.DefaultSampleRate));
            Assert.That(EditorPrefs.HasKey(TestPrefix + "SampleRate"), Is.False);
        }

        [Test]
        public void PresetSaveLoadRoundTrip()
        {
            var source = Create("Source").AddComponent<SplineContainer>();
            source.transform.position = new Vector3(3f, 0f, 0f);
            source.Type = SplineType.Bezier;
            var points = new ControlPoint[4];
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = new ControlPoint(new float3(i, i * 0.5f, 0f));
                points[i].TangentOut = new float3(0.3f, 0f, 0f);
                points[i].TangentIn = -points[i].TangentOut;
                points[i].Size = 1f + i;
            }
            source.SetPoints(points, SplineSpace.Local);
            source.Close();
            var preset = PresetLibrary.Save(source, TestFolder, "Test Preset");
            Assert.That(preset, Is.Not.Null);
            var path = AssetDatabase.GetAssetPath(preset);
            Assert.That(path, Does.StartWith(TestFolder));
            var found = new List<SplinePreset>();
            PresetLibrary.Find(TestFolder, found);
            Assert.That(found.Count, Is.EqualTo(1));
            var loaded = AssetDatabase.LoadAssetAtPath<SplinePreset>(path);
            Assert.That(loaded.Points.Length, Is.EqualTo(4));
            Assert.That(loaded.Type, Is.EqualTo(SplineType.Bezier));
            Assert.That(loaded.Closed, Is.True);
            var target = Create("Target").AddComponent<SplineContainer>();
            target.transform.position = new Vector3(-5f, 2f, 1f);
            PresetLibrary.Apply(loaded, target);
            Assert.That(target.PointCount, Is.EqualTo(4));
            Assert.That(target.Closed, Is.True);
            Assert.That(target.Type, Is.EqualTo(SplineType.Bezier));
            for (var i = 0; i < 4; i++)
            {
                var expected = target.transform.TransformPoint(points[i].Position);
                Assert.That(math.distance(target.GetPoint(i).Position, expected), Is.LessThan(1e-4f));
                Assert.That(target.GetPoint(i, SplineSpace.Local).Size, Is.EqualTo(points[i].Size).Within(1e-5f));
            }
            PresetLibrary.Delete(loaded);
            PresetLibrary.Find(TestFolder, found);
            Assert.That(found.Count, Is.EqualTo(0));
        }
    }
}
