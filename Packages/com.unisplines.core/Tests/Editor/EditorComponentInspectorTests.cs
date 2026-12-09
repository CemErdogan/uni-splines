using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class EditorComponentInspectorTests
    {
        static readonly string[] UserFields =
        {
            "m_Script", "_spline", "_clip", "_updateMethod", "_autoRebuild", "_buildOnAwake", "_buildOnEnable",
            "_offsetModifier", "_rotationModifier", "_colorModifier", "_sizeModifier"
        };

        readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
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

        Component Add(Type type, string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject.AddComponent(type);
        }

        static void AssertPaths(SerializedObject serialized, string[] paths)
        {
            for (var i = 0; i < paths.Length; i++) Assert.That(serialized.FindProperty(paths[i]), Is.Not.Null, serialized.targetObject.GetType().Name + "." + paths[i]);
        }

        static void AssertRelative(SerializedProperty element, string[] paths)
        {
            for (var i = 0; i < paths.Length; i++) Assert.That(element.FindPropertyRelative(paths[i]), Is.Not.Null, element.propertyPath + "." + paths[i]);
        }

        static void AssertCovered(Object component, string[] baseFields, params string[][] tables)
        {
            var covered = new HashSet<string>(baseFields);
            for (var t = 0; t < tables.Length; t++)
            {
                for (var i = 0; i < tables[t].Length; i++) covered.Add(tables[t][i]);
            }
            var serialized = new SerializedObject(component);
            var property = serialized.GetIterator();
            var enter = true;
            var guard = 0;
            while (property.NextVisible(enter) && guard++ < 512)
            {
                enter = false;
                Assert.That(covered.Contains(property.name), Is.True, component.GetType().Name + " field " + property.name + " is not drawn by its inspector");
            }
        }

        void AssertEditor(Type componentType, Type editorType)
        {
            var first = Add(componentType, componentType.Name);
            var single = UnityEditor.Editor.CreateEditor(first);
            Assert.That(single, Is.Not.Null);
            Assert.That(single.GetType(), Is.EqualTo(editorType));
            Object.DestroyImmediate(single);
            var second = Add(componentType, componentType.Name + " 2");
            var multi = UnityEditor.Editor.CreateEditor(new Object[] { first, second });
            Assert.That(multi.GetType(), Is.EqualTo(editorType));
            Object.DestroyImmediate(multi);
        }

        [Test]
        public void EditorsCreateForSingleAndMultipleTargets()
        {
            AssertEditor(typeof(SplineMover), typeof(SplineMoverEditor));
            AssertEditor(typeof(SplineSnapper), typeof(SplineSnapperEditor));
            AssertEditor(typeof(SplineAnchor), typeof(SplineAnchorEditor));
            AssertEditor(typeof(SplineObjects), typeof(SplineObjectsEditor));
            AssertEditor(typeof(SplineInstances), typeof(SplineInstancesEditor));
            AssertEditor(typeof(SplineParticles), typeof(SplineParticlesEditor));
            AssertEditor(typeof(SplineLength), typeof(SplineLengthEditor));
            AssertEditor(typeof(SplineBlend), typeof(SplineBlendEditor));
            AssertEditor(typeof(SplineBender), typeof(SplineBenderEditor));
            AssertEditor(typeof(SplinePolygonCollider2D), typeof(SplinePolygonCollider2DEditor));
            AssertEditor(typeof(SplineEdgeCollider2D), typeof(SplineEdgeCollider2DEditor));
            AssertEditor(typeof(SplineBoxColliders), typeof(SplineBoxCollidersEditor));
            AssertEditor(typeof(SplineCapsuleColliders), typeof(SplineCapsuleCollidersEditor));
        }

        [Test]
        public void FollowerEditorFieldsExist()
        {
            var follower = Add<SplineMover>("Follower");
            var serialized = new SerializedObject(follower);
            AssertPaths(serialized, SplineTrackerEditor.TrackerFields);
            AssertPaths(serialized, SplineMoverEditor.Fields);
            var keys = serialized.FindProperty(SplineMoverEditor.SpeedKeysField);
            keys.arraySize = 1;
            var key = keys.GetArrayElementAtIndex(0);
            AssertRelative(key, SplineMoverEditor.SpeedKeyFields);
            AssertRelative(key.FindPropertyRelative(nameof(SpeedKey.Region)), new[] { nameof(ModifierRegion.Start), nameof(ModifierRegion.End), nameof(ModifierRegion.CenterStart), nameof(ModifierRegion.CenterEnd), nameof(ModifierRegion.Blend) });
            AssertRelative(serialized.FindProperty(SplineTrackerEditor.ApplyPositionField), new[] { "x", "y", "z" });
            AssertRelative(serialized.FindProperty(SplineTrackerEditor.ApplyRotationField), new[] { "x", "y", "z" });
            AssertRelative(serialized.FindProperty(SplineTrackerEditor.ApplyScaleField), new[] { "x", "y", "z" });
            Assert.That(serialized.FindProperty(SplineMoverEditor.StartPositionField).propertyType, Is.EqualTo(SerializedPropertyType.Float));
            AssertCovered(follower, UserFields, SplineTrackerEditor.TrackerFields, SplineMoverEditor.Fields);
        }

        [Test]
        public void ProjectorAndPositionerEditorFieldsExist()
        {
            var projector = Add<SplineSnapper>("Projector");
            AssertPaths(new SerializedObject(projector), SplineTrackerEditor.TrackerFields);
            AssertPaths(new SerializedObject(projector), SplineSnapperEditor.Fields);
            AssertCovered(projector, UserFields, SplineTrackerEditor.TrackerFields, SplineSnapperEditor.Fields);
            var positioner = Add<SplineAnchor>("Positioner");
            AssertPaths(new SerializedObject(positioner), SplineTrackerEditor.TrackerFields);
            AssertPaths(new SerializedObject(positioner), SplineAnchorEditor.Fields);
            AssertCovered(positioner, UserFields, SplineTrackerEditor.TrackerFields, SplineAnchorEditor.Fields);
        }

        [Test]
        public void PlacementEditorFieldsExist()
        {
            var objects = Add<SplineObjects>("Objects");
            AssertPaths(new SerializedObject(objects), SplinePlacementEditor.PlacementFields);
            AssertPaths(new SerializedObject(objects), SplineObjectsEditor.Fields);
            AssertCovered(objects, UserFields, SplinePlacementEditor.PlacementFields, SplineObjectsEditor.Fields);
            var instances = Add<SplineInstances>("Instances");
            AssertPaths(new SerializedObject(instances), SplinePlacementEditor.PlacementFields);
            AssertPaths(new SerializedObject(instances), SplineInstancesEditor.Fields);
            AssertCovered(instances, UserFields, SplinePlacementEditor.PlacementFields, SplineInstancesEditor.Fields);
        }

        [Test]
        public void ParticlesAndLengthEditorFieldsExist()
        {
            var particles = Add<SplineParticles>("Particles");
            AssertPaths(new SerializedObject(particles), SplineParticlesEditor.Fields);
            AssertCovered(particles, UserFields, SplineParticlesEditor.Fields);
            var length = Add<SplineLength>("Length");
            var serialized = new SerializedObject(length);
            AssertPaths(serialized, SplineLengthEditor.Fields);
            var events = serialized.FindProperty(SplineLengthEditor.EventsField);
            events.arraySize = 1;
            AssertRelative(events.GetArrayElementAtIndex(0), SplineLengthEditor.EventFields);
            AssertCovered(length, UserFields, SplineLengthEditor.Fields);
        }

        [Test]
        public void MorphEditorFieldsExist()
        {
            var morph = Add<SplineBlend>("Morph");
            var serialized = new SerializedObject(morph);
            AssertPaths(serialized, SplineBlendEditor.Fields);
            var channels = serialized.FindProperty(SplineBlendEditor.ChannelsField);
            channels.arraySize = 1;
            AssertRelative(channels.GetArrayElementAtIndex(0), SplineBlendEditor.ChannelFields);
            AssertCovered(morph, new[] { "m_Script" }, SplineBlendEditor.Fields);
        }

        [Test]
        public void BenderEditorFieldsExist()
        {
            var bender = Add<SplineBender>("Bender");
            var child = new GameObject("Child");
            child.transform.SetParent(bender.transform, false);
            bender.RefreshObjects();
            var serialized = new SerializedObject(bender);
            AssertPaths(serialized, SplineBenderEditor.Fields);
            var records = serialized.FindProperty(SplineBenderEditor.RecordsField);
            Assert.That(records.arraySize, Is.GreaterThan(0));
            AssertRelative(records.GetArrayElementAtIndex(0), SplineBenderEditor.RecordFields);
            AssertCovered(bender, UserFields, SplineBenderEditor.Fields);
        }

        [Test]
        public void HiddenMeshGeneratorFieldsExist()
        {
            AssertPaths(new SerializedObject(Add<SplineSurface>("Surface")), new List<string>(SplineMeshGeneratorEditor.SurfaceHidden).ToArray());
            AssertPaths(new SerializedObject(Add<SplineLoft>("Loft")), new List<string>(SplineMeshGeneratorEditor.LoftHidden).ToArray());
            AssertPaths(new SerializedObject(Add<SplineWaveform>("Waveform")), new List<string>(SplineMeshGeneratorEditor.WaveformHidden).ToArray());
            AssertPaths(new SerializedObject(Add<SplineLine>("Line")), new List<string>(SplineMeshGeneratorEditor.LineHidden).ToArray());
        }

        [Test]
        public void ColliderEditorFieldsExist()
        {
            var polygon = Add<SplinePolygonCollider2D>("Polygon");
            AssertPaths(new SerializedObject(polygon), SplinePolygonCollider2DEditor.Fields);
            AssertCovered(polygon, UserFields, SplinePolygonCollider2DEditor.Fields);
            var edge = Add<SplineEdgeCollider2D>("Edge");
            AssertPaths(new SerializedObject(edge), SplineEdgeCollider2DEditor.Fields);
            AssertCovered(edge, UserFields, SplineEdgeCollider2DEditor.Fields);
            var boxes = Add<SplineBoxColliders>("Boxes");
            AssertPaths(new SerializedObject(boxes), SplineColliderChainEditor.ChainFields);
            AssertPaths(new SerializedObject(boxes), SplineBoxCollidersEditor.Fields);
            AssertCovered(boxes, UserFields, SplineColliderChainEditor.ChainFields, SplineBoxCollidersEditor.Fields);
            var capsules = Add<SplineCapsuleColliders>("Capsules");
            AssertPaths(new SerializedObject(capsules), SplineColliderChainEditor.ChainFields);
            AssertPaths(new SerializedObject(capsules), SplineCapsuleCollidersEditor.Fields);
            AssertCovered(capsules, UserFields, SplineColliderChainEditor.ChainFields, SplineCapsuleCollidersEditor.Fields);
        }

        [Test]
        public void TextEditorFieldsExistWhenTextMeshProIsPresent()
        {
            var textType = FindType("UniSplines.TextMeshPro", "UniSplines.SplineText");
            var editorType = FindType("UniSplines.TextMeshPro.Editor", "UniSplines.Editor.SplineTextEditor");
            if (textType == null || editorType == null) Assert.Ignore("TextMeshPro is not installed.");
            var text = Add(textType, "Text");
            var fields = (string[])editorType.GetField("Fields", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            AssertPaths(new SerializedObject(text), fields);
            AssertCovered(text, UserFields, fields);
            var editor = UnityEditor.Editor.CreateEditor(text);
            Assert.That(editor.GetType(), Is.EqualTo(editorType));
            Object.DestroyImmediate(editor);
        }

        static Type FindType(string assembly, string name)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var i = 0; i < assemblies.Length; i++)
            {
                if (assemblies[i].GetName().Name == assembly) return assemblies[i].GetType(name);
            }
            return null;
        }

        [Test]
        public void FollowerStartFieldWritesThroughSerializedObject()
        {
            var spline = Add<SplineContainer>("Spline");
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(4f, 0f, 0f)) });
            var follower = Add<SplineMover>("Follower");
            follower.Spline = spline;
            var serialized = new SerializedObject(follower);
            serialized.FindProperty(SplineMoverEditor.StartPositionField).doubleValue = 0.25;
            serialized.FindProperty(SplineTrackerEditor.MarkerGroupField).intValue = MarkerGroupPopup.ToGroup(0, 0, 3);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(follower.StartPosition, Is.EqualTo(0.25));
            Assert.That(follower.MarkerGroup, Is.EqualTo(-1));
        }
    }
}
