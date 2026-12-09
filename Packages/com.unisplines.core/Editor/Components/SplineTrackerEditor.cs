using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public abstract class SplineTrackerEditor : SplineConsumerEditor
    {
        internal const string DirectionField = "_direction";
        internal const string PhysicsModeField = "_physicsMode";
        internal const string FaceDirectionField = "_applyDirectionRotation";
        internal const string UseTriggersField = "_useTriggers";
        internal const string MarkerGroupField = "_triggerGroup";
        internal const string MotionField = "_motion";
        internal const string ApplyPositionField = "_motion._applyPosition";
        internal const string ApplyRotationField = "_motion._applyRotation";
        internal const string ApplyScaleField = "_motion._applyScale";
        internal const string OffsetField = "_motion._offset";
        internal const string RotationOffsetField = "_motion._rotationOffset";
        internal const string RotationOffsetZField = "_motion._rotationOffset.z";
        internal const string BaseScaleField = "_motion._baseScale";
        internal const string Is2DField = "_motion._is2D";
        internal const string RetainPositionField = "_motion._retainLocalPosition";
        internal const string RetainRotationField = "_motion._retainLocalRotation";
        internal const string VelocityModeField = "_motion._velocityMode";

        internal static readonly string[] TrackerFields =
        {
            DirectionField, PhysicsModeField, FaceDirectionField, UseTriggersField, MarkerGroupField, MotionField, ApplyPositionField, ApplyRotationField,
            ApplyScaleField, OffsetField, RotationOffsetField, RotationOffsetZField, BaseScaleField, Is2DField, RetainPositionField, RetainRotationField, VelocityModeField
        };

        static bool _trackerOpen = true;
        static bool _motionOpen = true;

        readonly List<string> _groupLabels = new List<string>();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            DrawTrackerComponent();
            DrawTrackerSection();
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
        }

        protected abstract void DrawTrackerComponent();

        protected abstract Transform BodyOwner(SplineTracker tracker);

        protected SerializedProperty Find(string path)
        {
            return serializedObject.FindProperty(path);
        }

        void DrawTrackerSection()
        {
            _trackerOpen = EditorGUILayout.Foldout(_trackerOpen, "Tracker", true);
            if (!_trackerOpen) return;
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(Find(DirectionField));
            EditorGUILayout.PropertyField(Find(FaceDirectionField), new GUIContent("Face Direction"));
            DrawPhysics();
            DrawTriggers();
            EditorGUI.indentLevel--;
            _motionOpen = EditorGUILayout.Foldout(_motionOpen, "Motion", true);
            if (!_motionOpen) return;
            EditorGUI.indentLevel++;
            DrawMotion();
            EditorGUI.indentLevel--;
        }

        void DrawPhysics()
        {
            var mode = Find(PhysicsModeField);
            EditorGUILayout.PropertyField(mode);
            if (mode.hasMultipleDifferentValues) return;
            var physics = (PhysicsMode)mode.enumValueIndex;
            if (physics == PhysicsMode.Transform) return;
            EditorGUILayout.PropertyField(Find(VelocityModeField));
            for (var i = 0; i < targets.Length; i++)
            {
                if (!(targets[i] is SplineTracker tracker) || !InspectorRules.MissingBody(physics, BodyOwner(tracker))) continue;
                var required = physics == PhysicsMode.Rigidbody ? "Rigidbody" : "Rigidbody2D";
                EditorGUILayout.HelpBox(tracker.name + ": " + required + " missing on the moved object. The transform is moved directly.", MessageType.Warning);
                break;
            }
        }

        void DrawTriggers()
        {
            var use = Find(UseTriggersField);
            EditorGUILayout.PropertyField(use);
            if (!use.boolValue && !use.hasMultipleDifferentValues) return;
            var group = Find(MarkerGroupField);
            var spline = ((SplineConsumer)target).Spline;
            var count = spline != null ? spline.MarkerGroupCount : 0;
            var selected = MarkerGroupPopup.Build(spline, group.intValue, _groupLabels);
            EditorGUI.showMixedValue = group.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            selected = EditorGUILayout.Popup("Marker Group", selected, _groupLabels.ToArray());
            if (EditorGUI.EndChangeCheck()) group.intValue = MarkerGroupPopup.ToGroup(selected, count, group.intValue);
            EditorGUI.showMixedValue = false;
        }

        void DrawMotion()
        {
            var is2D = Find(Is2DField);
            EditorGUILayout.PropertyField(is2D, new GUIContent("2D"));
            var flat = is2D.boolValue && !is2D.hasMultipleDifferentValues;
            InspectorGUI.AxisRow("Apply Position", Find(ApplyPositionField), InspectorRules.ShowsAxis(flat, 0, false), InspectorRules.ShowsAxis(flat, 1, false), InspectorRules.ShowsAxis(flat, 2, false));
            EditorGUILayout.PropertyField(Find(OffsetField));
            EditorGUILayout.PropertyField(Find(RetainPositionField), new GUIContent("Keep Local Position", "Keep the object's local position offset instead of snapping it to the spline."));
            InspectorGUI.AxisRow("Apply Rotation", Find(ApplyRotationField), InspectorRules.ShowsAxis(flat, 0, true), InspectorRules.ShowsAxis(flat, 1, true), InspectorRules.ShowsAxis(flat, 2, true));
            if (flat) EditorGUILayout.PropertyField(Find(RotationOffsetZField), new GUIContent("Rotation Offset"));
            else EditorGUILayout.PropertyField(Find(RotationOffsetField), true);
            EditorGUILayout.PropertyField(Find(RetainRotationField), new GUIContent("Keep Local Rotation", "Keep the object's local rotation offset instead of replacing it."));
            var scale = Find(ApplyScaleField);
            InspectorGUI.AxisRow("Apply Scale", scale, true, true, true);
            if (AnyAxis(scale)) EditorGUILayout.PropertyField(Find(BaseScaleField), true);
        }

        static bool AnyAxis(SerializedProperty vector)
        {
            var x = vector.FindPropertyRelative("x");
            var y = vector.FindPropertyRelative("y");
            var z = vector.FindPropertyRelative("z");
            return x.boolValue || y.boolValue || z.boolValue || x.hasMultipleDifferentValues || y.hasMultipleDifferentValues || z.hasMultipleDifferentValues;
        }
    }
}
