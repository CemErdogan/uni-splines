using TMPro;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineText))]
    [CanEditMultipleObjects]
    public sealed class SplineTextEditor : SplineConsumerEditor
    {
        public static readonly string[] Fields = { "_scale", "_startOffset", "_verticalOffset", "_verticalOffsetUnit", "_alignment", "_keepVertexEdits" };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            EditorGUILayout.LabelField("Text", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            DrawTextWarning();
            for (var i = 0; i < Fields.Length; i++) EditorGUILayout.PropertyField(serializedObject.FindProperty(Fields[i]));
            EditorGUI.indentLevel--;
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
        }

        void DrawTextWarning()
        {
            for (var i = 0; i < targets.Length; i++)
            {
                if (!(targets[i] is Component component) || component.TryGetComponent<TMP_Text>(out _)) continue;
                EditorGUILayout.HelpBox(component.name + " has no TextMeshPro text component. Add a TextMeshPro (3D) or TextMeshProUGUI component.", MessageType.Warning);
                return;
            }
        }
    }
}
