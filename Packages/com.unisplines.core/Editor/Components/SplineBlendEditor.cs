using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineBlend))]
    [CanEditMultipleObjects]
    public sealed class SplineBlendEditor : UnityEditor.Editor
    {
        internal const string ChannelsField = "_channels";
        internal const string CycleField = "_cycle";
        internal const string CycleWrapField = "_cycleWrap";
        internal const string CycleUpdateModeField = "_cycleUpdateMode";
        internal const string CycleDurationField = "_cycleDuration";

        internal static readonly string[] Fields = { ChannelsField, CycleField, CycleWrapField, CycleUpdateModeField, CycleDurationField };

        internal const string NameField = "_name";
        internal const string PointsField = "_points";
        internal const string WeightField = "_weight";
        internal const string InterpolationField = "_interpolation";
        internal const string CurveField = "_curve";

        internal static readonly string[] ChannelFields = { NameField, PointsField, WeightField, InterpolationField, CurveField };

        enum MorphAction
        {
            None,
            Add,
            Record,
            Remove,
            Edit
        }

        static bool _cycleOpen = true;

        int _selected;
        MorphAction _action;

        SplineBlend Morph => target as SplineBlend;

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        public override void OnInspectorGUI()
        {
            if (Morph == null) return;
            serializedObject.Update();
            if (targets.Length == 1) DrawChannels();
            else EditorGUILayout.HelpBox("Channels are edited one object at a time.", MessageType.None);
            DrawCycle();
            if (serializedObject.ApplyModifiedProperties()) ApplyAll();
            RunAction();
            if (Application.isPlaying && targets.Length == 1) DrawScrub();
        }

        void DrawChannels()
        {
            EditorGUILayout.LabelField("Channels", EditorStyles.boldLabel);
            var channels = serializedObject.FindProperty(ChannelsField);
            if (channels.arraySize == 0) EditorGUILayout.HelpBox("Add a channel to capture the current points as the base shape.", MessageType.Info);
            _selected = Mathf.Clamp(_selected, 0, Mathf.Max(0, channels.arraySize - 1));
            for (var i = 0; i < channels.arraySize; i++) DrawChannel(channels.GetArrayElementAtIndex(i), i);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Add Channel", "New channel from the spline's current points."))) _action = MorphAction.Add;
            using (new EditorGUI.DisabledScope(channels.arraySize == 0))
            {
                if (GUILayout.Button(new GUIContent("Record", "Overwrite the selected channel with the spline's current points."))) _action = MorphAction.Record;
                if (GUILayout.Button(new GUIContent("Edit", "Show only the selected channel so its shape can be edited, then Record."))) _action = MorphAction.Edit;
                if (GUILayout.Button("Remove")) _action = MorphAction.Remove;
            }
            EditorGUILayout.EndHorizontal();
        }

        void DrawChannel(SerializedProperty channel, int index)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            var selected = GUILayout.Toggle(_selected == index, GUIContent.none, EditorStyles.radioButton, GUILayout.Width(18f));
            if (selected) _selected = index;
            EditorGUILayout.PropertyField(channel.FindPropertyRelative(NameField), GUIContent.none);
            EditorGUILayout.LabelField(index == 0 ? "Base" : "Channel " + index, GUILayout.Width(70f));
            EditorGUILayout.EndHorizontal();
            using (new EditorGUI.DisabledScope(index == 0))
            {
                EditorGUILayout.Slider(channel.FindPropertyRelative(WeightField), 0f, 1f, "Weight");
            }
            EditorGUILayout.PropertyField(channel.FindPropertyRelative(InterpolationField));
            EditorGUILayout.PropertyField(channel.FindPropertyRelative(CurveField), new GUIContent("Remap Curve"));
            var count = channel.FindPropertyRelative(PointsField).arraySize;
            EditorGUILayout.LabelField("Points", count.ToString());
            if (MorphWeights.Mismatch(Morph, index))
            {
                var expected = Morph.Spline != null ? Morph.Spline.PointCount : 0;
                EditorGUILayout.HelpBox("This channel has " + count + " points, the spline has " + expected + ". It is skipped until you Record it again.", MessageType.Warning);
            }
            EditorGUILayout.EndVertical();
        }

        void DrawCycle()
        {
            _cycleOpen = EditorGUILayout.Foldout(_cycleOpen, "Cycle", true);
            if (!_cycleOpen) return;
            EditorGUI.indentLevel++;
            var cycle = serializedObject.FindProperty(CycleField);
            EditorGUILayout.PropertyField(cycle);
            if (cycle.boolValue || cycle.hasMultipleDifferentValues)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty(CycleWrapField), new GUIContent("Wrap"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty(CycleUpdateModeField), new GUIContent("Update Mode"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty(CycleDurationField), new GUIContent("Duration"));
            }
            EditorGUI.indentLevel--;
        }

        void DrawScrub()
        {
            var morph = Morph;
            var span = morph.CycleWrap == CycleWrap.PingPong ? 2f * morph.CycleDuration : morph.CycleDuration;
            EditorGUI.BeginChangeCheck();
            var time = EditorGUILayout.Slider("Cycle Time", Mathf.Min(morph.CycleTime, span), 0f, span);
            if (EditorGUI.EndChangeCheck()) morph.CycleTime = time;
        }

        void ApplyAll()
        {
            for (var i = 0; i < targets.Length; i++)
            {
                if (targets[i] is SplineBlend morph) morph.Apply();
            }
            SceneView.RepaintAll();
        }

        void RunAction()
        {
            var action = _action;
            if (action == MorphAction.None) return;
            _action = MorphAction.None;
            var morph = Morph;
            var spline = morph.Spline;
            SplineUndo.Record(new Object[] { morph, spline }, action + " Blend Channel");
            switch (action)
            {
                case MorphAction.Add:
                    _selected = morph.AddChannel(morph.ChannelCount == 0 ? "Base" : "Channel " + morph.ChannelCount);
                    break;
                case MorphAction.Record:
                    morph.RecordChannel(_selected);
                    break;
                case MorphAction.Remove:
                    morph.RemoveChannel(_selected);
                    _selected = Mathf.Max(0, _selected - 1);
                    break;
                case MorphAction.Edit:
                    MorphWeights.ShowOnly(morph, _selected);
                    morph.Apply();
                    break;
            }
            EditorUtility.SetDirty(morph);
            SplineUndo.Finish(spline);
            serializedObject.Update();
            SceneView.RepaintAll();
        }
    }
}
