using TMPro;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineText))]
    [CanEditMultipleObjects]
    public sealed class SplineTextEditor : SplineConsumerEditor
    {
        public static readonly string[] Fields = { "_scale", "_startOffset", "_verticalOffset", "_alignment" };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            EditorGUILayout.LabelField("Text", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            DrawTextWarning();
            EditorGUILayout.PropertyField(serializedObject.FindProperty(Fields[0]));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(Fields[1]));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(Fields[2]));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(Fields[3]));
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
