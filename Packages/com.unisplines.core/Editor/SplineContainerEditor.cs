using System;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineContainer))]
    [CanEditMultipleObjects]
    public sealed partial class SplineContainerEditor : UnityEditor.Editor
    {
        const int PointToolCount = (int)SplineTool.TransformMove;
        const int ToolColumns = 4;

        static readonly string[] PointToolNames = { "Off", "Select", "Create", "Delete", "Move", "Rotate", "Scale", "Normal", "Mirror", "Shapes", "Merge", "Split" };
        static readonly string[] PivotToolNames = { "Move", "Rotate", "Scale" };
        static readonly GUIContent PivotLabel = new GUIContent("Pivot", "Edit the transform while the points stay where they are in the world.");
        static readonly GUIContent KnotLabel = new GUIContent("Knot Parameter", "Catmull-Rom knot parameterization: 0 uniform, 0.5 centripetal, 1 chordal.");
        static readonly GUIContent AverageLabel = new GUIContent("Average Direction", "Linear splines: average the directions of neighbouring segments at each point.");
        static readonly GUIContent ValueEaseLabel = new GUIContent("Value Ease", "Eases size and color between points. Empty: linear.");
        static readonly GUIContent NormalEaseLabel = new GUIContent("Normal Ease", "Eases normals between points. Empty: linear.");
        internal static readonly ShapePreview Preview = new ShapePreview();
        static SplineContainer _previewOwner;
        static uint _previewVersion;

        static bool _settingsOpen = true;
        static bool _drawingOpen;
        static bool _infoOpen;
        static bool _triggersOpen;

        SplineContainer Container => target as SplineContainer;

        bool _singleTarget;

        void OnEnable()
        {
            _singleTarget = targets.Length == 1;
            if (Container == null) return;
            Undo.undoRedoPerformed += UndoRedone;
            SplineEditState.SelectionFor(Container);
            EnterTool(SplineEditState.Tool);
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= UndoRedone;
            Preview.Dispose();
            Tools.hidden = false;
        }

        void UndoRedone()
        {
            if (Container == null) return;
            SplineEditState.SelectionFor(Container);
            serializedObject.Update();
            Repaint();
            SceneView.RepaintAll();
        }

        public override void OnInspectorGUI()
        {
            if (Container == null) return;
            serializedObject.Update();
            if (_singleTarget) DrawToolbar();
            _settingsOpen = EditorGUILayout.Foldout(_settingsOpen, "Spline", true);
            if (_settingsOpen) DrawSettings();
            serializedObject.ApplyModifiedProperties();
            if (_settingsOpen) DrawStructureButtons();
            _drawingOpen = EditorGUILayout.Foldout(_drawingOpen, "Drawing", true);
            if (_drawingOpen) DrawDrawing();
            if (!_singleTarget) return;
            DrawToolPanel();
            DrawPointsSection();
            _triggersOpen = EditorGUILayout.Foldout(_triggersOpen, "Triggers", true);
            if (_triggersOpen) DrawTriggers();
            _infoOpen = EditorGUILayout.Foldout(_infoOpen, "Info", true);
            if (_infoOpen) DrawInfo();
        }

        void DrawToolbar()
        {
            var current = (int)SplineEditState.Tool;
            var pointTool = current < PointToolCount ? current : -1;
            var selected = GUILayout.SelectionGrid(pointTool, PointToolNames, ToolColumns);
            if (selected != pointTool) SetTool((SplineTool)selected);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(PivotLabel);
            var pivotTool = current >= PointToolCount ? current - PointToolCount : -1;
            var pivot = GUILayout.Toolbar(pivotTool, PivotToolNames);
            EditorGUILayout.EndHorizontal();
            if (pivot != pivotTool) SetTool((SplineTool)(PointToolCount + pivot));
            Tools.hidden = SplineEditState.Tool != SplineTool.None;
        }

        void SetTool(SplineTool tool)
        {
            if (PreviewShows(Container))
            {
                if (EditorUtility.DisplayDialog("Unapplied changes", "The preview has not been applied. Keep it?", "Keep", "Revert")) ApplyPreview(Container, PreviewName());
                else Preview.Revert();
            }
            SplineEditState.Tool = tool;
            EnterTool(tool);
            Tools.hidden = tool != SplineTool.None;
            SceneView.RepaintAll();
            GUIUtility.ExitGUI();
        }

        static bool PreviewShows(SplineContainer container)
        {
            return Preview.Active && ReferenceEquals(_previewOwner, container);
        }

        internal static void ApplyPreview(SplineContainer container, string name)
        {
            if (!PreviewShows(container)) return;
            if (SplineEditState.Tool == SplineTool.Mirror) ShowPreview(container, SplineEditState.Mirror);
            Preview.Apply(container, name);
        }

        internal static void ShowPreview(SplineContainer container, MirrorTool mirror)
        {
            mirror.Preview(container, Preview);
            _previewOwner = container;
            _previewVersion = SettledVersion(container);
        }

        internal static ReadOnlySpan<CubicSegment> ShownPreview(SplineContainer container)
        {
            if (!PreviewShows(container)) return ReadOnlySpan<CubicSegment>.Empty;
            if (SplineEditState.Tool == SplineTool.Mirror && SettledVersion(container) != _previewVersion) ShowPreview(container, SplineEditState.Mirror);
            return Preview.Segments;
        }

        static uint SettledVersion(SplineContainer container)
        {
            return container.Native.IsCreated ? container.Version : 0u;
        }

        static void ShowPreview(SplineContainer container, PrimitiveSettings settings)
        {
            settings.Preview(container, Preview);
            _previewOwner = container;
        }

        void EnterTool(SplineTool tool)
        {
            if (tool == SplineTool.Mirror) SplineEditState.Mirror.Center = Container.transform.position;
            if (tool == SplineTool.Merge) RefreshMergeTargets();
        }

        string PreviewName()
        {
            return SplineEditState.Tool == SplineTool.Mirror ? "Mirror Spline" : "Apply Spline Primitive";
        }

        void DrawSettings()
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_type"));
            DrawSpace();
            var sampleMode = serializedObject.FindProperty("_sampleMode");
            EditorGUILayout.PropertyField(sampleMode);
            var sampleRate = serializedObject.FindProperty("_sampleRate");
            EditorGUILayout.PropertyField(sampleRate);
            if (sampleRate.intValue < 1) sampleRate.intValue = 1;
            if (sampleMode.hasMultipleDifferentValues || sampleMode.enumValueIndex == (int)SampleMode.Adaptive) EditorGUILayout.Slider(serializedObject.FindProperty("_adaptiveAngle"), 0.01f, 180f, "Adaptive Angle");
            EditorGUILayout.Slider(serializedObject.FindProperty("_knotParameterization"), 0f, 1f, KnotLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_linearAverageDirection"), AverageLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_is2D"), new GUIContent("2D"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_frameMode"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_refineArcLength"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_bakeSamples"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_updateMode"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_valueEase"), ValueEaseLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_normalEase"), NormalEaseLabel);
            EditorGUI.indentLevel--;
        }

        void DrawSpace()
        {
            var first = Container.Space;
            var mixed = false;
            for (var i = 1; i < targets.Length; i++) mixed |= ((SplineContainer)targets[i]).Space != first;
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            var space = (SplineSpace)EditorGUILayout.EnumPopup("Space", first);
            EditorGUI.showMixedValue = false;
            if (!EditorGUI.EndChangeCheck()) return;
            SplineUndo.Record(targets, "Change Spline Space");
            for (var i = 0; i < targets.Length; i++)
            {
                var container = (SplineContainer)targets[i];
                container.Space = space;
                SplineUndo.Finish(container);
            }
            serializedObject.Update();
        }

        void DrawStructureButtons()
        {
            var first = Container.Closed;
            var mixed = false;
            for (var i = 1; i < targets.Length; i++) mixed |= ((SplineContainer)targets[i]).Closed != first;
            EditorGUI.indentLevel++;
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            var closed = EditorGUILayout.Toggle("Closed", first);
            EditorGUI.showMixedValue = false;
            EditorGUI.indentLevel--;
            if (EditorGUI.EndChangeCheck()) SetClosed(closed);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reverse")) Reverse();
            if (GUILayout.Button("Convert To Bezier")) ConvertToBezier();
            EditorGUILayout.EndHorizontal();
        }

        void SetClosed(bool closed)
        {
            SplineUndo.Record(targets, closed ? "Close Spline" : "Break Spline");
            for (var i = 0; i < targets.Length; i++)
            {
                var container = (SplineContainer)targets[i];
                if (closed) container.Close();
                else container.Break(BreakIndex(container));
                SplineUndo.Finish(container);
            }
            if (!closed) SplineEditState.SelectionFor(Container).Clear();
            serializedObject.Update();
        }

        internal static int BreakIndex(SplineContainer container)
        {
            var selection = SplineEditState.Selection;
            return ReferenceEquals(SplineEditState.SelectionOwner, container) && selection.Count == 1 ? selection.First : 0;
        }

        void Reverse()
        {
            SplineUndo.Record(targets, "Reverse Spline");
            for (var i = 0; i < targets.Length; i++)
            {
                var container = (SplineContainer)targets[i];
                if (ReferenceEquals(container, SplineEditState.SelectionOwner)) SplineEditState.Selection.Reversed(container.PointCount);
                container.Reverse();
                SplineUndo.Finish(container);
            }
            serializedObject.Update();
        }

        void ConvertToBezier()
        {
            SplineUndo.Record(targets, "Convert Spline To Bezier");
            for (var i = 0; i < targets.Length; i++)
            {
                var container = (SplineContainer)targets[i];
                container.ConvertToBezier();
                SplineUndo.Finish(container);
            }
            serializedObject.Update();
        }

        void DrawDrawing()
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_color"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_alwaysDraw"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_drawThickness"));
            SplineEditState.ShowThickness = EditorGUILayout.Toggle("Show Thickness", SplineEditState.ShowThickness);
            EditorGUI.indentLevel--;
            serializedObject.ApplyModifiedProperties();
        }

        void DrawInfo()
        {
            var container = Container;
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField("Points", container.PointCount.ToString());
            EditorGUILayout.LabelField("Samples", container.Native.IsCreated ? container.Native.SampleCount.ToString() : "-");
            EditorGUILayout.LabelField("Length", container.Length.ToString("0.###"));
            EditorGUILayout.LabelField("Update Mode", container.UpdateMode.ToString());
            EditorGUILayout.LabelField("Pivot", container.transform.position.ToString());
            EditorGUI.indentLevel--;
        }

        bool HasFrameBounds()
        {
            return _singleTarget && SplineEditState.EditsPoints && Container.PointCount > 0;
        }

        Bounds OnGetFrameBounds()
        {
            var container = Container;
            var selection = SplineEditState.SelectionFor(container);
            var points = PointEdit.Read(container, SplineSpace.World);
            var useSelection = selection.Count > 0;
            var count = useSelection ? selection.Count : points.Length;
            var bounds = new Bounds(points[useSelection ? selection[0] : 0].Position, Vector3.zero);
            for (var k = 0; k < count; k++)
            {
                var point = points[useSelection ? selection[k] : k];
                bounds.Encapsulate(point.Position);
                bounds.Encapsulate(new Bounds(point.Position, Vector3.one * point.Size));
            }
            return bounds;
        }
    }
}
