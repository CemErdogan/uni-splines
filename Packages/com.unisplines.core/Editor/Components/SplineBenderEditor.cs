using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineBender))]
    [CanEditMultipleObjects]
    public sealed class SplineBenderEditor : SplineConsumerEditor
    {
        internal const string AxisField = "_axis";
        internal const string UniformField = "_uniform";
        internal const string ColliderIntervalField = "_colliderUpdateInterval";
        internal const string MultithreadedField = "_multithreaded";
        internal const string BendingField = "_bending";
        internal const string RecordsField = "_records";

        internal static readonly string[] Fields = { AxisField, UniformField, ColliderIntervalField, MultithreadedField, BendingField, RecordsField };

        internal static readonly string[] RecordFields = { "_target", "_enabled", "_applyRotation", "_applyScale", "_bendMesh", "_bendCollider", "_bendSpline" };

        const float ToggleWidth = 34f;
        const float NameWidth = 60f;

        enum BenderAction
        {
            None,
            Bend,
            Edit,
            Refresh,
            Toggle
        }

        static readonly List<Renderer> Renderers = new List<Renderer>();

        static bool _objectsOpen = true;

        readonly ListSelection _selection = new ListSelection();
        readonly List<int> _toggleTargets = new List<int>();
        BenderAction _action;
        BendToggle _toggle;
        bool _toggleValue;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            EditorGUILayout.LabelField("Bender", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty(AxisField));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(UniformField));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(ColliderIntervalField), new GUIContent("Collider Interval", "Seconds between collider mesh updates while bending."));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(MultithreadedField));
            EditorGUI.indentLevel--;
            DrawModeButtons();
            if (targets.Length == 1) DrawObjects((SplineBender)target);
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
            RunAction();
        }

        void DrawModeButtons()
        {
            var bending = serializedObject.FindProperty(BendingField);
            EditorGUI.showMixedValue = bending.hasMultipleDifferentValues;
            var label = bending.hasMultipleDifferentValues ? "Bend" : bending.boolValue ? "Bending: click to enter edit mode" : "Bend";
            var pressed = GUILayout.Toggle(bending.boolValue && !bending.hasMultipleDifferentValues, label, "Button", GUILayout.Height(32f));
            EditorGUI.showMixedValue = false;
            if (pressed != (bending.boolValue && !bending.hasMultipleDifferentValues)) _action = pressed ? BenderAction.Bend : BenderAction.Edit;
            if (GUILayout.Button("Refresh Objects")) _action = BenderAction.Refresh;
        }

        void DrawObjects(SplineBender bender)
        {
            _objectsOpen = EditorGUILayout.Foldout(_objectsOpen, "Objects (" + bender.ObjectCount + ")", true);
            if (!_objectsOpen) return;
            var count = bender.ObjectCount;
            _selection.Trim(count);
            EditorGUILayout.LabelField("Click, Ctrl/Cmd-click or Shift-click names to select rows.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Object", EditorStyles.miniBoldLabel, GUILayout.MinWidth(NameWidth));
            for (var t = 0; t < BendToggles.Count; t++) GUILayout.Label(BendToggles.Labels[t], EditorStyles.centeredGreyMiniLabel, GUILayout.Width(ToggleWidth));
            EditorGUILayout.EndHorizontal();
            if (_selection.Count > 1) DrawBulkRow(bender);
            for (var i = 0; i < count; i++) DrawObjectRow(bender, i);
        }

        void DrawBulkRow(SplineBender bender)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label("Selected (" + _selection.Count + ")", EditorStyles.boldLabel, GUILayout.MinWidth(NameWidth));
            for (var t = 0; t < BendToggles.Count; t++)
            {
                var toggle = (BendToggle)t;
                var on = 0;
                var indices = _selection.Indices;
                for (var k = 0; k < indices.Count; k++)
                {
                    if (BendToggles.Get(bender.GetProperty(indices[k]), toggle)) on++;
                }
                EditorGUI.showMixedValue = on > 0 && on < indices.Count;
                EditorGUI.BeginChangeCheck();
                var value = ColumnToggle(on == indices.Count);
                if (EditorGUI.EndChangeCheck()) QueueToggle(toggle, value, indices);
                EditorGUI.showMixedValue = false;
            }
            EditorGUILayout.EndHorizontal();
        }

        void DrawObjectRow(SplineBender bender, int index)
        {
            var property = bender.GetProperty(index);
            var selected = _selection.Contains(index);
            EditorGUILayout.BeginHorizontal(selected ? EditorStyles.helpBox : GUIStyle.none);
            var name = property.Target != null ? property.Target.name : "Missing";
            if (GUILayout.Button(name, EditorStyles.label, GUILayout.MinWidth(NameWidth)))
            {
                _selection.Click(index, EditorGUI.actionKey, Event.current.shift);
                if (property.Target != null) EditorGUIUtility.PingObject(property.Target);
            }
            for (var t = 0; t < BendToggles.Count; t++)
            {
                var toggle = (BendToggle)t;
                EditorGUI.BeginChangeCheck();
                var value = ColumnToggle(BendToggles.Get(property, toggle));
                if (!EditorGUI.EndChangeCheck()) continue;
                if (selected && _selection.Count > 1) QueueToggle(toggle, value, _selection.Indices);
                else QueueToggle(toggle, value, index);
            }
            EditorGUILayout.EndHorizontal();
        }

        static bool ColumnToggle(bool value)
        {
            const float box = 14f;
            var rect = GUILayoutUtility.GetRect(ToggleWidth, EditorGUIUtility.singleLineHeight, GUILayout.Width(ToggleWidth));
            rect.x += (ToggleWidth - box) * 0.5f;
            rect.width = box;
            return EditorGUI.Toggle(rect, value);
        }

        void QueueToggle(BendToggle toggle, bool value, IReadOnlyList<int> indices)
        {
            _toggleTargets.Clear();
            for (var i = 0; i < indices.Count; i++) _toggleTargets.Add(indices[i]);
            _toggle = toggle;
            _toggleValue = value;
            _action = BenderAction.Toggle;
        }

        void QueueToggle(BendToggle toggle, bool value, int index)
        {
            _toggleTargets.Clear();
            _toggleTargets.Add(index);
            _toggle = toggle;
            _toggleValue = value;
            _action = BenderAction.Toggle;
        }

        void RunAction()
        {
            var action = _action;
            if (action == BenderAction.None) return;
            _action = BenderAction.None;
            if (action == BenderAction.Toggle)
            {
                var bender = (SplineBender)target;
                Undo.RecordObject(bender, "Bend Object Settings");
                BendToggles.Apply(bender, _toggleTargets, _toggle, _toggleValue);
            }
            else
            {
                if (action == BenderAction.Refresh) Undo.RecordObjects(targets, "Refresh Bend Objects");
                for (var i = 0; i < targets.Length; i++)
                {
                    if (!(targets[i] is SplineBender bender)) continue;
                    if (action == BenderAction.Bend) bender.Bend();
                    else if (action == BenderAction.Edit) bender.EnterEditMode();
                    else bender.RefreshObjects();
                }
            }
            InspectorGUI.Finish(targets);
            serializedObject.Update();
            SceneView.RepaintAll();
        }

        protected override void OnSceneGUI()
        {
            base.OnSceneGUI();
            if (Event.current.type != EventType.Repaint) return;
            var bender = target as SplineBender;
            if (bender == null) return;
            if (bender.IsBending) DrawRestFrame(bender);
            else DrawHierarchyBounds(bender);
        }

        static void DrawRestFrame(SplineBender bender)
        {
            var bounds = bender.RestBounds;
            var transform = bender.transform;
            var previous = Handles.matrix;
            Handles.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Handles.color = SplinePreferences.SelectionColor;
            Handles.DrawWireCube(bounds.center, bounds.size);
            DrawAxis(bender.Axis, bounds.center, bounds.extents);
            Handles.matrix = previous;
        }

        static void DrawHierarchyBounds(SplineBender bender)
        {
            bender.GetComponentsInChildren(true, Renderers);
            if (Renderers.Count == 0) return;
            var bounds = Renderers[0].bounds;
            for (var i = 1; i < Renderers.Count; i++) bounds.Encapsulate(Renderers[i].bounds);
            Renderers.Clear();
            Handles.color = new Color(1f, 1f, 1f, 0.6f);
            Handles.DrawWireCube(bounds.center, bounds.size);
            var transform = bender.transform;
            var previous = Handles.matrix;
            Handles.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Handles.color = SplinePreferences.SelectionColor;
            var local = Handles.matrix.inverse.MultiplyPoint3x4(bounds.center);
            DrawAxis(bender.Axis, local, bounds.extents);
            Handles.matrix = previous;
        }

        static void DrawAxis(BendAxis axis, Vector3 center, Vector3 extents)
        {
            var direction = axis == BendAxis.X ? Vector3.right : axis == BendAxis.Y ? Vector3.up : Vector3.forward;
            var half = Mathf.Max(Vector3.Dot(extents, direction), 0.01f);
            var start = center - direction * half;
            var end = center + direction * half;
            Handles.DrawLine(start, end, 2f);
            var size = HandleUtility.GetHandleSize(Handles.matrix.MultiplyPoint3x4(end)) * 0.15f;
            Handles.ConeHandleCap(0, end, Quaternion.LookRotation(direction), size, EventType.Repaint);
        }
    }
}
