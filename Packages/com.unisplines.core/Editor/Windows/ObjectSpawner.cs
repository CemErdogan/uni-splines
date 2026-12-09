using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class ObjectSpawner
    {
        static readonly List<SpawnPose> Poses = new List<SpawnPose>();

        public static void Spawn(SplineContainer spline, IReadOnlyList<GameObject> prefabs, Transform parent, SpawnSettings settings, List<GameObject> batch)
        {
            if (spline == null || prefabs == null || prefabs.Count == 0) return;
            var group = SplineUndo.BeginGroup("Spawn Objects On Spline");
            Clear(batch);
            SpawnLayout.Compute(spline.Native, settings, prefabs.Count, Poses);
            var scene = parent != null ? parent.gameObject.scene : spline.gameObject.scene;
            for (var i = 0; i < Poses.Count; i++)
            {
                var pose = Poses[i];
                var prefab = prefabs[pose.Prefab];
                if (prefab == null) continue;
                var instance = Instantiate(prefab, scene);
                if (instance == null) continue;
                var transform = instance.transform;
                if (parent != null) transform.SetParent(parent, false);
                transform.SetPositionAndRotation(pose.Position, pose.Rotation);
                transform.localScale = Vector3.Scale(prefab.transform.localScale, pose.Scale);
                Undo.RegisterCreatedObjectUndo(instance, "Spawn Objects On Spline");
                batch.Add(instance);
            }
            SplineUndo.MarkSceneDirty(spline.gameObject);
            SplineUndo.EndGroup(group);
        }

        public static void Clear(List<GameObject> batch)
        {
            for (var i = 0; i < batch.Count; i++)
            {
                if (batch[i] != null) Undo.DestroyObjectImmediate(batch[i]);
            }
            batch.Clear();
        }

        static GameObject Instantiate(GameObject prefab, UnityEngine.SceneManagement.Scene scene)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(prefab)) return PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            var instance = Object.Instantiate(prefab);
            instance.name = prefab.name;
            return instance;
        }
    }
}
