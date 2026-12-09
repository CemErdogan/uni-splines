using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class MeshBaker
    {
        public const string UndoName = "Bake Spline Mesh";

        public static string Extension(BakeFormat format)
        {
            return format == BakeFormat.Obj ? "obj" : "asset";
        }

        public static void DefaultPaths(string folder, IReadOnlyList<SplineMeshGenerator> generators, BakeFormat format, List<string> output)
        {
            output.Clear();
            folder = folder.TrimEnd('/');
            var valid = AssetDatabase.IsValidFolder(folder);
            for (var i = 0; i < generators.Count; i++)
            {
                var name = generators[i] != null ? generators[i].gameObject.name : "Spline Mesh";
                var path = folder + "/" + name + "." + Extension(format);
                var suffix = 1;
                while (output.Contains(path) || (valid && File.Exists(path)))
                {
                    path = folder + "/" + name + " " + suffix + "." + Extension(format);
                    suffix++;
                }
                output.Add(path);
            }
        }

        public static List<Mesh> Bake(IReadOnlyList<SplineMeshGenerator> generators, BakeOptions options, IReadOnlyList<string> paths)
        {
            var baked = new List<Mesh>();
            var group = SplineUndo.BeginGroup(UndoName);
            var splines = new List<SplineContainer>();
            var bakedGenerators = new List<SplineMeshGenerator>();
            for (var i = 0; i < generators.Count; i++)
            {
                var generator = generators[i];
                if (generator == null) continue;
                var spline = generator.Spline;
                var mesh = BakeOne(generator, options, paths != null && i < paths.Count ? paths[i] : null);
                if (mesh == null) continue;
                baked.Add(mesh);
                bakedGenerators.Add(generator);
                if (options.RemoveSpline && spline != null && !splines.Contains(spline)) splines.Add(spline);
            }
            for (var i = 0; i < splines.Count; i++)
            {
                if (IsUsedElsewhere(splines[i], bakedGenerators)) continue;
                SplineUndo.DetachNodes(splines[i], UndoName);
                Undo.DestroyObjectImmediate(splines[i]);
            }
            SplineUndo.EndGroup(group);
            return baked;
        }

        static Mesh BakeOne(SplineMeshGenerator generator, BakeOptions options, string path)
        {
            var mesh = generator.Bake();
            if (mesh.vertexCount == 0)
            {
                Object.DestroyImmediate(mesh);
                return null;
            }
            mesh.name = generator.gameObject.name;
            if (options.GenerateLightmapUVs) Unwrapping.GenerateSecondaryUVSet(mesh);
            mesh = Save(mesh, options.Format, path, options.GenerateLightmapUVs);
            var gameObject = generator.gameObject;
            var filter = gameObject.GetComponent<MeshFilter>();
            Undo.RecordObject(filter, UndoName);
            filter.sharedMesh = mesh;
            if (gameObject.TryGetComponent(out MeshCollider collider) && (collider.sharedMesh == null || collider.sharedMesh == generator.Mesh))
            {
                Undo.RecordObject(collider, UndoName);
                collider.sharedMesh = mesh;
            }
            if (options.MakeStatic)
            {
                Undo.RecordObject(gameObject, UndoName);
                gameObject.isStatic = true;
            }
            if (options.Permanent)
            {
                Undo.DestroyObjectImmediate(generator);
            }
            else
            {
                Undo.RecordObject(generator, UndoName);
                generator.enabled = false;
            }
            filter.sharedMesh = mesh;
            SplineUndo.MarkSceneDirty(gameObject);
            return mesh;
        }

        static Mesh Save(Mesh mesh, BakeFormat format, string path, bool lightmapUVs)
        {
            if (format == BakeFormat.Scene || string.IsNullOrEmpty(path)) return mesh;
            if (!PresetLibrary.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/')))
            {
                Debug.LogError("UniSplines: cannot save the baked mesh to '" + path + "'. Choose a folder under Assets.");
                return mesh;
            }
            if (format == BakeFormat.MeshAsset)
            {
                AssetDatabase.CreateAsset(mesh, path);
                AssetDatabase.SaveAssets();
                return mesh;
            }
            var library = Path.ChangeExtension(path, "mtl");
            File.WriteAllText(library, ObjWriter.WriteMaterials(mesh, mesh.name));
            File.WriteAllText(path, ObjWriter.Write(mesh, mesh.name, Path.GetFileName(library)));
            AssetDatabase.ImportAsset(library, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (lightmapUVs && AssetImporter.GetAtPath(path) is ModelImporter importer)
            {
                importer.generateSecondaryUV = true;
                importer.SaveAndReimport();
            }
            var imported = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (imported == null) return mesh;
            Object.DestroyImmediate(mesh);
            return imported;
        }

        public static bool IsUsedElsewhere(SplineContainer spline, IReadOnlyList<SplineMeshGenerator> baked)
        {
            var users = Object.FindObjectsByType<SplineConsumer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (var i = 0; i < users.Length; i++)
            {
                var user = users[i];
                if (user == null || Contains(baked, user)) continue;
                if (user.Spline == spline) return true;
                if (user is SplineSurface surface && surface.ExtrudePath == spline) return true;
                if (user is SplineLoft loft)
                {
                    for (var r = 0; r < loft.RailCount; r++)
                    {
                        if (loft.GetRail(r) == spline) return true;
                    }
                }
            }
            var nodes = Object.FindObjectsByType<SplineNode>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (var i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                if (node.ConnectionCount < 2) continue;
                for (var k = 0; k < node.ConnectionCount; k++)
                {
                    if (node.GetConnection(k).Spline == spline) return true;
                }
            }
            return false;
        }

        static bool Contains(IReadOnlyList<SplineMeshGenerator> list, SplineConsumer user)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], user)) return true;
            }
            return false;
        }

        public static void Select(BakeSelection mode, IReadOnlyList<SplineMeshGenerator> available, IReadOnlyList<SplineMeshGenerator> chosen, List<SplineMeshGenerator> output)
        {
            output.Clear();
            for (var i = 0; i < available.Count; i++)
            {
                var generator = available[i];
                if (generator == null) continue;
                var listed = false;
                for (var k = 0; k < chosen.Count; k++) listed |= ReferenceEquals(chosen[k], generator);
                var include = mode == BakeSelection.All || (mode == BakeSelection.Selected ? listed : !listed);
                if (include) output.Add(generator);
            }
        }

        public static void FindInOpenScenes(List<SplineMeshGenerator> output)
        {
            output.Clear();
            var found = Object.FindObjectsByType<SplineMeshGenerator>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
            for (var i = 0; i < found.Length; i++)
            {
                if (found[i].enabled && !EditorUtility.IsPersistent(found[i])) output.Add(found[i]);
            }
        }
    }
}
