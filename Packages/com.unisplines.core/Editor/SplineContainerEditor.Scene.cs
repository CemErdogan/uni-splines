using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineContainerEditor
    {
        const float PickRadius = 10f;
        const float SplineHitAngle = 0.03f;
        static readonly int ControlHint = "UniSplinesPoints".GetHashCode();

        ControlPoint[] _world = Array.Empty<ControlPoint>();
        Vector3[] _gui = Array.Empty<Vector3>();
        int _count;
        readonly List<int> _picked = new List<int>();
        readonly PointSelection _brush = new PointSelection();

        bool _dragging;
        bool _boxing;
        bool _boxAdditive;
        Vector2 _boxStart;
        Vector2 _boxEnd;
        Vector3 _dragOrigin;
        float3 _dragStart;
        ControlPoint[] _dragSnapshot = Array.Empty<ControlPoint>();
        int _dragGroup;

        void OnSceneGUI()
        {
            var container = target as SplineContainer;
            if (container == null) return;
            var e = Event.current;
            if (e.type == EventType.Repaint) SplineDrawing.Draw(container, container.Color, SplinePreferences.LineThickness, false);
            if (!_singleTarget) return;
            var tool = SplineEditState.Tool;
            Tools.hidden = tool != SplineTool.None;
            if (e.type == EventType.KeyDown && !EditorGUIUtility.editingTextField && !Tools.viewToolActive && ToolHotkeys.TryMap(e.keyCode, e.modifiers, tool, out var next))
            {
                e.Use();
                SetTool(next);
            }
            DrawTriggerHandles(container, !PicksPoints(tool));
            if (tool == SplineTool.None) return;
            if (tool == SplineTool.TransformMove || tool == SplineTool.TransformRotate || tool == SplineTool.TransformScale)
            {
                TransformTool(container, tool);
                return;
            }
            var selection = SplineEditState.SelectionFor(container);
            Gather(container);
            var id = GUIUtility.GetControlID(ControlHint, FocusType.Passive);
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
            HandleCommands(container, selection, e);
            switch (tool)
            {
                case SplineTool.Select:
                    PointMouse(container, selection, id, e, true);
                    TangentHandles(container, selection);
                    break;
                case SplineTool.Create:
                    CreateTool(container, selection, id, e);
                    break;
                case SplineTool.Delete:
                    DeleteTool(container, selection, id, e);
                    break;
                case SplineTool.Move:
                    MoveTool(container, selection);
                    TangentHandles(container, selection);
                    PointMouse(container, selection, id, e, false);
                    break;
                case SplineTool.Rotate:
                    RotateTool(container, selection);
                    PointMouse(container, selection, id, e, false);
                    break;
                case SplineTool.Scale:
                    ScaleTool(container, selection);
                    PointMouse(container, selection, id, e, false);
                    break;
                case SplineTool.Normal:
                    NormalTool(container, selection);
                    PointMouse(container, selection, id, e, false);
                    break;
                case SplineTool.Mirror:
                    MirrorScene(container);
                    break;
                case SplineTool.Primitives:
                    PreviewScene(container);
                    break;
                case SplineTool.Merge:
                    MergeTool(container);
                    break;
                case SplineTool.Split:
                    SplitTool(container, id, e);
                    break;
            }
            if (e.type == EventType.Repaint) DrawPoints(container, selection, tool);
            if (_boxing && e.type == EventType.Repaint) DrawBox();
        }

        void Gather(SplineContainer container)
        {
            _count = container.PointCount;
            if (_world.Length < _count)
            {
                _world = new ControlPoint[math.max(_count, _world.Length * 2)];
                _gui = new Vector3[_world.Length];
            }
            container.GetPoints(new Span<ControlPoint>(_world, 0, _count));
            for (var i = 0; i < _count; i++) _gui[i] = HandleUtility.WorldToGUIPointWithDepth(_world[i].Position);
        }

        ReadOnlySpan<Vector3> GuiPoints => new ReadOnlySpan<Vector3>(_gui, 0, _count);

        Span<ControlPoint> WorldPoints => new Span<ControlPoint>(_world, 0, _count);

        void HandleCommands(SplineContainer container, PointSelection selection, Event e)
        {
            if (e.type != EventType.ValidateCommand && e.type != EventType.ExecuteCommand) return;
            var delete = e.commandName == "Delete" || e.commandName == "SoftDelete";
            var selectAll = e.commandName == "SelectAll";
            if (!delete && !selectAll) return;
            if (delete && selection.Count == 0) return;
            if (e.type == EventType.ExecuteCommand)
            {
                if (delete) PointEdit.Delete(container, selection);
                else selection.SelectAll(container.PointCount);
                Repaint();
            }
            e.Use();
        }

        void PointMouse(SplineContainer container, PointSelection selection, int id, Event e, bool drag)
        {
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button != 0 || e.alt || HandleUtility.nearestControl != id) return;
                    EndDrag();
                    _boxing = false;
                    var additive = e.shift || EditorGUI.actionKey;
                    var hit = ScreenPicking.Nearest(GuiPoints, e.mousePosition, PickRadius);
                    if (hit >= 0)
                    {
                        if (additive) selection.Toggle(hit);
                        else if (!selection.Contains(hit)) selection.Set(hit);
                        if (drag && selection.Contains(hit)) BeginDrag(hit, e.mousePosition);
                    }
                    else
                    {
                        _boxing = true;
                        _boxAdditive = additive;
                        _boxStart = e.mousePosition;
                        _boxEnd = e.mousePosition;
                    }
                    GUIUtility.hotControl = id;
                    e.Use();
                    Repaint();
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id) return;
                    if (_dragging) Drag(container, selection, e);
                    if (_boxing) _boxEnd = e.mousePosition;
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) return;
                    GUIUtility.hotControl = 0;
                    if (_boxing)
                    {
                        _boxing = false;
                        ScreenPicking.InBox(GuiPoints, ScreenPicking.Box(_boxStart, _boxEnd), _picked);
                        selection.SetRange(_picked, _boxAdditive);
                    }
                    EndDrag();
                    e.Use();
                    Repaint();
                    break;
            }
        }

        void BeginDrag(int index, Vector2 mouse)
        {
            _dragging = true;
            _dragOrigin = _world[index].Position;
            _dragStart = PlaneHit(mouse, out var start) ? start : (float3)_dragOrigin;
            if (_dragSnapshot.Length < _count) _dragSnapshot = new ControlPoint[_world.Length];
            Array.Copy(_world, _dragSnapshot, _count);
            _dragGroup = SplineUndo.BeginGroup("Drag Spline Points");
        }

        void EndDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            SplineUndo.EndGroup(_dragGroup);
        }

        bool PlaneHit(Vector2 mouse, out float3 position)
        {
            var camera = SceneView.currentDrawingSceneView != null ? SceneView.currentDrawingSceneView.camera : Camera.current;
            position = default;
            if (camera == null) return false;
            return PlacementMath.OnPlane(HandleUtility.GUIPointToWorldRay(mouse), camera.transform.forward, _dragOrigin, out position);
        }

        void Drag(SplineContainer container, PointSelection selection, Event e)
        {
            if (!PlaneHit(e.mousePosition, out var hit)) return;
            var position = (float3)_dragOrigin + hit - _dragStart;
            if (SplineEditState.GridSnap) position = PlacementMath.Snap(position, SplineEditState.GridSize);
            var points = new Span<ControlPoint>(_dragSnapshot, 0, _count).ToArray();
            PointTransforms.Translate(points, selection.AsSpan(), position - (float3)_dragOrigin);
            PointEdit.Modify(container, points, selection.AsSpan(), SplineSpace.World, "Drag Spline Points");
        }

        void DrawBox()
        {
            Handles.BeginGUI();
            var rect = ScreenPicking.Box(_boxStart, _boxEnd);
            var color = SplinePreferences.SelectionColor;
            EditorGUI.DrawRect(rect, new Color(color.r, color.g, color.b, 0.15f));
            Handles.EndGUI();
        }

        void DrawPoints(SplineContainer container, PointSelection selection, SplineTool tool)
        {
            var stride = SplineDrawing.Stride(_count, SplineDrawing.MaxPointHandles);
            var baseSize = SplinePreferences.HandleSize;
            var rotation = Quaternion.identity;
            var bezier = container.Type == SplineType.Bezier;
            for (var i = 0; i < _count; i++)
            {
                var selected = selection.Contains(i);
                if (!selected && i % stride != 0) continue;
                if (!ScreenPicking.Visible(_gui[i])) continue;
                var point = _world[i];
                Vector3 position = point.Position;
                var size = HandleUtility.GetHandleSize(position) * baseSize;
                Handles.color = selected ? SplinePreferences.SelectionColor : SplinePreferences.HandleColor;
                Handles.DotHandleCap(0, position, rotation, size, EventType.Repaint);
                if (!selected && tool != SplineTool.Normal) continue;
                Handles.color = SplinePreferences.NormalColor;
                Handles.DrawLine(position, position + (Vector3)math.normalizesafe(point.Normal) * size * 8f);
                if (!bezier || !selected) continue;
                Handles.color = SplinePreferences.TangentColor;
                Handles.DrawLine(position, position + (Vector3)point.TangentIn);
                Handles.DrawLine(position, position + (Vector3)point.TangentOut);
            }
        }

        void TangentHandles(SplineContainer container, PointSelection selection)
        {
            if (container.Type != SplineType.Bezier || selection.Count == 0) return;
            for (var k = 0; k < selection.Count; k++)
            {
                var index = selection[k];
                var point = _world[index];
                Vector3 position = point.Position;
                var size = HandleUtility.GetHandleSize(position) * SplinePreferences.HandleSize * 0.8f;
                Handles.color = SplinePreferences.TangentColor;
                EditorGUI.BeginChangeCheck();
                var tangentIn = Handles.FreeMoveHandle(position + (Vector3)point.TangentIn, size, Vector3.zero, Handles.CircleHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    point.SetTangentIn((float3)(tangentIn - position));
                    WritePoint(container, index, point, "Move Spline Tangent");
                }
                EditorGUI.BeginChangeCheck();
                var tangentOut = Handles.FreeMoveHandle(position + (Vector3)point.TangentOut, size, Vector3.zero, Handles.CircleHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    point.SetTangentOut((float3)(tangentOut - position));
                    WritePoint(container, index, point, "Move Spline Tangent");
                }
            }
        }

        void WritePoint(SplineContainer container, int index, in ControlPoint point, string name)
        {
            _world[index] = point;
            Span<int> single = stackalloc int[1];
            single[0] = index;
            PointEdit.Modify(container, WorldPoints, single, SplineSpace.World, name);
        }

        static void PreviewScene(SplineContainer container)
        {
            if (!PreviewShows(container) || Event.current.type != EventType.Repaint) return;
            SplineDrawing.DrawPreview(ShownPreview(container),SplinePreferences.SelectionColor, SplinePreferences.LineThickness + 1f);
        }
    }
}
