using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineAnchor))]
    [CanEditMultipleObjects]
    public sealed class SplineAnchorEditor : SplineTrackerEditor
    {
        internal const string ModeField = "_mode";
        internal const string PositionField = "_position";
        internal const string FollowTargetField = "_followTarget";
        internal const string FollowOffsetField = "_followOffset";

        internal static readonly string[] Fields = { ModeField, PositionField, FollowTargetField, FollowOffsetField };

        protected override Transform BodyOwner(SplineTracker tracker)
        {
            return tracker.transform;
        }

        protected override void DrawTrackerComponent()
        {
            EditorGUILayout.LabelField("Anchor", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            var follow = Find(FollowTargetField);
            EditorGUILayout.PropertyField(follow);
            var following = follow.hasMultipleDifferentValues || follow.objectReferenceValue != null;
            if (following) EditorGUILayout.PropertyField(Find(FollowOffsetField), new GUIContent("Follow Offset", "Distance behind (negative) or ahead of the followed tracker."));
            if (!following || follow.hasMultipleDifferentValues) DrawPosition();
            EditorGUI.indentLevel--;
        }

        void DrawPosition()
        {
            var mode = Find(ModeField);
            EditorGUILayout.PropertyField(mode);
            var position = Find(PositionField);
            if (mode.hasMultipleDifferentValues) return;
            if ((PositionMode)mode.enumValueIndex == PositionMode.Percent)
            {
                InspectorGUI.PercentSlider("Position", position);
                return;
            }
            EditorGUI.showMixedValue = position.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var distance = EditorGUILayout.DoubleField("Distance", position.doubleValue);
            if (EditorGUI.EndChangeCheck()) position.doubleValue = distance < 0.0 ? 0.0 : distance;
            EditorGUI.showMixedValue = false;
        }
    }
}
