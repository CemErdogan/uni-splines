using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UniSplines.Editor;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class EditorGuiInputTests : EditorGuiFixture
    {
        const float SafeDistance = 50f;

        SplineContainer _spline;

        IEnumerator Prepare(SplineTool tool, int count = 6)
        {
            _spline = CreateSpline("Spline", count, Vector3.zero);
            SplineEditState.Tool = tool;
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", false);
            yield return Show(_spline.gameObject);
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            yield return Gui.Calibrate();
        }

        IEnumerator ProbePoints()
        {
            var world = new Vector3[_spline.PointCount];
            for (var i = 0; i < world.Length; i++) world[i] = _spline.GetPoint(i).Position;
            yield return Gui.Probe(world);
            Assert.That(Gui.HasProbe, Is.True);
        }

        IEnumerator Click(Vector2 position, EventModifiers modifiers = EventModifiers.None)
        {
            Gui.Mouse(EventType.MouseMove, position, modifiers);
            Gui.Mouse(EventType.MouseDown, position, modifiers);
            Gui.Mouse(EventType.MouseUp, position, modifiers);
            yield return Gui.Frames(2);
        }

        static int[] Selected()
        {
            var selection = SplineEditState.Selection;
            var result = new int[selection.Count];
            for (var k = 0; k < result.Length; k++) result[k] = selection[k];
            return result;
        }

        [UnityTest]
        public IEnumerator SelectToolClicksTogglesAndBoxSelects()
        {
            yield return Prepare(SplineTool.Select);
            yield return ProbePoints();
            var probes = Gui.Probes;
            yield return Click(probes[2]);
            Assert.That(Selected(), Is.EqualTo(new[] { 2 }));
            yield return Click(probes[4], EventModifiers.Shift);
            Assert.That(Selected(), Is.EqualTo(new[] { 2, 4 }));
            yield return Click(probes[2], EventModifiers.Shift);
            Assert.That(Selected(), Is.EqualTo(new[] { 4 }));
            var min = Vector2.Min(probes[0], probes[1]) - new Vector2(25f, 25f);
            var max = Vector2.Max(probes[0], probes[1]) + new Vector2(25f, 25f);
            var expected = new List<int>();
            for (var i = 0; i < probes.Length; i++)
            {
                if (probes[i].x >= min.x && probes[i].x <= max.x && probes[i].y >= min.y && probes[i].y <= max.y) expected.Add(i);
            }
            for (var i = 0; i < probes.Length; i++) Assert.That(Vector2.Distance(probes[i], min), Is.GreaterThan(15f), "Box start is on a point.");
            Gui.Mouse(EventType.MouseMove, min);
            Gui.Mouse(EventType.MouseDown, min);
            Gui.Mouse(EventType.MouseDrag, (min + max) * 0.5f);
            Gui.Mouse(EventType.MouseDrag, max);
            yield return Gui.Frames(1);
            Gui.Shot(Gui.Scene, "31_scene_box_select_dragging");
            Gui.Mouse(EventType.MouseUp, max);
            yield return Gui.Frames(2);
            Assert.That(expected.Contains(0) && expected.Contains(1), Is.True);
            Assert.That(Selected(), Is.EqualTo(expected.ToArray()));
        }

        [UnityTest]
        public IEnumerator SelectToolDragMovesPointAndUndoesInOneStep()
        {
            yield return Prepare(SplineTool.Select);
            yield return ProbePoints();
            var start = Gui.Probes[3];
            var before = _spline.GetPoint(3).Position;
            var other = _spline.GetPoint(2).Position;
            Undo.IncrementCurrentGroup();
            Gui.Mouse(EventType.MouseMove, start);
            Gui.Mouse(EventType.MouseDown, start);
            for (var step = 1; step <= 4; step++) Gui.Mouse(EventType.MouseDrag, start + new Vector2(15f * step, 0f));
            Gui.Mouse(EventType.MouseUp, start + new Vector2(60f, 0f));
            yield return Gui.Frames(2);
            var after = _spline.GetPoint(3).Position;
            Assert.That(after.x - before.x, Is.GreaterThan(0.2f), "The dragged point did not move right.");
            Assert.That(math.distance(_spline.GetPoint(2).Position, other), Is.LessThan(1e-4f), "An unselected point moved.");
            Undo.PerformUndo();
            yield return Gui.Frames(2);
            Assert.That(math.distance(_spline.GetPoint(3).Position, before), Is.LessThan(1e-4f), "One undo did not restore the drag.");
        }

        [UnityTest]
        public IEnumerator CommandsSelectAllDeleteAndFrame()
        {
            yield return Prepare(SplineTool.Select);
            Gui.Command("SelectAll");
            yield return Gui.Frames(2);
            Assert.That(SplineEditState.Selection.Count, Is.EqualTo(6));
            SplineEditState.Selection.Set(5);
            Gui.Command("SoftDelete");
            yield return Gui.Frames(2);
            Assert.That(_spline != null, Is.True, "Delete removed the spline object instead of the point.");
            Assert.That(_spline.PointCount, Is.EqualTo(5));
            SplineEditState.Selection.Set(4);
            Assert.That(Gui.Scene.FrameSelected(false, true), Is.True);
            yield return Gui.Frames(2);
            Assert.That(Vector3.Distance(Gui.Scene.pivot, _spline.GetPoint(4).Position), Is.LessThan(0.5f), "Frame did not centre the selected point.");
        }

        [UnityTest]
        public IEnumerator CreateToolAddsPointOnOffsetYPlane()
        {
            yield return Prepare(SplineTool.Create);
            SplineEditState.Placement = PlacementMode.PlaneY;
            SplineEditState.PlaneOffset = 2f;
            var target = new Vector3(12f, 2f, 0.5f);
            yield return Gui.Probe(target, _spline.GetPoint(0).Position);
            Assert.That(Vector2.Distance(Gui.Probes[0], Gui.Probes[1]), Is.GreaterThan(SafeDistance), "The click would offer to close the spline.");
            var click = Gui.Probes[0];
            yield return Click(click);
            Assert.That(_spline.PointCount, Is.EqualTo(7));
            var added = _spline.GetPoint(6).Position;
            Assert.That(added.y, Is.EqualTo(2f).Within(1e-3f));
            Assert.That(math.distance(added, (float3)target), Is.LessThan(0.1f));
            Assert.That(Selected(), Is.EqualTo(new[] { 6 }));
            SplineEditState.AppendToEnd = false;
            SplineEditState.PlaneOffset = 0f;
            var front = new Vector3(-3f, 0f, 0f);
            yield return Gui.Probe(front, _spline.GetPoint(6).Position);
            Assert.That(Vector2.Distance(Gui.Probes[0], Gui.Probes[1]), Is.GreaterThan(SafeDistance));
            yield return Click(Gui.Probes[0]);
            Assert.That(_spline.PointCount, Is.EqualTo(8));
            Assert.That(math.distance(_spline.GetPoint(0).Position, (float3)front), Is.LessThan(0.1f));
        }

        [UnityTest]
        public IEnumerator DeleteToolErasesPointUnderBrush()
        {
            yield return Prepare(SplineTool.Delete);
            SplineEditState.BrushRadius = 8f;
            yield return ProbePoints();
            var removed = _spline.GetPoint(3).Position;
            yield return Click(Gui.Probes[3]);
            Assert.That(_spline.PointCount, Is.EqualTo(5));
            for (var i = 0; i < _spline.PointCount; i++) Assert.That(math.distance(_spline.GetPoint(i).Position, removed), Is.GreaterThan(0.5f));
        }

        [UnityTest]
        public IEnumerator MergeToolJoinsAnotherSplineAtClickedEnd()
        {
            var other = CreateSpline("Other", 3, new Vector3(14f, 0f, 0f));
            SplineEditState.Tool = SplineTool.Merge;
            yield return Prepare(SplineTool.Merge);
            yield return Reselect(_spline.gameObject);
            yield return Frame(new Vector3(9f, 0f, 0.75f), 11f);
            yield return Gui.Probe(other.GetPoint(0).Position);
            Gui.Shot(Gui.Scene, "32_scene_merge_markers");
            var start = Gui.Probed;
            yield return Click(start);
            Assert.That(other == null, Is.True, "The merged spline was not deleted.");
            Assert.That(_spline.PointCount, Is.EqualTo(8), "Weld joins the touching ends into one point.");
            Assert.That(math.distance(_spline.GetPoint(7).Position, new float3(18f, 0f, 0f)), Is.LessThan(1e-3f));
        }

        [UnityTest]
        public IEnumerator SplitToolSplitsOpenSplineAtClick()
        {
            yield return Prepare(SplineTool.Split);
            var before = Object.FindObjectsByType<SplineContainer>(FindObjectsSortMode.None).Length;
            yield return Gui.Probe(_spline.EvaluatePosition(_spline.Project(new float3(5f, 0f, 0.75f)).Percent));
            yield return Click(Gui.Probed);
            Assert.That(Object.FindObjectsByType<SplineContainer>(FindObjectsSortMode.None).Length, Is.EqualTo(before + 1));
            Assert.That(_spline.PointCount, Is.LessThan(6));
        }

        [UnityTest]
        public IEnumerator ToolHotkeysSwitchSplineToolsOnly()
        {
            yield return Prepare(SplineTool.Select);
            var unityTool = Tools.current;
            EditorGUIUtility.editingTextField = true;
            Gui.Key(KeyCode.W);
            EditorGUIUtility.editingTextField = false;
            Assert.That(SplineEditState.Tool, Is.EqualTo(SplineTool.Select), "W switched tools while a text field was being edited.");
            var keys = new[] { KeyCode.W, KeyCode.W, KeyCode.E, KeyCode.R, KeyCode.T, KeyCode.Y };
            var expected = new[] { SplineTool.Move, SplineTool.Select, SplineTool.Rotate, SplineTool.Scale, SplineTool.Normal, SplineTool.Mirror };
            for (var i = 0; i < keys.Length; i++)
            {
                Gui.Key(keys[i]);
                yield return Gui.Frames(2);
                Assert.That(SplineEditState.Tool, Is.EqualTo(expected[i]), "After " + keys[i]);
            }
            Assert.That(Tools.current, Is.EqualTo(unityTool), "Unity's own tool also switched.");
            yield return LeavePreviewTool();
            Tools.current = Tool.Rotate;
            Gui.Scene.Focus();
            yield return Gui.Frames(2);
            Gui.Key(KeyCode.W);
            yield return Gui.Frames(2);
            Assert.That(Tools.current, Is.EqualTo(Tool.Move), "With the spline tool off, W must reach Unity's own shortcut.");
            Assert.That(SplineEditState.Tool, Is.EqualTo(SplineTool.None));
            Tools.current = unityTool;
        }

        [UnityTest]
        public IEnumerator InspectorBreakSplitsClosedSplineAtSelectedPoint()
        {
            yield return Prepare(SplineTool.Select);
            _spline.Close();
            var expected = _spline.GetPoint(3).Position;
            SplineEditState.SelectionFor(_spline).Set(3);
            var editor = LiveEditor<SplineContainerEditor>();
            editor.GetType().GetMethod("SetClosed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(editor, new object[] { false });
            yield return Gui.Frames(2);
            Assert.That(_spline.Closed, Is.False);
            Assert.That(math.distance(_spline.GetPoint(0).Position, expected), Is.LessThan(1e-4f));
            Assert.That(SplineEditState.Selection.Count, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator TriggerHandleDragsAlongSplineWithToolOff()
        {
            _spline = CreateSpline("Spline", 6, Vector3.zero);
            var trigger = _spline.AddMarkerGroup("Group").AddTrigger(0.3, TriggerType.Both, "Gate", Color.cyan);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_triggersOpen", true);
            yield return Show(_spline.gameObject);
            var editors = Resources.FindObjectsOfTypeAll<SplineContainerEditor>();
            for (var i = 0; i < editors.Length; i++) editors[i].serializedObject.FindProperty("_triggerGroups").GetArrayElementAtIndex(0).isExpanded = true;
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            yield return Gui.Calibrate();
            yield return Gui.Probe(_spline.EvaluatePosition(0.3), _spline.EvaluatePosition(0.7));
            var from = Gui.Probes[0];
            var to = Gui.Probes[1];
            Gui.Mouse(EventType.MouseMove, from);
            Gui.Mouse(EventType.MouseDown, from);
            for (var step = 1; step <= 5; step++) Gui.Mouse(EventType.MouseDrag, Vector2.Lerp(from, to, step / 5f));
            Gui.Mouse(EventType.MouseUp, to);
            yield return Gui.Frames(2);
            Assert.That(trigger.Position, Is.EqualTo(0.7).Within(0.05), "The trigger handle did not follow the drag.");
        }

        IEnumerator DragAlong(SplineContainer spline, double from, double to)
        {
            yield return Gui.Calibrate();
            yield return Gui.Probe(spline.EvaluatePosition(from), spline.EvaluatePosition(to));
            var start = Gui.Probes[0];
            var end = Gui.Probes[1];
            Gui.Mouse(EventType.MouseMove, start);
            Gui.Mouse(EventType.MouseDown, start);
            for (var step = 1; step <= 5; step++) Gui.Mouse(EventType.MouseDrag, Vector2.Lerp(start, end, step / 5f));
            Gui.Mouse(EventType.MouseUp, end);
            yield return Gui.Frames(2);
        }

        [UnityTest]
        public IEnumerator FollowerStartHandleDragsAlongSpline()
        {
            _spline = CreateSpline("Spline", 6, Vector3.zero);
            var follower = new GameObject("Follower").AddComponent<SplineMover>();
            follower.Spline = _spline;
            follower.StartFromProjection = false;
            follower.StartPosition = 0.2;
            yield return Show(follower.gameObject);
            Tools.hidden = true;
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            yield return DragAlong(_spline, 0.2, 0.6);
            Tools.hidden = false;
            Assert.That(follower.StartPosition, Is.EqualTo(0.6).Within(0.05), "The start handle did not follow the drag.");
        }

        [UnityTest]
        public IEnumerator ModifierRangeEndHandleDragsAlongSpline()
        {
            _spline = CreateSpline("Spline", 6, Vector3.zero);
            var user = new GameObject("User").AddComponent<SplineAnchor>();
            user.Spline = _spline;
            var serialized = new SerializedObject(user);
            var keys = serialized.FindProperty("_sizeModifier._keys");
            keys.arraySize = 1;
            var region = keys.GetArrayElementAtIndex(0).FindPropertyRelative(nameof(SizeKey.Region));
            region.FindPropertyRelative(nameof(ModifierRegion.Start)).doubleValue = 0.2;
            region.FindPropertyRelative(nameof(ModifierRegion.End)).doubleValue = 0.5;
            region.FindPropertyRelative(nameof(ModifierRegion.CenterStart)).floatValue = 0.25f;
            region.FindPropertyRelative(nameof(ModifierRegion.CenterEnd)).floatValue = 0.75f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedUser", user);
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedKind", Enum.Parse(EditorGuiHarness.GetStatic(typeof(SplineConsumerEditor), "_selectedKind").GetType(), "Size"));
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedKey", 0);
            yield return Show(user.gameObject);
            Tools.hidden = true;
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            yield return DragAlong(_spline, 0.5, 0.8);
            Tools.hidden = false;
            serialized.Update();
            Assert.That(region.FindPropertyRelative(nameof(ModifierRegion.End)).doubleValue, Is.EqualTo(0.8).Within(0.05), "The range end handle did not follow the drag.");
            Assert.That(region.FindPropertyRelative(nameof(ModifierRegion.Start)).doubleValue, Is.EqualTo(0.2).Within(1e-6));
        }

        [UnityTest]
        public IEnumerator MoveToolAxisHandleMovesSelectionAlongX()
        {
            yield return Prepare(SplineTool.Move);
            SplineEditState.SelectionFor(_spline).Set(2);
            yield return Gui.Frames();
            var before = _spline.GetPoint(2).Position;
            var other = _spline.GetPoint(3).Position;
            yield return Gui.Probe(before);
            var size = Gui.ProbedHandleSize;
            var grab = (Vector3)before + Vector3.right * size * 0.8f;
            yield return Gui.Probe(grab, grab + Vector3.right);
            var start = Gui.Probes[0];
            var end = Gui.Probes[1];
            Gui.Mouse(EventType.MouseMove, start);
            Gui.Mouse(EventType.MouseDown, start);
            for (var step = 1; step <= 5; step++) Gui.Mouse(EventType.MouseDrag, Vector2.Lerp(start, end, step / 5f));
            Gui.Mouse(EventType.MouseUp, end);
            yield return Gui.Frames(2);
            var after = _spline.GetPoint(2).Position;
            Assert.That(after.x - before.x, Is.EqualTo(1f).Within(0.1f), "The X arrow did not move the point by the dragged distance.");
            Assert.That(after.y, Is.EqualTo(before.y).Within(1e-3f));
            Assert.That(after.z, Is.EqualTo(before.z).Within(1e-3f));
            Assert.That(math.distance(_spline.GetPoint(3).Position, other), Is.LessThan(1e-4f));
        }
    }
}
