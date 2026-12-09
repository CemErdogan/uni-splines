using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineSnapper))]
    [CanEditMultipleObjects]
    public sealed class SplineSnapperEditor : SplineTrackerEditor
    {
        internal const string ModeField = "_mode";
        internal const string TargetField = "_target";
        internal const string ApplyTargetField = "_applyTarget";

        internal static readonly string[] Fields = { ModeField, TargetField, ApplyTargetField };

        protected override Transform BodyOwner(SplineTracker tracker)
        {
            return ((SplineSnapper)tracker).ApplyTarget;
        }

        protected override void DrawTrackerComponent()
        {
            EditorGUILayout.LabelField("Snapper", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(Find(ModeField));
            EditorGUILayout.PropertyField(Find(TargetField), new GUIContent("Target", "Object to project. Empty uses this object."));
            var apply = Find(ApplyTargetField);
            EditorGUILayout.PropertyField(apply, new GUIContent("Apply Target", "Object moved to the projected point. Empty moves nothing."));
            if (!apply.hasMultipleDifferentValues && apply.objectReferenceValue == null) EditorGUILayout.HelpBox("No apply target: the projection is computed but no object is moved.", MessageType.None);
            EditorGUI.indentLevel--;
        }

        protected override void OnSceneGUI()
        {
            base.OnSceneGUI();
            if (Event.current.type != EventType.Repaint) return;
            var projector = target as SplineSnapper;
            if (projector == null) return;
            var spline = projector.Spline;
            if (spline == null || spline.PointCount < 2) return;
            var source = projector.Target != null ? projector.Target : projector.transform;
            Vector3 from = source.position;
            Vector3 point = projector.Project(source.position).Position;
            var size = HandleUtility.GetHandleSize(point) * SplinePreferences.HandleSize;
            Handles.color = SplinePreferences.SelectionColor;
            Handles.DrawDottedLine(from, point, 4f);
            Handles.SphereHandleCap(0, point, Quaternion.identity, size, EventType.Repaint);
        }
    }
}
