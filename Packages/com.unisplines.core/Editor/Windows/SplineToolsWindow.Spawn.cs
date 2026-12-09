using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineToolsWindow
    {
        [SerializeField] SpawnSettings _spawnSettings = new SpawnSettings();
        [SerializeField] List<GameObject> _prefabs = new List<GameObject>();
        [SerializeField] Transform _spawnParent;
        [SerializeField] List<GameObject> _spawnBatch = new List<GameObject>();

        void DrawSpawn()
        {
            if (!RequireSplines(true)) return;
            var container = _selected[0];
            EditorGUILayout.LabelField("Prefabs", EditorStyles.boldLabel);
            var remove = -1;
            for (var i = 0; i < _prefabs.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                _prefabs[i] = (GameObject)EditorGUILayout.ObjectField("Prefab " + i, _prefabs[i], typeof(GameObject), false);
                if (GUILayout.Button("Remove", GUILayout.Width(64f))) remove = i;
                EditorGUILayout.EndHorizontal();
            }
            if (remove >= 0) _prefabs.RemoveAt(remove);
            if (GUILayout.Button("Add Prefab")) _prefabs.Add(null);
            _spawnSettings.Order = (SpawnOrder)EditorGUILayout.EnumPopup("Order", _spawnSettings.Order);
            if (_spawnSettings.Order == SpawnOrder.Random) _spawnSettings.Seed = (uint)math.max(1, EditorGUILayout.IntField("Seed", (int)_spawnSettings.Seed));
            _spawnSettings.Distribution = (SpawnDistribution)EditorGUILayout.EnumPopup("Distribution", _spawnSettings.Distribution);
            if (_spawnSettings.Distribution == SpawnDistribution.Count) _spawnSettings.Count = math.clamp(EditorGUILayout.IntField("Count", _spawnSettings.Count), 0, SpawnLayout.MaxInstances);
            else _spawnSettings.Spacing = math.max(0.001f, EditorGUILayout.FloatField("Spacing", _spawnSettings.Spacing));
            _spawnSettings.Alignment = (SpawnAlignment)EditorGUILayout.EnumPopup("Alignment", _spawnSettings.Alignment);
            _spawnSettings.PositionMin = EditorGUILayout.Vector3Field("Offset Min", _spawnSettings.PositionMin);
            _spawnSettings.PositionMax = EditorGUILayout.Vector3Field("Offset Max", _spawnSettings.PositionMax);
            _spawnSettings.RotationMin = EditorGUILayout.Vector3Field("Rotation Min", _spawnSettings.RotationMin);
            _spawnSettings.RotationMax = EditorGUILayout.Vector3Field("Rotation Max", _spawnSettings.RotationMax);
            _spawnSettings.UniformScale = EditorGUILayout.Toggle("Uniform Scale", _spawnSettings.UniformScale);
            _spawnSettings.ScaleMin = EditorGUILayout.Vector3Field("Scale Min", _spawnSettings.ScaleMin);
            _spawnSettings.ScaleMax = EditorGUILayout.Vector3Field("Scale Max", _spawnSettings.ScaleMax);
            _spawnParent = (Transform)EditorGUILayout.ObjectField("Parent", _spawnParent, typeof(Transform), true);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn"))
            {
                _spawnBatch.Clear();
                Spawn(container);
            }
            GUI.enabled = BatchAlive();
            if (GUILayout.Button("Respawn")) Spawn(container);
            if (GUILayout.Button("Delete Batch"))
            {
                var group = SplineUndo.BeginGroup("Delete Spawned Objects");
                ObjectSpawner.Clear(_spawnBatch);
                SplineUndo.EndGroup(group);
            }
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
        }

        void Spawn(SplineContainer container)
        {
            ObjectSpawner.Spawn(container, _prefabs, _spawnParent, _spawnSettings, _spawnBatch);
            _status = "Spawned " + _spawnBatch.Count + " objects.";
        }

        bool BatchAlive()
        {
            for (var i = 0; i < _spawnBatch.Count; i++)
            {
                if (_spawnBatch[i] != null) return true;
            }
            return false;
        }
    }
}
