using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UniSplines.Editor
{
    public static class SceneSplines
    {
        static readonly List<GameObject> Roots = new List<GameObject>();

        public static void Collect<T>(List<T> results) where T : Component
        {
            results.Clear();
            var scratch = new List<T>();
            for (var s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                scene.GetRootGameObjects(Roots);
                for (var r = 0; r < Roots.Count; r++)
                {
                    Roots[r].GetComponentsInChildren(true, scratch);
                    results.AddRange(scratch);
                }
            }
            Roots.Clear();
        }

        public static int Rebuild(List<SplineContainer> containers, List<SplineConsumer> users)
        {
            var rebuilt = 0;
            for (var i = 0; i < containers.Count; i++)
            {
                if (containers[i] == null) continue;
                containers[i].RebuildImmediate();
                rebuilt++;
            }
            for (var i = 0; i < users.Count; i++)
            {
                if (users[i] == null) continue;
                users[i].RebuildImmediate();
                rebuilt++;
            }
            return rebuilt;
        }

        public static int UpdateAll()
        {
            var containers = new List<SplineContainer>();
            var users = new List<SplineConsumer>();
            Collect(containers);
            Collect(users);
            var rebuilt = Rebuild(containers, users);
            SceneView.RepaintAll();
            return rebuilt;
        }

        [MenuItem("Tools/UniSplines/Update All Splines")]
        static void UpdateAllMenu()
        {
            UpdateAll();
        }
    }
}
