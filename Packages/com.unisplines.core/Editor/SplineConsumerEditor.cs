using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineConsumer), true)]
    [CanEditMultipleObjects]
    public partial class SplineConsumerEditor : UnityEditor.Editor
    {
        static readonly HashSet<string> BaseFields = new HashSet<string>
        {
            "m_Script", "_spline", "_clip", "_updateMethod", "_autoRebuild", "_buildOnAwake", "_buildOnEnable",
            "_offsetModifier", "_rotationModifier", "_colorModifier", "_sizeModifier", "_meshScaleModifier"
        };

        static readonly HashSet<string> NoFields = new HashSet<string>();

        static readonly GUIContent ClipLabel = new GUIContent("Clip Range", "Part of the spline this component uses, from 0 to 1.");

        static bool _userOpen = true;
        static bool _modifiersOpen;

        SerializedObject _sceneObject;

        protected bool SingleTarget { get; private set; }

        protected virtual HashSet<string> HiddenFields => NoFields;

        protected virtual void OnEnable()
        {
            SingleTarget = targets.Length == 1;
        }

        protected SerializedObject SceneObject()
        {
            if (_sceneObject == null || _sceneObject.targetObject != target) _sceneObject = new SerializedObject(target);
            _sceneObject.Update();
            return _sceneObject;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            DrawComponentSection();
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
        }

        protected void DrawUserSection()
        {
            _userOpen = EditorGUILayout.Foldout(_userOpen, "Spline Consumer", true);
            if (!_userOpen) return;
            EditorGUI.indentLevel++;
            var spline = serializedObject.FindProperty("_spline");
            EditorGUILayout.PropertyField(spline);
            if (!spline.hasMultipleDifferentValues && spline.objectReferenceValue == null) EditorGUILayout.HelpBox("Assign a spline.", MessageType.Warning);
            DrawClip(spline.objectReferenceValue as SplineContainer);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_updateMethod"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_autoRebuild"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_buildOnAwake"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_buildOnEnable"));
            EditorGUI.indentLevel--;
        }

        void DrawClip(SplineContainer spline)
        {
            var clip = serializedObject.FindProperty("_clip");
            var from = clip.FindPropertyRelative(nameof(ClipRange.From));
            var to = clip.FindPropertyRelative(nameof(ClipRange.To));
            var mixed = from.hasMultipleDifferentValues || to.hasMultipleDifferentValues;
            var shownStart = (float)from.doubleValue;
            var shownEnd = (float)to.doubleValue;
            var start = shownStart;
            var end = shownEnd;
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            if (spline != null && spline.Closed)
            {
                start = EditorGUILayout.Slider("Clip From", start, 0f, 1f);
                end = EditorGUILayout.Slider("Clip To", end, 0f, 1f);
            }
            else
            {
                ClipRangeRow(ref start, ref end);
            }
            EditorGUI.showMixedValue = false;
            if (!EditorGUI.EndChangeCheck()) return;
            WriteClip(from, to, shownStart, shownEnd, start, end);
        }

        internal static void WriteClip(SerializedProperty from, SerializedProperty to, float shownStart, float shownEnd, float start, float end)
        {
            var startChanged = start != shownStart;
            var endChanged = end != shownEnd;
            if (startChanged) from.doubleValue = start;
            if (endChanged) to.doubleValue = end;
            var targets = from.serializedObject.targetObjects;
            for (var i = 0; i < targets.Length; i++)
            {
                var user = targets[i] as SplineConsumer;
                if (user == null || (user.Spline != null && user.Spline.Closed)) continue;
                var newStart = startChanged ? start : user.ClipFrom;
                var newEnd = endChanged ? end : user.ClipTo;
                if (newStart <= newEnd) continue;
                var single = new SerializedObject(user);
                single.FindProperty(from.propertyPath).doubleValue = endChanged ? newEnd : newStart;
                single.FindProperty(to.propertyPath).doubleValue = endChanged ? newEnd : newStart;
                single.ApplyModifiedProperties();
            }
        }

        static void ClipRangeRow(ref float start, ref float end)
        {
            const float numberWidth = 42f;
            const float gap = 4f;
            var field = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), ClipLabel);
            var indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            start = EditorGUI.FloatField(new Rect(field.x, field.y, numberWidth, field.height), start);
            EditorGUI.MinMaxSlider(new Rect(field.x + numberWidth + gap, field.y, Mathf.Max(0f, field.width - 2f * (numberWidth + gap)), field.height), ref start, ref end, 0f, 1f);
            end = EditorGUI.FloatField(new Rect(field.xMax - numberWidth, field.y, numberWidth, field.height), end);
            EditorGUI.indentLevel = indent;
            end = Mathf.Clamp01(end);
            start = Mathf.Clamp(start, 0f, end);
        }

        protected void DrawComponentSection()
        {
            var property = serializedObject.GetIterator();
            var enter = true;
            while (property.NextVisible(enter))
            {
                enter = false;
                if (BaseFields.Contains(property.name) || HiddenFields.Contains(property.name)) continue;
                EditorGUILayout.PropertyField(property, true);
            }
        }

        protected void DrawModifierSection()
        {
            _modifiersOpen = EditorGUILayout.Foldout(_modifiersOpen, "Modifiers", true);
            if (!_modifiersOpen) return;
            if (serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.HelpBox("Modifiers are edited one object at a time.", MessageType.None);
                return;
            }
            EditorGUI.indentLevel++;
            DrawModifierGroup(ModifierKind.Offset);
            DrawModifierGroup(ModifierKind.Rotation);
            DrawModifierGroup(ModifierKind.Color);
            DrawModifierGroup(ModifierKind.Size);
            if (target is SplineMeshGenerator && !HiddenFields.Contains("_meshScaleModifier")) DrawModifierGroup(ModifierKind.MeshScale);
            EditorGUI.indentLevel--;
        }

        protected virtual void OnSceneGUI()
        {
            var user = target as SplineConsumer;
            if (user == null || user.Spline == null || user.Spline.PointCount < 2) return;
            var spline = user.Spline;
            if (Event.current.type == EventType.Repaint)
            {
                var color = spline.Color;
                SplineDrawing.Draw(spline, new Color(color.r, color.g, color.b, color.a * 0.35f), SplinePreferences.LineThickness, false);
                SplineDrawing.Draw(spline, SplinePreferences.SelectionColor, SplinePreferences.LineThickness + 2f, false, user.ClipFrom, user.ClipTo);
            }
            if (!SingleTarget) return;
            if (Event.current.type == EventType.Repaint) DrawAllRegions(user);
            ModifierHandles(user);
        }
    }
}
