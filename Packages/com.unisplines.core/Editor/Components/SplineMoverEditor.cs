using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineMover))]
    [CanEditMultipleObjects]
    public sealed class SplineMoverEditor : SplineTrackerEditor
    {
        internal const string FollowModeField = "_followMode";
        internal const string SpeedField = "_speed";
        internal const string DurationField = "_duration";
        internal const string WrapField = "_wrap";
        internal const string FollowField = "_follow";
        internal const string StartPositionField = "_startPosition";
        internal const string StartFromProjectionField = "_startFromProjection";
        internal const string SpeedModifierField = "_speedModifier";
        internal const string SpeedBlendField = "_speedModifier._blend";
        internal const string SpeedKeysField = "_speedModifier._keys";

        internal static readonly string[] Fields =
        {
            FollowModeField, SpeedField, DurationField, WrapField, FollowField, StartPositionField, StartFromProjectionField, SpeedModifierField, SpeedBlendField, SpeedKeysField
        };

        internal static readonly string[] SpeedKeyFields =
        {
            nameof(SpeedKey.Region), nameof(SpeedKey.Value), nameof(SpeedKey.Mode)
        };

        static bool _speedOpen;

        ReorderableList _speedKeys;

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        protected override Transform BodyOwner(SplineTracker tracker)
        {
            return tracker.transform;
        }

        protected override void DrawTrackerComponent()
        {
            EditorGUILayout.LabelField("Mover", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            var mode = Find(FollowModeField);
            EditorGUILayout.PropertyField(mode);
            var mixed = mode.hasMultipleDifferentValues;
            var follow = (FollowMode)mode.enumValueIndex;
            if (mixed || follow == FollowMode.Uniform) EditorGUILayout.PropertyField(Find(SpeedField));
            if (mixed || follow == FollowMode.Time) EditorGUILayout.PropertyField(Find(DurationField));
            EditorGUILayout.PropertyField(Find(WrapField));
            EditorGUILayout.PropertyField(Find(FollowField), new GUIContent("Auto Follow"));
            var projection = Find(StartFromProjectionField);
            EditorGUILayout.PropertyField(projection, new GUIContent("Start Projected", "Start where the object projects onto the spline. Off: start at Start Position."));
            if (projection.hasMultipleDifferentValues || !projection.boolValue) DrawStart();
            DrawSpeedKeys();
            if (Application.isPlaying) DrawBatched();
            EditorGUI.indentLevel--;
        }

        void DrawStart()
        {
            var start = Find(StartPositionField);
            InspectorGUI.PercentSlider("Start Position", start);
            if (targets.Length != 1 || start.hasMultipleDifferentValues) return;
            var follower = (SplineMover)target;
            var spline = follower.Spline;
            if (spline == null || spline.PointCount < 2) return;
            var clip = follower.Clip;
            var current = (float)FollowerStart.DistanceAtPercent(spline, clip, start.doubleValue);
            EditorGUI.BeginChangeCheck();
            var distance = EditorGUILayout.DelayedFloatField("Set Distance…", current);
            if (EditorGUI.EndChangeCheck()) start.doubleValue = FollowerStart.PercentAtDistance(spline, clip, distance);
        }

        void DrawSpeedKeys()
        {
            _speedOpen = EditorGUILayout.Foldout(_speedOpen, "Speed Modifier", true);
            if (!_speedOpen) return;
            if (serializedObject.isEditingMultipleObjects)
            {
                EditorGUILayout.HelpBox("Speed keys are edited one object at a time.", MessageType.None);
                return;
            }
            EditorGUILayout.Slider(Find(SpeedBlendField), 0f, 1f, "Blend");
            SpeedList(Find(SpeedKeysField)).DoLayoutList();
        }

        internal ReorderableList SpeedList(SerializedProperty keys)
        {
            if (_speedKeys != null && _speedKeys.serializedProperty.serializedObject == serializedObject) return _speedKeys;
            var list = new ReorderableList(serializedObject, keys, true, false, true, true);
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                var element = list.serializedProperty.GetArrayElementAtIndex(index);
                EditorGUI.PropertyField(new Rect(rect.x + 10f, rect.y, rect.width - 10f, rect.height), element, new GUIContent("Key " + index), true);
            };
            list.elementHeightCallback = index => EditorGUI.GetPropertyHeight(list.serializedProperty.GetArrayElementAtIndex(index), true) + 2f;
            list.onAddCallback = added =>
            {
                var array = added.serializedProperty;
                array.arraySize++;
                var key = array.GetArrayElementAtIndex(array.arraySize - 1);
                var region = key.FindPropertyRelative(nameof(SpeedKey.Region));
                region.FindPropertyRelative(nameof(ModifierRegion.Start)).doubleValue = 0.0;
                region.FindPropertyRelative(nameof(ModifierRegion.End)).doubleValue = 1.0;
                region.FindPropertyRelative(nameof(ModifierRegion.CenterStart)).floatValue = 0.25f;
                region.FindPropertyRelative(nameof(ModifierRegion.CenterEnd)).floatValue = 0.75f;
                region.FindPropertyRelative(nameof(ModifierRegion.Blend)).floatValue = 1f;
                key.FindPropertyRelative(nameof(SpeedKey.Value)).floatValue = 1f;
                key.FindPropertyRelative(nameof(SpeedKey.Mode)).enumValueIndex = (int)SpeedModifierMode.Multiply;
            };
            _speedKeys = list;
            return list;
        }

        void DrawBatched()
        {
            if (targets.Length != 1) return;
            var follower = (SplineMover)target;
            EditorGUILayout.LabelField("Batched", follower.IsBatched ? "Yes, moved by the shared job" : "No, moved by the component");
        }

        protected override void OnSceneGUI()
        {
            base.OnSceneGUI();
            if (!SingleTarget || Application.isPlaying) return;
            var follower = target as SplineMover;
            if (follower == null) return;
            var spline = follower.Spline;
            if (follower.StartFromProjection || spline == null || spline.PointCount < 2) return;
            Vector3 position = spline.EvaluatePosition(follower.UnclipPercent(follower.StartPosition));
            var size = HandleUtility.GetHandleSize(position) * SplinePreferences.HandleSize * 1.6f;
            Handles.color = SplinePreferences.SelectionColor;
            Handles.Label(position + Vector3.up * size * 2f, "Start");
            EditorGUI.BeginChangeCheck();
            Handles.FreeMoveHandle(position, size, Vector3.zero, Handles.SphereHandleCap);
            if (!EditorGUI.EndChangeCheck()) return;
            var ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
            if (!SplineRayHit.ProjectRay(spline, ray, 16, out var percent, out _)) return;
            var serialized = SceneObject();
            serialized.FindProperty(StartPositionField).doubleValue = follower.ClipPercent(percent);
            serialized.ApplyModifiedProperties();
            Repaint();
        }
    }
}
