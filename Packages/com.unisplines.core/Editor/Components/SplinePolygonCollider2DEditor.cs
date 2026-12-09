using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplinePolygonCollider2D))]
    [CanEditMultipleObjects]
    public sealed class SplinePolygonCollider2DEditor : SplineConsumerEditor
    {
        internal const string ModeField = "_mode";
        internal const string SizeField = "_size";
        internal const string OffsetField = "_offset";
        internal const string UpdateIntervalField = "_updateInterval";

        internal static readonly string[] Fields = { ModeField, SizeField, OffsetField, UpdateIntervalField };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            EditorGUILayout.LabelField("Polygon Collider", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            var mode = serializedObject.FindProperty(ModeField);
            EditorGUILayout.PropertyField(mode);
            if (mode.hasMultipleDifferentValues || (PolygonColliderMode)mode.enumValueIndex == PolygonColliderMode.Path) EditorGUILayout.PropertyField(serializedObject.FindProperty(SizeField), new GUIContent("Width"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(OffsetField));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(UpdateIntervalField), new GUIContent("Update Interval", "Seconds between collider rebuilds while the spline changes. 0 rebuilds every change."));
            EditorGUI.indentLevel--;
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
        }
    }
}
