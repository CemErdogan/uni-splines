using System.IO;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class RuleAssets
    {
        public const string RootFolder = "Assets";

        public static string DefaultFolder(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath)) return RootFolder;
            var folder = Path.GetDirectoryName(scenePath);
            return string.IsNullOrEmpty(folder) ? RootFolder : folder.Replace('\\', '/');
        }

        public static string ProjectRelative(string absolute, string dataPath)
        {
            if (string.IsNullOrEmpty(absolute) || string.IsNullOrEmpty(dataPath)) return null;
            absolute = absolute.Replace('\\', '/').TrimEnd('/');
            dataPath = dataPath.Replace('\\', '/').TrimEnd('/');
            if (absolute == dataPath) return RootFolder;
            if (!absolute.StartsWith(dataPath + "/")) return null;
            return RootFolder + absolute.Substring(dataPath.Length);
        }

        public static T Create<T>(string folder, string name) where T : PlacementRule
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            var path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + name + ".asset");
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }
}
