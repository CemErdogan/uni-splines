using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class PresetLibrary
    {
        public static SplinePreset Save(SplineContainer container, string folder, string name)
        {
            if (container == null || !EnsureFolder(folder)) return null;
            var preset = ScriptableObject.CreateInstance<SplinePreset>();
            var points = new ControlPoint[container.PointCount];
            container.GetPoints(points, SplineSpace.Local);
            preset.Points = points;
            preset.Type = container.Type;
            preset.Closed = container.Closed;
            var path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + (string.IsNullOrEmpty(name) ? "Spline Preset" : name) + ".asset");
            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();
            return preset;
        }

        public static void Apply(SplinePreset preset, SplineContainer container)
        {
            if (preset == null || container == null) return;
            SplineUndo.Record(container, "Use Spline Preset");
            container.Type = preset.Type;
            container.SetPoints(preset.Points, SplineSpace.Local);
            container.Closed = preset.Closed;
            SplineUndo.Finish(container);
        }

        public static void Delete(SplinePreset preset)
        {
            if (preset == null) return;
            var path = AssetDatabase.GetAssetPath(preset);
            if (!string.IsNullOrEmpty(path)) AssetDatabase.DeleteAsset(path);
        }

        public static void Find(string folder, List<SplinePreset> results)
        {
            results.Clear();
            if (!AssetDatabase.IsValidFolder(folder)) return;
            var guids = AssetDatabase.FindAssets("t:" + nameof(SplinePreset), new[] { folder });
            for (var i = 0; i < guids.Length; i++)
            {
                var preset = AssetDatabase.LoadAssetAtPath<SplinePreset>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (preset != null) results.Add(preset);
            }
        }

        public static bool EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !(folder == "Assets" || folder.StartsWith("Assets/"))) return false;
            if (AssetDatabase.IsValidFolder(folder)) return true;
            var slash = folder.LastIndexOf('/');
            var parent = folder.Substring(0, slash);
            if (!EnsureFolder(parent)) return false;
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
            return AssetDatabase.IsValidFolder(folder);
        }
    }
}
