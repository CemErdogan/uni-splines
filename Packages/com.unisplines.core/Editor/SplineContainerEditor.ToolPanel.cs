using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineContainerEditor
    {
        static readonly List<SplinePreset> Presets = new List<SplinePreset>();
        static bool _presetsLoaded;

        void DrawToolPanel()
        {
            switch (SplineEditState.Tool)
            {
                case SplineTool.None:
                    return;
                case SplineTool.Select:
                    EditorGUILayout.HelpBox("Click a point to select it, Shift or Ctrl/Cmd-click to toggle, drag on empty space to box-select.", MessageType.None);
                    break;
                case SplineTool.Create:
                    DrawCreatePanel();
                    break;
                case SplineTool.Delete:
                    SplineEditState.BrushRadius = EditorGUILayout.Slider("Brush Radius", SplineEditState.BrushRadius, 2f, 200f);
                    break;
                case SplineTool.Move:
                    DrawMovePanel();
                    break;
                case SplineTool.Rotate:
                    SplineEditState.Orientation = (HandleOrientation)EditorGUILayout.EnumPopup("Orientation", SplineEditState.Orientation);
                    SplineEditState.RotateTangents = EditorGUILayout.Toggle("Rotate Tangents", SplineEditState.RotateTangents);
                    SplineEditState.RotateNormals = EditorGUILayout.Toggle("Rotate Normals", SplineEditState.RotateNormals);
                    break;
                case SplineTool.Scale:
                    SplineEditState.Orientation = (HandleOrientation)EditorGUILayout.EnumPopup("Orientation", SplineEditState.Orientation);
                    SplineEditState.ScaleTangents = EditorGUILayout.Toggle("Scale Tangents", SplineEditState.ScaleTangents);
                    SplineEditState.ScaleSizes = EditorGUILayout.Toggle("Scale Sizes", SplineEditState.ScaleSizes);
                    break;
                case SplineTool.Normal:
                    DrawNormalPanel();
                    break;
                case SplineTool.Mirror:
                    DrawMirrorPanel();
                    break;
                case SplineTool.Primitives:
                    DrawPrimitivePanel();
                    break;
                case SplineTool.Merge:
                    SplineEditState.MergeEnd = (SplineOps.Endpoint)EditorGUILayout.EnumPopup("Merge At", SplineEditState.MergeEnd);
                    SplineEditState.MergeWeld = EditorGUILayout.Toggle("Weld", SplineEditState.MergeWeld);
                    SplineEditState.MergeDestroysOther = EditorGUILayout.Toggle("Delete Merged Spline", SplineEditState.MergeDestroysOther);
                    EditorGUILayout.HelpBox("Click an end marker of another spline in the scene.", MessageType.None);
                    break;
                case SplineTool.Split:
                    EditorGUILayout.HelpBox("Click on the spline in the scene to split it there.", MessageType.None);
                    break;
                default:
                    EditorGUILayout.HelpBox("Edits the transform. The points stay where they are in the world.", MessageType.None);
                    break;
            }
            EditorGUILayout.Space();
        }

        void DrawCreatePanel()
        {
            SplineEditState.Placement = (PlacementMode)EditorGUILayout.EnumPopup("Place On", SplineEditState.Placement);
            switch (SplineEditState.Placement)
            {
                case PlacementMode.PlaneX:
                case PlacementMode.PlaneY:
                case PlacementMode.PlaneZ:
                    SplineEditState.PlaneOffset = EditorGUILayout.FloatField("Plane Offset", SplineEditState.PlaneOffset);
                    SplineEditState.GridSnap = EditorGUILayout.Toggle("Grid Snap", SplineEditState.GridSnap);
                    if (SplineEditState.GridSnap) SplineEditState.GridSize = EditorGUILayout.FloatField("Grid Size", SplineEditState.GridSize);
                    break;
                case PlacementMode.CameraPlane:
                    SplineEditState.CameraDistance = EditorGUILayout.FloatField("Distance", SplineEditState.CameraDistance);
                    break;
                case PlacementMode.Surface:
                    SplineEditState.SurfaceOffset = EditorGUILayout.FloatField("Surface Offset", SplineEditState.SurfaceOffset);
                    SplineEditState.SurfaceLayers = LayerMaskField("Layers", SplineEditState.SurfaceLayers);
                    break;
            }
            if (SplineEditState.Placement == PlacementMode.InsertOnSpline) return;
            SplineEditState.CreateNormal = (NewPointNormal)EditorGUILayout.EnumPopup("Normal", SplineEditState.CreateNormal);
            SplineEditState.AppendToEnd = EditorGUILayout.Popup("Append To", SplineEditState.AppendToEnd ? 1 : 0, new[] { "Start", "End" }) == 1;
            SplineEditState.CreateNodes = EditorGUILayout.Toggle("Create Node", SplineEditState.CreateNodes);
            EditorGUILayout.HelpBox("Click the curve to insert a point between two points. Hold Shift to append instead.", MessageType.None);
        }

        static LayerMask LayerMaskField(string label, LayerMask mask)
        {
            var names = new List<string>(32);
            var bits = new List<int>(32);
            var compact = 0;
            for (var layer = 0; layer < 32; layer++)
            {
                var name = LayerMask.LayerToName(layer);
                if (string.IsNullOrEmpty(name)) continue;
                if ((mask.value & (1 << layer)) != 0) compact |= 1 << names.Count;
                names.Add(name);
                bits.Add(layer);
            }
            var picked = EditorGUILayout.MaskField(label, compact, names.ToArray());
            if (picked == compact) return mask;
            if (picked == -1) return ~0;
            var expanded = 0;
            for (var k = 0; k < bits.Count; k++)
            {
                if ((picked & (1 << k)) != 0) expanded |= 1 << bits[k];
            }
            return expanded;
        }

        void DrawMovePanel()
        {
            SplineEditState.Orientation = (HandleOrientation)EditorGUILayout.EnumPopup("Orientation", SplineEditState.Orientation);
            SplineEditState.MoveOnSurface = EditorGUILayout.Toggle("Move On Surface", SplineEditState.MoveOnSurface);
            if (SplineEditState.MoveOnSurface)
            {
                SplineEditState.SurfaceOffset = EditorGUILayout.FloatField("Surface Offset", SplineEditState.SurfaceOffset);
                SplineEditState.SurfaceLayers = LayerMaskField("Layers", SplineEditState.SurfaceLayers);
            }
            SplineEditState.GridSnap = EditorGUILayout.Toggle("Grid Snap", SplineEditState.GridSnap);
            if (SplineEditState.GridSnap) SplineEditState.GridSize = EditorGUILayout.FloatField("Grid Size", SplineEditState.GridSize);
        }

        void DrawNormalPanel()
        {
            SplineEditState.FreeNormals = EditorGUILayout.Popup("Mode", SplineEditState.FreeNormals ? 1 : 0, new[] { "Auto", "Free" }) == 1;
            var selection = SplineEditState.SelectionFor(Container);
            if (selection.Count == 0)
            {
                EditorGUILayout.HelpBox("Select points to apply normal operations.", MessageType.None);
                return;
            }
            EditorGUILayout.BeginHorizontal();
            NormalButton("Flip", NormalOperation.Flip);
            NormalButton("Look At Camera", NormalOperation.LookAtCamera);
            NormalButton("Align With Camera", NormalOperation.AlignWithCamera);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            NormalButton("Calculate", NormalOperation.Calculate);
            NormalButton("Look At Center", NormalOperation.LookAtSelectionCenter);
            NormalButton("Perpendicular", NormalOperation.Perpendicular);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            NormalButton("Left", NormalOperation.Left);
            NormalButton("Right", NormalOperation.Right);
            NormalButton("Up", NormalOperation.Up);
            NormalButton("Down", NormalOperation.Down);
            NormalButton("Forward", NormalOperation.Forward);
            NormalButton("Back", NormalOperation.Back);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            SplineEditState.NormalDegrees = EditorGUILayout.FloatField("Degrees", SplineEditState.NormalDegrees);
            NormalButton("Rotate", NormalOperation.Rotate);
            EditorGUILayout.EndHorizontal();
        }

        void NormalButton(string label, NormalOperation operation)
        {
            if (!GUILayout.Button(label)) return;
            var camera = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : null;
            var cameraPosition = camera != null ? (float3)camera.transform.position : float3.zero;
            var cameraForward = camera != null ? (float3)camera.transform.forward : new float3(0f, 0f, 1f);
            PointEdit.ApplyNormals(Container, SplineEditState.SelectionFor(Container).AsSpan(), operation, cameraPosition, cameraForward, SplineEditState.NormalDegrees);
            SceneView.RepaintAll();
        }

        void DrawMirrorPanel()
        {
            var mirror = SplineEditState.Mirror;
            EditorGUI.BeginChangeCheck();
            mirror.Axis = (SplineOps.Axis)EditorGUILayout.EnumPopup("Axis", mirror.Axis);
            mirror.Flip = EditorGUILayout.Toggle("Flip Side", mirror.Flip);
            mirror.WeldDistance = Mathf.Max(0f, EditorGUILayout.FloatField("Weld Distance", mirror.WeldDistance));
            mirror.Center = EditorGUILayout.Vector3Field("Center", mirror.Center);
            if (EditorGUI.EndChangeCheck() || !PreviewShows(Container)) ShowPreview(Container, mirror);
            DrawApplyRevert("Mirror Spline");
        }

        void DrawPrimitivePanel()
        {
            var settings = SplineEditState.Primitive;
            EditorGUI.BeginChangeCheck();
            settings.Kind = (PrimitiveKind)EditorGUILayout.EnumPopup("Shape", settings.Kind);
            switch (settings.Kind)
            {
                case PrimitiveKind.Line:
                    settings.Length = EditorGUILayout.FloatField("Length", settings.Length);
                    settings.Segments = EditorGUILayout.IntSlider("Segments", settings.Segments, 1, 64);
                    settings.Centered = EditorGUILayout.Toggle("Centered", settings.Centered);
                    break;
                case PrimitiveKind.Ellipse:
                    settings.Radius = EditorGUILayout.Vector2Field("Radius", settings.Radius);
                    break;
                case PrimitiveKind.Rectangle:
                    settings.Size = EditorGUILayout.Vector2Field("Size", settings.Size);
                    break;
                case PrimitiveKind.RoundedRectangle:
                    settings.Size = EditorGUILayout.Vector2Field("Size", settings.Size);
                    settings.CornerRadius = EditorGUILayout.Vector2Field("Corner Radius", settings.CornerRadius);
                    break;
                case PrimitiveKind.Capsule:
                    settings.Radius.x = EditorGUILayout.FloatField("Radius", settings.Radius.x);
                    settings.Height = EditorGUILayout.FloatField("Height", settings.Height);
                    break;
                case PrimitiveKind.Polygon:
                    settings.Radius.x = EditorGUILayout.FloatField("Radius", settings.Radius.x);
                    settings.Sides = EditorGUILayout.IntSlider("Sides", settings.Sides, 3, 64);
                    break;
                case PrimitiveKind.Star:
                    settings.Radius.x = EditorGUILayout.FloatField("Radius", settings.Radius.x);
                    settings.Depth = EditorGUILayout.Slider("Depth", settings.Depth, 0f, 1f);
                    settings.Sides = EditorGUILayout.IntSlider("Points", settings.Sides, 3, 64);
                    break;
                case PrimitiveKind.Spiral:
                    settings.StartRadius = EditorGUILayout.FloatField("Start Radius", settings.StartRadius);
                    settings.EndRadius = EditorGUILayout.FloatField("End Radius", settings.EndRadius);
                    settings.Stretch = EditorGUILayout.FloatField("Stretch", settings.Stretch);
                    settings.Turns = EditorGUILayout.FloatField("Turns", settings.Turns);
                    settings.Curve = EditorGUILayout.FloatField("Curve", settings.Curve);
                    settings.Clockwise = EditorGUILayout.Toggle("Clockwise", settings.Clockwise);
                    break;
            }
            settings.Rotation = EditorGUILayout.Vector3Field("Rotation", settings.Rotation);
            settings.Offset = EditorGUILayout.Vector3Field("Offset", settings.Offset);
            if (EditorGUI.EndChangeCheck() || !PreviewShows(Container)) ShowPreview(Container, settings);
            DrawApplyRevert("Apply Spline Primitive");
            EditorGUILayout.Space();
            DrawPresets();
        }

        void DrawApplyRevert(string name)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply") && PreviewShows(Container))
            {
                ApplyPreview(Container, name);
                SplineEditState.SelectionFor(Container).Clear();
                SplineEditState.Tool = SplineTool.Select;
                serializedObject.Update();
            }
            if (GUILayout.Button("Revert"))
            {
                Preview.Revert();
                SplineEditState.Tool = SplineTool.Select;
            }
            EditorGUILayout.EndHorizontal();
            SceneView.RepaintAll();
        }

        void DrawPresets()
        {
            EditorGUILayout.LabelField("Presets", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            var folder = EditorGUILayout.DelayedTextField("Folder", SplinePreferences.PresetFolder);
            if (GUILayout.Button("...", GUILayout.Width(28f))) folder = PickFolder(folder);
            EditorGUILayout.EndHorizontal();
            if (folder != SplinePreferences.PresetFolder)
            {
                SplinePreferences.PresetFolder = folder;
                _presetsLoaded = false;
            }
            if (!_presetsLoaded)
            {
                PresetLibrary.Find(SplinePreferences.PresetFolder, Presets);
                _presetsLoaded = true;
            }
            EditorGUILayout.BeginHorizontal();
            SplineEditState.PresetName = EditorGUILayout.TextField("Name", SplineEditState.PresetName);
            if (GUILayout.Button("Save Current Spline", GUILayout.Width(140f)))
            {
                PresetLibrary.Save(Container, SplinePreferences.PresetFolder, SplineEditState.PresetName);
                _presetsLoaded = false;
            }
            EditorGUILayout.EndHorizontal();
            for (var i = 0; i < Presets.Count; i++)
            {
                var preset = Presets[i];
                if (preset == null) continue;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(preset.name);
                if (GUILayout.Button("Use", GUILayout.Width(48f)))
                {
                    Preview.Revert();
                    PresetLibrary.Apply(preset, Container);
                    serializedObject.Update();
                }
                if (GUILayout.Button("Delete", GUILayout.Width(56f)) && EditorUtility.DisplayDialog("Delete preset", "Delete " + preset.name + "?", "Delete", "Cancel"))
                {
                    PresetLibrary.Delete(preset);
                    _presetsLoaded = false;
                    GUIUtility.ExitGUI();
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        static string PickFolder(string current)
        {
            var absolute = EditorUtility.OpenFolderPanel("Preset Folder", current, string.Empty);
            if (string.IsNullOrEmpty(absolute)) return current;
            var root = Application.dataPath;
            if (!absolute.StartsWith(root)) return current;
            return "Assets" + absolute.Substring(root.Length);
        }
    }
}
