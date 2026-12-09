using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public abstract class SplinePlacementEditor : SplineConsumerEditor
    {
        internal const string SpawnMethodField = "_spawnMethod";
        internal const string CountField = "_count";
        internal const string PositioningField = "_positioning";
        internal const string UniformField = "_uniform";
        internal const string EvaluateOffsetField = "_evaluateOffset";
        internal const string MinDistanceField = "_minObjectDistance";
        internal const string MaxDistanceField = "_maxObjectDistance";
        internal const string SeedField = "_seed";
        internal const string OffsetField = "_offset";
        internal const string RandomizeOffsetField = "_randomizeOffset";
        internal const string MinOffsetField = "_minOffset";
        internal const string MaxOffsetField = "_maxOffset";
        internal const string RotationField = "_rotation";
        internal const string RandomizeRotationField = "_randomizeRotation";
        internal const string MinRotationField = "_minRotation";
        internal const string MaxRotationField = "_maxRotation";
        internal const string ScaleField = "_scale";
        internal const string RandomizeScaleField = "_randomizeScale";
        internal const string MinScaleField = "_minScale";
        internal const string MaxScaleField = "_maxScale";
        internal const string UniformScaleField = "_uniformScale";
        internal const string ApplyRotationField = "_applyRotation";
        internal const string ApplyScaleField = "_applyScale";
        internal const string ShellOffsetField = "_shellOffset";
        internal const string RotateByOffsetField = "_rotateByOffset";
        internal const string OffsetRuleField = "_offsetRule";
        internal const string RotationRuleField = "_rotationRule";
        internal const string ScaleRuleField = "_scaleRule";

        internal static readonly string[] PlacementFields =
        {
            SpawnMethodField, CountField, PositioningField, UniformField, EvaluateOffsetField, MinDistanceField, MaxDistanceField, SeedField,
            OffsetField, RandomizeOffsetField, MinOffsetField, MaxOffsetField, RotationField, RandomizeRotationField, MinRotationField, MaxRotationField,
            ScaleField, RandomizeScaleField, MinScaleField, MaxScaleField, UniformScaleField, ApplyRotationField, ApplyScaleField, ShellOffsetField,
            RotateByOffsetField, OffsetRuleField, RotationRuleField, ScaleRuleField
        };

        static readonly string[] RuleFields = { OffsetRuleField, RotationRuleField, ScaleRuleField };
        static readonly string[] RuleLabels = { "Offset Rule", "Rotation Rule", "Scale Rule" };

        static bool _placementOpen = true;
        static bool _transformOpen = true;
        static bool _rulesOpen;
        static bool _chooseFolder;

        readonly UnityEditor.Editor[] _ruleEditors = new UnityEditor.Editor[3];
        int _pendingSlot = -1;
        bool _pendingSpiral;

        protected virtual void OnDisable()
        {
            for (var i = 0; i < _ruleEditors.Length; i++)
            {
                if (_ruleEditors[i] != null) DestroyImmediate(_ruleEditors[i]);
                _ruleEditors[i] = null;
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            DrawPlacementComponent();
            DrawPlacementSection();
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
            DrawRuleEditors();
            AfterApply();
            CreatePendingRule();
        }

        protected abstract void DrawPlacementComponent();

        protected virtual void AfterApply()
        {
        }

        protected SerializedProperty Find(string path)
        {
            return serializedObject.FindProperty(path);
        }

        void DrawPlacementSection()
        {
            _placementOpen = EditorGUILayout.Foldout(_placementOpen, "Placement", true);
            if (_placementOpen)
            {
                EditorGUI.indentLevel++;
                var method = Find(SpawnMethodField);
                EditorGUILayout.PropertyField(method);
                if (method.hasMultipleDifferentValues || (SpawnMethod)method.enumValueIndex == SpawnMethod.Count) EditorGUILayout.PropertyField(Find(CountField));
                var positioning = Find(PositioningField);
                EditorGUILayout.PropertyField(positioning);
                if (positioning.hasMultipleDifferentValues || (Positioning)positioning.enumValueIndex == Positioning.Clip)
                {
                    EditorGUILayout.PropertyField(Find(MinDistanceField), new GUIContent("Min Distance", "Minimum distance between objects along the clip."));
                    EditorGUILayout.PropertyField(Find(MaxDistanceField), new GUIContent("Max Distance", "Maximum distance between objects along the clip."));
                }
                EditorGUILayout.PropertyField(Find(UniformField), new GUIContent("Uniform Spacing"));
                InspectorGUI.PercentSlider("Evaluate Offset", Find(EvaluateOffsetField));
                EditorGUILayout.PropertyField(Find(SeedField));
                EditorGUI.indentLevel--;
            }
            _transformOpen = EditorGUILayout.Foldout(_transformOpen, "Offset, Rotation, Scale", true);
            if (_transformOpen)
            {
                EditorGUI.indentLevel++;
                DrawRandomized(OffsetField, RandomizeOffsetField, MinOffsetField, MaxOffsetField, "Offset");
                EditorGUILayout.PropertyField(Find(ShellOffsetField));
                EditorGUILayout.PropertyField(Find(RotateByOffsetField));
                EditorGUILayout.PropertyField(Find(ApplyRotationField));
                DrawRandomized(RotationField, RandomizeRotationField, MinRotationField, MaxRotationField, "Rotation");
                EditorGUILayout.PropertyField(Find(ApplyScaleField));
                var randomScale = DrawRandomized(ScaleField, RandomizeScaleField, MinScaleField, MaxScaleField, "Scale");
                if (randomScale) EditorGUILayout.PropertyField(Find(UniformScaleField));
                EditorGUI.indentLevel--;
            }
            _rulesOpen = EditorGUILayout.Foldout(_rulesOpen, "Rules", true);
            if (!_rulesOpen) return;
            EditorGUI.indentLevel++;
            _chooseFolder = EditorGUILayout.Toggle(new GUIContent("Ask For Folder", "Off: new rule assets go next to the scene."), _chooseFolder);
            for (var slot = 0; slot < RuleFields.Length; slot++) DrawRuleSlot(slot);
            EditorGUI.indentLevel--;
        }

        bool DrawRandomized(string value, string randomize, string min, string max, string label)
        {
            var toggle = Find(randomize);
            EditorGUILayout.PropertyField(toggle, new GUIContent("Random " + label, "Pick each object's " + label.ToLowerInvariant() + " between a minimum and a maximum."));
            var mixed = toggle.hasMultipleDifferentValues;
            var ranged = toggle.boolValue;
            if (mixed || !ranged) EditorGUILayout.PropertyField(Find(value), new GUIContent(label), true);
            if (mixed || ranged)
            {
                EditorGUILayout.PropertyField(Find(min), new GUIContent("Min " + label), true);
                EditorGUILayout.PropertyField(Find(max), new GUIContent("Max " + label), true);
            }
            return mixed || ranged;
        }

        void DrawRuleSlot(int slot)
        {
            var rule = Find(RuleFields[slot]);
            EditorGUILayout.PropertyField(rule, new GUIContent(RuleLabels[slot]));
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUI.indentLevel * 15f);
            if (GUILayout.Button("Create Sine Rule")) Queue(slot, false);
            if (GUILayout.Button("Create Spiral Rule")) Queue(slot, true);
            EditorGUILayout.EndHorizontal();
        }

        void Queue(int slot, bool spiral)
        {
            _pendingSlot = slot;
            _pendingSpiral = spiral;
        }

        void DrawRuleEditors()
        {
            if (!_rulesOpen) return;
            var changed = false;
            for (var slot = 0; slot < RuleFields.Length; slot++)
            {
                var rule = Find(RuleFields[slot]);
                var asset = rule.hasMultipleDifferentValues ? null : rule.objectReferenceValue as PlacementRule;
                if (asset == null) continue;
                UnityEditor.Editor.CreateCachedEditor(asset, null, ref _ruleEditors[slot]);
                EditorGUILayout.LabelField(RuleLabels[slot] + ": " + asset.name, EditorStyles.boldLabel);
                EditorGUI.indentLevel++;
                EditorGUI.BeginChangeCheck();
                _ruleEditors[slot].OnInspectorGUI();
                if (EditorGUI.EndChangeCheck()) changed = true;
                EditorGUI.indentLevel--;
            }
            if (!changed) return;
            for (var i = 0; i < targets.Length; i++)
            {
                if (targets[i] is SplineConsumer user) user.Rebuild();
            }
        }

        void CreatePendingRule()
        {
            var slot = _pendingSlot;
            if (slot < 0) return;
            _pendingSlot = -1;
            var folder = RuleAssets.DefaultFolder(((Component)target).gameObject.scene.path);
            if (_chooseFolder)
            {
                var chosen = EditorUtility.SaveFolderPanel("Folder for the new rule", folder, "");
                if (string.IsNullOrEmpty(chosen)) GUIUtility.ExitGUI();
                folder = RuleAssets.ProjectRelative(chosen, Application.dataPath);
                if (folder == null)
                {
                    EditorUtility.DisplayDialog("Rule not created", "Choose a folder inside the Assets folder.", "OK");
                    GUIUtility.ExitGUI();
                }
            }
            PlacementRule asset = _pendingSpiral ? RuleAssets.Create<SpiralRule>(folder, "SpiralRule") : RuleAssets.Create<SineRule>(folder, "SineRule");
            if (asset != null)
            {
                serializedObject.Update();
                Find(RuleFields[slot]).objectReferenceValue = asset;
                serializedObject.ApplyModifiedProperties();
                EditorGUIUtility.PingObject(asset);
            }
            GUIUtility.ExitGUI();
        }
    }
}
