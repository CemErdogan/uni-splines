using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class InspectorGUI
    {
        static readonly string[] AxisNames = { "X", "Y", "Z" };
        static readonly string[] AxisFields = { "x", "y", "z" };

        public static void AxisRow(string label, SerializedProperty vector, bool showX, bool showY, bool showZ)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(label);
            var indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            for (var axis = 0; axis < 3; axis++)
            {
                var shown = axis == 0 ? showX : axis == 1 ? showY : showZ;
                if (!shown) continue;
                var component = vector.FindPropertyRelative(AxisFields[axis]);
                EditorGUI.showMixedValue = component.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                var value = EditorGUILayout.ToggleLeft(AxisNames[axis], component.boolValue, GUILayout.Width(36f));
                if (EditorGUI.EndChangeCheck()) component.boolValue = value;
                EditorGUI.showMixedValue = false;
            }
            GUILayout.FlexibleSpace();
            EditorGUI.indentLevel = indent;
            EditorGUILayout.EndHorizontal();
        }

        public static void PercentSlider(string label, SerializedProperty percent)
        {
            EditorGUI.showMixedValue = percent.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var value = EditorGUILayout.Slider(label, (float)percent.doubleValue, 0f, 1f);
            if (EditorGUI.EndChangeCheck()) percent.doubleValue = value;
            EditorGUI.showMixedValue = false;
        }

        public static void Finish(Object[] targets)
        {
            for (var i = 0; i < targets.Length; i++)
            {
                if (targets[i] == null) continue;
                EditorUtility.SetDirty(targets[i]);
                if (targets[i] is Component component) SplineUndo.MarkSceneDirty(component.gameObject);
            }
        }
    }
}
