using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Mathematics;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class EditorInspectorDefaultsTests
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            SetSelection(null, -1);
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

        T EditorFor<T>(Object component) where T : UnityEditor.Editor
        {
            var editor = UnityEditor.Editor.CreateEditor(component);
            _objects.Add(editor);
            return (T)editor;
        }

        static void AddElement(ReorderableList list)
        {
            if (list.onAddCallback != null) list.onAddCallback(list);
            else list.serializedProperty.arraySize++;
        }

        static void SetSelection(SplineConsumer user, int key)
        {
            typeof(SplineConsumerEditor).GetField("_selectedUser", Any).SetValue(null, user);
            typeof(SplineConsumerEditor).GetField("_selectedKey", Any).SetValue(null, key);
        }

        static int SelectedKey()
        {
            return (int)typeof(SplineConsumerEditor).GetField("_selectedKey", Any).GetValue(null);
        }

        static void AssertDefaultRegion(in ModifierRegion region)
        {
            Assert.That(region.Start, Is.EqualTo(0.0));
            Assert.That(region.End, Is.EqualTo(1.0));
            Assert.That(region.CenterStart, Is.EqualTo(0.25f));
            Assert.That(region.CenterEnd, Is.EqualTo(0.75f));
            Assert.That(region.Blend, Is.EqualTo(1f));
        }

        static void SetClip(SplineConsumer user, double from, double to)
        {
            var serialized = new SerializedObject(user);
            serialized.FindProperty("_clip.From").doubleValue = from;
            serialized.FindProperty("_clip.To").doubleValue = to;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void MultiObjectClipEditWritesOnlyTheChangedEnd()
        {
            var a = Add<SplineLength>("A");
            var b = Add<SplineLength>("B");
            SetClip(a, 0.0, 0.5);
            SetClip(b, 0.2, 1.0);
            var serialized = new SerializedObject(new Object[] { a, b });
            var from = serialized.FindProperty("_clip.From");
            var to = serialized.FindProperty("_clip.To");
            var shownStart = (float)from.doubleValue;
            var shownEnd = (float)to.doubleValue;
            SplineConsumerEditor.WriteClip(from, to, shownStart, shownEnd, 0.1f, shownEnd);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(a.ClipFrom, Is.EqualTo(0.1).Within(1e-6));
            Assert.That(b.ClipFrom, Is.EqualTo(0.1).Within(1e-6));
            Assert.That(a.ClipTo, Is.EqualTo(0.5));
            Assert.That(b.ClipTo, Is.EqualTo(1.0));
            serialized.Update();
            shownStart = (float)from.doubleValue;
            SplineConsumerEditor.WriteClip(from, to, shownStart, (float)to.doubleValue, shownStart, 0.8f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(a.ClipTo, Is.EqualTo(0.8).Within(1e-6));
            Assert.That(b.ClipTo, Is.EqualTo(0.8).Within(1e-6));
            Assert.That(a.ClipFrom, Is.EqualTo(0.1).Within(1e-6));
            Assert.That(b.ClipFrom, Is.EqualTo(0.1).Within(1e-6));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MultiObjectClipEditKeepsEveryTargetOrdered(bool changeEnd)
        {
            var spline = Add<SplineContainer>("Spline");
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(4f, 0f, 0f)) });
            var a = Add<SplineLength>("A");
            var b = Add<SplineLength>("B");
            a.Spline = spline;
            b.Spline = spline;
            if (changeEnd)
            {
                SetClip(a, 0.1, 0.9);
                SetClip(b, 0.6, 0.9);
            }
            else
            {
                SetClip(a, 0.1, 0.9);
                SetClip(b, 0.1, 0.4);
            }
            var serialized = new SerializedObject(new Object[] { a, b });
            var from = serialized.FindProperty("_clip.From");
            var to = serialized.FindProperty("_clip.To");
            var shownStart = (float)from.doubleValue;
            var shownEnd = (float)to.doubleValue;
            if (changeEnd) SplineConsumerEditor.WriteClip(from, to, shownStart, shownEnd, shownStart, 0.5f);
            else SplineConsumerEditor.WriteClip(from, to, shownStart, shownEnd, 0.5f, shownEnd);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(b.ClipFrom, Is.LessThanOrEqualTo(b.ClipTo));
            Assert.That(a.ClipFrom, Is.LessThanOrEqualTo(a.ClipTo));
            if (changeEnd)
            {
                Assert.That(a.ClipFrom, Is.EqualTo(0.1).Within(1e-6));
                Assert.That(a.ClipTo, Is.EqualTo(0.5).Within(1e-6));
                Assert.That(b.ClipTo, Is.EqualTo(0.5).Within(1e-6));
            }
            else
            {
                Assert.That(a.ClipTo, Is.EqualTo(0.9).Within(1e-6));
                Assert.That(a.ClipFrom, Is.EqualTo(0.5).Within(1e-6));
                Assert.That(b.ClipFrom, Is.EqualTo(0.5).Within(1e-6));
            }
        }

        [Test]
        public void NewSpeedKeysLeaveTheSpeedUnchanged()
        {
            var follower = Add<SplineMover>("Follower");
            var editor = EditorFor<SplineMoverEditor>(follower);
            var list = editor.SpeedList(editor.serializedObject.FindProperty(SplineMoverEditor.SpeedKeysField));
            AddElement(list);
            editor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(follower.SpeedModifier.KeyCount, Is.EqualTo(1));
            AssertDefaultRegion(follower.SpeedModifier.GetKey(0).Region);
            AssertNeutralSpeedKey(follower.SpeedModifier.GetKey(0));
            editor.serializedObject.Update();
            AddElement(list);
            editor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(follower.SpeedModifier.KeyCount, Is.EqualTo(2));
            AssertNeutralSpeedKey(follower.SpeedModifier.GetKey(1));
        }

        static void AssertNeutralSpeedKey(SpeedKey key)
        {
            Assert.That(key.Value, Is.EqualTo(1f));
            Assert.That(key.Mode, Is.EqualTo(SpeedModifierMode.Multiply));
        }

        [Test]
        public void FirstColorKeyIsOpaqueWhite()
        {
            var user = Add<SplineLength>("User");
            var editor = EditorFor<SplineConsumerEditor>(user);
            var list = editor.ListFor(SplineConsumerEditor.ModifierKind.Color, editor.serializedObject.FindProperty("_colorModifier._keys"));
            AddElement(list);
            editor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            var key = user.ColorModifier.GetKey(0);
            AssertDefaultRegion(key.Region);
            Assert.That(key.Color, Is.EqualTo(Color.white));
            var offsets = editor.ListFor(SplineConsumerEditor.ModifierKind.Offset, editor.serializedObject.FindProperty("_offsetModifier._keys"));
            AddElement(offsets);
            editor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            AssertDefaultRegion(user.OffsetModifier.GetKey(0).Region);
            Assert.That(user.OffsetModifier.GetKey(0).Offset, Is.EqualTo(float2.zero));
        }

        [Test]
        public void FirstMeshScaleKeyHasRegionAndUnitScale()
        {
            var tube = Add<SplineTube>("Tube");
            var editor = EditorFor<SplineConsumerEditor>(tube);
            var list = editor.ListFor(SplineConsumerEditor.ModifierKind.MeshScale, editor.serializedObject.FindProperty("_meshScaleModifier._keys"));
            AddElement(list);
            editor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            var key = tube.MeshScaleRegion.GetKey(0);
            AssertDefaultRegion(key.Region);
            Assert.That(key.Scale, Is.EqualTo(new float3(1f)));
        }

        [Test]
        public void FirstLengthEventUsesTheClassDefaultMode()
        {
            var length = Add<SplineLength>("Length");
            var editor = EditorFor<SplineLengthEditor>(length);
            var list = editor.EventList();
            AddElement(list);
            editor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(length.Events.Count, Is.EqualTo(1));
            Assert.That(length.Events[0].Mode, Is.EqualTo(new LengthEvent().Mode));
        }

        [Test]
        public void ReorderingKeysKeepsTheSelectedKey()
        {
            var user = Add<SplineLength>("User");
            user.OffsetModifier.Keys = new[]
            {
                new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(1f, 0f)),
                new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(2f, 0f)),
                new OffsetKey(new ModifierRegion(0.0, 1.0), new float2(3f, 0f))
            };
            var editor = EditorFor<SplineConsumerEditor>(user);
            var keys = editor.serializedObject.FindProperty("_offsetModifier._keys");
            var list = editor.ListFor(SplineConsumerEditor.ModifierKind.Offset, keys);
            list.index = 0;
            list.onSelectCallback(list);
            Assert.That(SelectedKey(), Is.EqualTo(0));
            keys.MoveArrayElement(0, 2);
            list.index = 2;
            list.onReorderCallbackWithDetails?.Invoke(list, 0, 2);
            list.onReorderCallback?.Invoke(list);
            editor.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(user.OffsetModifier.GetKey(2).Offset.x, Is.EqualTo(1f));
            Assert.That(SelectedKey(), Is.EqualTo(2));
        }
    }
}
