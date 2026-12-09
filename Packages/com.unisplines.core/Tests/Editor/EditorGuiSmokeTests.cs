using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UniSplines.Editor;

namespace UniSplines.Tests
{
    public class EditorGuiSmokeTests : EditorGuiFixture
    {
        [UnityTest]
        public IEnumerator EveryPublicComponentDrawsWithoutErrors()
        {
            var spline = CreateSpline("GuiSmoke", 6, Vector3.zero);
            spline.AddMarkerGroup("Group").AddTrigger(0.5, TriggerType.Both);
            yield return Show(spline.gameObject);
            var types = typeof(SplineContainer).Assembly.GetTypes();
            for (var i = 0; i < types.Length; i++)
            {
                var type = types[i];
                if (!typeof(MonoBehaviour).IsAssignableFrom(type) || type.IsAbstract || type.IsGenericType || !type.IsPublic) continue;
                if (type == typeof(SplineContainer)) continue;
                var host = type == typeof(SplineBlend) ? spline.gameObject : new GameObject(type.Name);
                if (host != spline.gameObject) host.transform.SetParent(spline.transform, false);
                var component = host.AddComponent(type);
                if (component is SplineConsumer user) user.Spline = spline;
                yield return Show(host);
            }
        }

        [UnityTest]
        public IEnumerator ContainerInspectorSectionsTypesAndSpaces()
        {
            var spline = CreateSpline("Spline", 6, Vector3.zero);
            spline.AddMarkerGroup("Group").AddTrigger(0.5, TriggerType.Both, "Gate", Color.cyan);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_drawingOpen", true);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_pointsOpen", false);
            yield return Show(spline.gameObject);
            Gui.Shot(Gui.Inspector, "01_container_settings_drawing");
            var types = (SplineType[])Enum.GetValues(typeof(SplineType));
            var modes = (SampleMode[])Enum.GetValues(typeof(SampleMode));
            for (var t = 0; t < types.Length; t++)
            {
                spline.Type = types[t];
                for (var closed = 0; closed < 2; closed++)
                {
                    if (closed == 1) spline.Close();
                    else spline.Break();
                    for (var m = 0; m < modes.Length; m++)
                    {
                        spline.SampleMode = modes[m];
                        yield return Gui.Frames(2);
                    }
                }
            }
            spline.Break();
            spline.Type = SplineType.CatmullRom;
            spline.SampleMode = SampleMode.Adaptive;
            spline.Space = SplineSpace.World;
            yield return Gui.Frames();
            spline.Space = SplineSpace.Local;
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_drawingOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_infoOpen", true);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_triggersOpen", true);
            yield return Gui.Frames();
            var editors = Resources.FindObjectsOfTypeAll<SplineContainerEditor>();
            Assert.That(editors.Length, Is.GreaterThan(0));
            for (var i = 0; i < editors.Length; i++)
            {
                var groups = editors[i].serializedObject.FindProperty("_triggerGroups");
                groups.GetArrayElementAtIndex(0).isExpanded = true;
                groups.GetArrayElementAtIndex(0).FindPropertyRelative("_triggers").GetArrayElementAtIndex(0).isExpanded = true;
            }
            yield return Gui.Frames();
            var expanded = (System.Collections.Generic.List<int>)EditorGuiHarness.GetStatic(typeof(SplineContainerEditor), "ExpandedGroups");
            Assert.That(expanded, Is.EquivalentTo(new[] { 0 }), "The expanded trigger group was not drawn.");
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            Gui.Shot(Gui.Inspector, "03_container_triggers_info");
            Gui.Shot(Gui.Scene, "04_scene_trigger_handles_tool_off");
            SplineEditState.Tool = SplineTool.Select;
            yield return Gui.Frames();

            var second = CreateSpline("Second", 4, new Vector3(0f, 0f, 6f));
            second.Closed = true;
            SplineEditState.Tool = SplineTool.None;
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", true);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_drawingOpen", true);
            yield return Show(spline.gameObject, second.gameObject);
            Gui.Shot(Gui.Inspector, "06_container_multi_selection");
        }

        [UnityTest]
        public IEnumerator ContainerPointSelectionStates()
        {
            var spline = CreateSpline("Spline", 6, Vector3.zero);
            spline.ConvertToBezier();
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", false);
            SplineEditState.Tool = SplineTool.Select;
            yield return Show(spline.gameObject);
            yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
            var selection = SplineEditState.SelectionFor(spline);
            selection.Clear();
            yield return Gui.Frames();
            selection.Set(2);
            yield return Gui.Frames();
            Gui.Shot(Gui.Inspector, "08_points_one_selected_bezier");
            Gui.Shot(Gui.Scene, "09_scene_select_one_bezier");
            selection.Set(1);
            selection.Add(3);
            selection.Add(4);
            yield return Gui.Frames();
            Gui.Shot(Gui.Inspector, "10_points_several_selected");
            spline.Type = SplineType.CatmullRom;
            yield return Gui.Frames();
            var operations = Enum.GetValues(EditorGuiHarness.GetStatic(typeof(SplineContainerEditor), "_operation").GetType());
            for (var i = 0; i < operations.Length; i++)
            {
                EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_operation", operations.GetValue(i));
                yield return Gui.Frames(2);
            }
            SplineEditState.ShowThickness = true;
            spline.DrawThickness = 0.5f;
            yield return Gui.Frames();
        }

        [UnityTest]
        public IEnumerator EverySceneToolDrawsItsPanelAndHandles()
        {
            var spline = CreateSpline("Spline", 6, Vector3.zero);
            var other = CreateSpline("Other", 3, new Vector3(0f, 0f, 5f));
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_pointsOpen", false);
            yield return Show(spline.gameObject);
            yield return Frame(new Vector3(5f, 0f, 2f), 9f);
            yield return Gui.Calibrate();
            var tools = (SplineTool[])Enum.GetValues(typeof(SplineTool));
            for (var i = 0; i < tools.Length; i++)
            {
                var tool = tools[i];
                SplineEditState.Tool = tool;
                var selection = SplineEditState.SelectionFor(spline);
                selection.Set(2);
                selection.Add(3);
                yield return Reselect(spline.gameObject);
                SplineEditState.SelectionFor(spline).Set(2);
                SplineEditState.Selection.Add(3);
                yield return Gui.Probe(spline.EvaluatePosition(0.45));
                Gui.Mouse(EventType.MouseMove, Gui.Probed);
                yield return Gui.Frames();
                if (Shots(tool)) Gui.Shot(Gui.Scene, string.Format("{0:00}_scene_tool_{1}", 11 + i, tool));
                if (tool == SplineTool.Create || tool == SplineTool.Mirror || tool == SplineTool.Primitives) Gui.Shot(Gui.Inspector, string.Format("{0:00}_panel_{1}", 11 + i, tool));
                if (tool == SplineTool.Mirror || tool == SplineTool.Primitives)
                {
                    Assert.That(SplineContainerEditor.Preview.Active, Is.True, tool + " shows no preview.");
                    yield return LeavePreviewTool();
                }
            }
            Assert.That(other != null, Is.True);
        }

        static bool Shots(SplineTool tool)
        {
            return tool == SplineTool.Move || tool == SplineTool.Normal || tool == SplineTool.Mirror;
        }

        [UnityTest]
        public IEnumerator ToolPanelVariantsDraw()
        {
            var spline = CreateSpline("Spline", 6, Vector3.zero);
            spline.gameObject.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", false);
            SplineEditState.Tool = SplineTool.Create;
            yield return Show(spline.gameObject);
            yield return Frame(new Vector3(5f, 0f, 2f), 9f);
            yield return Gui.Calibrate();
            yield return Gui.Probe(new Vector3(6f, 0f, -3f));
            var placements = (PlacementMode[])Enum.GetValues(typeof(PlacementMode));
            var normals = (NewPointNormal[])Enum.GetValues(typeof(NewPointNormal));
            for (var p = 0; p < placements.Length; p++)
            {
                SplineEditState.Placement = placements[p];
                SplineEditState.GridSnap = p % 2 == 0;
                for (var n = 0; n < normals.Length; n++)
                {
                    SplineEditState.CreateNormal = normals[n];
                    Gui.Mouse(EventType.MouseMove, Gui.Probed);
                    yield return Gui.Frames(2);
                }
            }
            SplineEditState.GridSnap = false;
            SplineEditState.Tool = SplineTool.Move;
            SplineEditState.SelectionFor(spline).Set(2);
            var orientations = (HandleOrientation[])Enum.GetValues(typeof(HandleOrientation));
            for (var o = 0; o < orientations.Length; o++)
            {
                SplineEditState.Orientation = orientations[o];
                for (var flags = 3; flags >= 0; flags--)
                {
                    SplineEditState.MoveOnSurface = (flags & 1) != 0;
                    SplineEditState.GridSnap = (flags & 2) != 0;
                    yield return Gui.Frames(2);
                }
                if (o == 1) Gui.Shot(Gui.Scene, "26_scene_move_orientation_" + orientations[o]);
            }
            SplineEditState.MoveOnSurface = false;
            SplineEditState.GridSnap = false;
            SplineEditState.Tool = SplineTool.Normal;
            SplineEditState.FreeNormals = true;
            yield return Gui.Frames();
            Gui.Shot(Gui.Scene, "29_scene_normal_free");
            SplineEditState.FreeNormals = false;
            SplineEditState.Tool = SplineTool.Primitives;
            var kinds = (PrimitiveKind[])Enum.GetValues(typeof(PrimitiveKind));
            for (var k = 0; k < kinds.Length; k++)
            {
                SplineEditState.Primitive.Kind = kinds[k];
                SplineContainerEditor.Preview.Revert();
                yield return Gui.Frames(2);
                Assert.That(SplineContainerEditor.Preview.Active, Is.True, kinds[k] + " shows no preview.");
            }
            SplineEditState.Primitive.Kind = PrimitiveKind.Star;
            SplineContainerEditor.Preview.Revert();
            yield return Gui.Frames();
            Gui.Shot(Gui.Scene, "30_scene_shapes_star");
            yield return LeavePreviewTool();
            SplineEditState.Tool = SplineTool.Mirror;
            yield return Reselect(spline.gameObject);
            var axes = (SplineOps.Axis[])Enum.GetValues(typeof(SplineOps.Axis));
            for (var a = 0; a < axes.Length; a++)
            {
                SplineEditState.Mirror.Axis = axes[a];
                SplineEditState.Mirror.Flip = a == 1;
                SplineContainerEditor.Preview.Revert();
                yield return Gui.Frames(2);
                Assert.That(SplineContainerEditor.Preview.Active, Is.True);
            }
            SplineEditState.Mirror.Flip = false;
            yield return LeavePreviewTool();
        }
    }
}
