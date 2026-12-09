using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineObjects))]
    [CanEditMultipleObjects]
    public sealed class SplineObjectsEditor : SplinePlacementEditor
    {
        internal const string ObjectMethodField = "_objectMethod";
        internal const string PrefabsField = "_prefabs";
        internal const string IterationField = "_iteration";
        internal const string DelayedSpawnField = "_delayedSpawn";
        internal const string SpawnDelayField = "_spawnDelay";

        internal static readonly string[] Fields = { ObjectMethodField, PrefabsField, IterationField, DelayedSpawnField, SpawnDelayField };

        protected override void DrawPlacementComponent()
        {
            EditorGUILayout.LabelField("Objects", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            var method = Find(ObjectMethodField);
            EditorGUILayout.PropertyField(method);
            if (method.hasMultipleDifferentValues || (ObjectMethod)method.enumValueIndex == ObjectMethod.Instantiate)
            {
                EditorGUILayout.PropertyField(Find(PrefabsField), true);
                EditorGUILayout.PropertyField(Find(IterationField));
                var delayed = Find(DelayedSpawnField);
                EditorGUILayout.PropertyField(delayed);
                if (delayed.boolValue || delayed.hasMultipleDifferentValues) EditorGUILayout.PropertyField(Find(SpawnDelayField));
            }
            EditorGUI.indentLevel--;
        }

        protected override void AfterApply()
        {
            if (targets.Length == 1)
            {
                var objects = (SplineObjects)target;
                var line = objects.ObjectCount.ToString();
                if (objects.PendingSpawns > 0) line += " (" + objects.PendingSpawns + " pending)";
                EditorGUILayout.LabelField("Objects", line);
            }
            if (!GUILayout.Button("Respawn")) return;
            for (var i = 0; i < targets.Length; i++)
            {
                if (targets[i] is SplineObjects objects) objects.Respawn();
            }
            InspectorGUI.Finish(targets);
        }
    }
}
