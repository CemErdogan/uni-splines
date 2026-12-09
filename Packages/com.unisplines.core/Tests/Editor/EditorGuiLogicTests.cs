using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UniSplines.Editor;

namespace UniSplines.Tests
{
    public class EditorGuiLogicTests
    {
        [TestCase(KeyCode.W, SplineTool.Select, SplineTool.Move)]
        [TestCase(KeyCode.E, SplineTool.Select, SplineTool.Rotate)]
        [TestCase(KeyCode.R, SplineTool.Create, SplineTool.Scale)]
        [TestCase(KeyCode.T, SplineTool.Move, SplineTool.Normal)]
        [TestCase(KeyCode.Y, SplineTool.Split, SplineTool.Mirror)]
        [TestCase(KeyCode.W, SplineTool.Move, SplineTool.Select)]
        [TestCase(KeyCode.Y, SplineTool.Mirror, SplineTool.Select)]
        [TestCase(KeyCode.E, SplineTool.TransformMove, SplineTool.Rotate)]
        public void HotkeyMapsToTool(KeyCode key, SplineTool current, SplineTool expected)
        {
            Assert.That(ToolHotkeys.TryMap(key, EventModifiers.None, current, out var next), Is.True);
            Assert.That(next, Is.EqualTo(expected));
        }

        [Test]
        public void HotkeysIgnoredWithoutEditingOrWithModifiersOrOtherKeys()
        {
            Assert.That(ToolHotkeys.TryMap(KeyCode.W, EventModifiers.None, SplineTool.None, out var next), Is.False);
            Assert.That(next, Is.EqualTo(SplineTool.None));
            Assert.That(ToolHotkeys.TryMap(KeyCode.W, EventModifiers.Control, SplineTool.Select, out _), Is.False);
            Assert.That(ToolHotkeys.TryMap(KeyCode.E, EventModifiers.Command, SplineTool.Select, out _), Is.False);
            Assert.That(ToolHotkeys.TryMap(KeyCode.R, EventModifiers.Shift, SplineTool.Select, out _), Is.False);
            Assert.That(ToolHotkeys.TryMap(KeyCode.T, EventModifiers.Alt, SplineTool.Select, out _), Is.False);
            Assert.That(ToolHotkeys.TryMap(KeyCode.Q, EventModifiers.None, SplineTool.Select, out _), Is.False);
            Assert.That(ToolHotkeys.TryMap(KeyCode.W, EventModifiers.CapsLock | EventModifiers.FunctionKey, SplineTool.Select, out next), Is.True);
            Assert.That(next, Is.EqualTo(SplineTool.Move));
        }

        [Test]
        public void BreakIndexUsesSingleSelectedPointOfThatSpline()
        {
            var gameObject = new GameObject("Break");
            var other = new GameObject("Other");
            try
            {
                var spline = gameObject.AddComponent<SplineContainer>();
                spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 1f)), new ControlPoint(new float3(0f, 0f, 1f)) });
                spline.Close();
                var selection = SplineEditState.SelectionFor(spline);
                selection.Clear();
                Assert.That(SplineContainerEditor.BreakIndex(spline), Is.EqualTo(0));
                selection.Set(2);
                Assert.That(SplineContainerEditor.BreakIndex(spline), Is.EqualTo(2));
                Assert.That(SplineContainerEditor.BreakIndex(other.AddComponent<SplineContainer>()), Is.EqualTo(0));
                selection.Add(3);
                Assert.That(SplineContainerEditor.BreakIndex(spline), Is.EqualTo(0));
                selection.Set(2);
                spline.Break(SplineContainerEditor.BreakIndex(spline));
                Assert.That(spline.Closed, Is.False);
                Assert.That(spline.GetPoint(0).Position, Is.EqualTo(new float3(1f, 0f, 1f)));
            }
            finally
            {
                SplineEditState.Selection.Clear();
                SplineEditState.SelectionOwner = null;
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(other);
            }
        }
    }
}
