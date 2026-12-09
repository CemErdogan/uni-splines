using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines.Tests
{
    public class MeshBakeTests
    {
        const string Folder = "Assets/UniSplinesMeshBakeTests";

        readonly List<Object> _objects = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(Folder);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
            AssetDatabase.DeleteAsset(Folder);
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        SplineContainer Spline(float z = 0f)
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, z)), new ControlPoint(new float3(3f, 1f, z)), new ControlPoint(new float3(6f, 0f, z + 2f)) }, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        SplineTube Tube(SplineContainer spline, string name = "Tube")
        {
            var tube = Create(name).AddComponent<SplineTube>();
            tube.Spline = spline;
            tube.RebuildImmediate();
            return tube;
        }

        static string PathFor(SplineMeshGenerator generator, BakeFormat format)
        {
            var paths = new List<string>();
            MeshBaker.DefaultPaths(Folder, new List<SplineMeshGenerator> { generator }, format, paths);
            return paths[0];
        }

        static Mesh Bake(SplineMeshGenerator generator, BakeOptions options, string path)
        {
            var meshes = MeshBaker.Bake(new List<SplineMeshGenerator> { generator }, options, new List<string> { path });
            return meshes.Count > 0 ? meshes[0] : null;
        }

        [Test]
        public void ObjTextForASmallMesh()
        {
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0.5f), new Vector3(1f, 1f, -0.25f) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, new Vector3(1f, 0f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.125f) };
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 2, 1 }, 0);
            mesh.SetTriangles(new[] { 1, 2, 3 }, 1);
            var text = ObjWriter.Write(mesh, "My Mesh", null);
            Object.DestroyImmediate(mesh);
            var expected = "# UniSplines\no My_Mesh\n" +
                           "v 0 0 0\nv -1 0 0\nv 0 1 0.5\nv -1 1 -0.25\n" +
                           "vt 0 0\nvt 1 0\nvt 0 1\nvt 0.5 0.125\n" +
                           "vn 0 0 -1\nvn 0 0 -1\nvn 0 0 -1\nvn -1 0 0\n" +
                           "usemtl My_Mesh_0\nf 1/1/1 2/2/2 3/3/3\n" +
                           "usemtl My_Mesh_1\nf 2/2/2 4/4/4 3/3/3\n";
            Assert.That(text, Is.EqualTo(expected));
        }

        [Test]
        public void ObjUsesInvariantCulture()
        {
            var culture = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                var mesh = new Mesh { vertices = new[] { new Vector3(1.5f, 0f, 0f), Vector3.zero, Vector3.up }, triangles = new[] { 0, 1, 2 } };
                var text = ObjWriter.Write(mesh, "m", null);
                Object.DestroyImmediate(mesh);
                Assert.That(text, Does.Contain("v -1.5 0 0"));
                Assert.That(text, Does.Contain("f 1 3 2"));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Test]
        public void InfoLineDescribesTheMesh()
        {
            Assert.That(MeshInfo.Describe(70000, 1234, 1, IndexFormat.UInt32), Is.EqualTo("70,000 vertices, 1,234 triangles, 32-bit indices"));
            Assert.That(MeshInfo.Describe(12, 8, 3, IndexFormat.UInt16), Is.EqualTo("12 vertices, 8 triangles, 16-bit indices, 3 sub-meshes"));
            Assert.That(MeshInfo.Unreadable(0, "x"), Is.Null);
            Assert.That(MeshInfo.Unreadable(3, "Rock"), Does.Contain("'Rock'").And.Contain("2 more").And.Contain("Read/Write"));
        }

        [Test]
        public void MeshInspectorDerivesFromTheUserInspector()
        {
            var tube = Tube(Spline());
            var editor = UnityEditor.Editor.CreateEditor(tube);
            Assert.That(editor, Is.InstanceOf<SplineMeshGeneratorEditor>());
            Assert.That(editor, Is.InstanceOf<SplineConsumerEditor>());
            Object.DestroyImmediate(editor);
        }

        [Test]
        public void BakeToMeshAssetReplacesTheGeneratorMesh([Values] bool permanent)
        {
            var spline = Spline();
            var tube = Tube(spline);
            var gameObject = tube.gameObject;
            var collider = gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = tube.Mesh;
            var vertexCount = tube.VertexCount;
            var path = PathFor(tube, BakeFormat.MeshAsset);
            var options = new BakeOptions { Format = BakeFormat.MeshAsset, GenerateLightmapUVs = true, MakeStatic = true, Permanent = permanent };
            var mesh = Bake(tube, options, path);
            Assert.That(mesh, Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<Mesh>(path), Is.SameAs(mesh));
            Assert.That(mesh.vertexCount, Is.GreaterThanOrEqualTo(vertexCount));
            Assert.That(mesh.uv2.Length, Is.EqualTo(mesh.vertexCount));
            Assert.That(gameObject.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            Assert.That(collider.sharedMesh, Is.SameAs(mesh));
            Assert.That(gameObject.isStatic, Is.True);
            if (permanent) Assert.That(gameObject.GetComponent<SplineTube>() == null, Is.True);
            else Assert.That(tube.enabled, Is.False);
            Assert.That(spline != null, Is.True);
        }

        [Test]
        public void PermanentBakeIsOneUndoStep()
        {
            var spline = Spline();
            var tube = Tube(spline);
            var gameObject = tube.gameObject;
            Undo.IncrementCurrentGroup();
            Bake(tube, new BakeOptions { Format = BakeFormat.Scene, Permanent = true, RemoveSpline = true, MakeStatic = true }, null);
            Assert.That(gameObject.GetComponent<SplineTube>() == null, Is.True);
            Assert.That(spline == null, Is.True);
            Undo.PerformUndo();
            Assert.That(gameObject.GetComponent<SplineTube>() != null, Is.True);
            Assert.That(gameObject.isStatic, Is.False);
            var restored = Object.FindObjectsByType<SplineContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var found = false;
            for (var i = 0; i < restored.Length; i++) found |= restored[i].gameObject.name == "Spline";
            Assert.That(found, Is.True);
        }

        [Test]
        public void SceneBakeKeepsTheMeshInTheScene()
        {
            var tube = Tube(Spline());
            var mesh = Bake(tube, new BakeOptions { Format = BakeFormat.Scene }, null);
            _objects.Add(mesh);
            Assert.That(EditorUtility.IsPersistent(mesh), Is.False);
            Assert.That(mesh.hideFlags, Is.EqualTo(HideFlags.None));
            Assert.That(tube.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            Assert.That(AssetDatabase.IsValidFolder(Folder), Is.False);
        }

        [Test]
        public void ObjBakeWritesAndImportsTheFile()
        {
            var tube = Tube(Spline());
            var path = PathFor(tube, BakeFormat.Obj);
            var mesh = Bake(tube, new BakeOptions { Format = BakeFormat.Obj }, path);
            Assert.That(File.Exists(path), Is.True);
            Assert.That(path, Does.EndWith(".obj"));
            Assert.That(mesh, Is.Not.Null);
            Assert.That(EditorUtility.IsPersistent(mesh), Is.True);
            Assert.That(tube.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
        }

        [Test]
        public void ObjBakeKeepsSubMeshesAndLightmapUVs()
        {
            var loft = Create("Loft").AddComponent<SplineLoft>();
            loft.Spline = Spline();
            var rail = Spline(3f);
            var third = Spline(6f);
            loft.AddRail(rail);
            loft.AddRail(third);
            loft.SeparateMaterialIds = true;
            loft.RebuildImmediate();
            var vertexCount = loft.VertexCount;
            var path = PathFor(loft, BakeFormat.Obj);
            var mesh = Bake(loft, new BakeOptions { Format = BakeFormat.Obj, GenerateLightmapUVs = true }, path);
            Debug.Log($"[accuracy] obj-import vertices {mesh.vertexCount} of {vertexCount}, sub-meshes {mesh.subMeshCount}, uv2 {mesh.uv2.Length}");
            Assert.That(mesh.subMeshCount, Is.EqualTo(2));
            Assert.That(mesh.vertexCount, Is.GreaterThanOrEqualTo(vertexCount));
            Assert.That(mesh.uv2.Length, Is.EqualTo(mesh.vertexCount));
            Assert.That(loft.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
        }

        [Test]
        public void BatchPathsStayUniqueForSameNamedGenerators()
        {
            var generators = new List<SplineMeshGenerator> { Tube(Spline(), "Same"), Tube(Spline(), "Same") };
            var paths = new List<string>();
            MeshBaker.DefaultPaths(Folder, generators, BakeFormat.MeshAsset, paths);
            Assert.That(paths[0], Is.Not.EqualTo(paths[1]));
            var meshes = MeshBaker.Bake(generators, new BakeOptions { Format = BakeFormat.MeshAsset }, paths);
            Assert.That(meshes.Count, Is.EqualTo(2));
            Assert.That(AssetDatabase.LoadAssetAtPath<Mesh>(paths[0]), Is.SameAs(meshes[0]));
            Assert.That(AssetDatabase.LoadAssetAtPath<Mesh>(paths[1]), Is.SameAs(meshes[1]));
            MeshBaker.DefaultPaths(Folder, generators, BakeFormat.MeshAsset, paths);
            Assert.That(File.Exists(paths[0]) || File.Exists(paths[1]), Is.False);
        }

        [Test]
        public void JunctionNodesKeepTheSpline()
        {
            var spline = Spline();
            var other = Spline();
            var node = Create("Node").AddComponent<SplineNode>();
            node.AddConnection(spline, 0);
            node.AddConnection(other, 0);
            var tube = Tube(spline);
            Bake(tube, new BakeOptions { Format = BakeFormat.Scene, RemoveSpline = true, Permanent = true }, null);
            Assert.That(spline != null, Is.True);
        }

        [Test]
        public void RemoveSplineOnlyWhenNothingElseUsesIt()
        {
            var shared = Spline();
            var first = Tube(shared, "First");
            var second = Tube(shared, "Second");
            Bake(first, new BakeOptions { Format = BakeFormat.Scene, RemoveSpline = true }, null);
            Assert.That(shared != null, Is.True, "the second tube still uses it");
            var both = new List<SplineMeshGenerator> { second };
            MeshBaker.Bake(both, new BakeOptions { Format = BakeFormat.Scene, RemoveSpline = true, Permanent = true }, new List<string> { null });
            Assert.That(shared == null, Is.False, "the disabled first tube still references it");
            var rail = Spline();
            var loft = Create("Loft").AddComponent<SplineLoft>();
            loft.Spline = Spline();
            loft.AddRail(rail);
            var third = Tube(rail, "Third");
            Bake(third, new BakeOptions { Format = BakeFormat.Scene, RemoveSpline = true }, null);
            Assert.That(rail != null, Is.True, "a loft rail counts as a use");
        }

        [Test]
        public void MassBakeRemovesASharedSplineAfterTheWholeBatch()
        {
            var shared = Spline();
            var generators = new List<SplineMeshGenerator> { Tube(shared, "A"), Tube(shared, "B") };
            MeshBaker.Bake(generators, new BakeOptions { Format = BakeFormat.Scene, RemoveSpline = true, Permanent = true }, new List<string> { null, null });
            Assert.That(shared == null, Is.True);
        }

        [Test]
        public void RemoveSplineKeepsASplineUsedByAGeneratorThatDidNotBake()
        {
            var shared = Spline();
            var tube = Tube(shared);
            var loft = Create("Empty Loft").AddComponent<SplineLoft>();
            loft.Spline = shared;
            loft.RebuildImmediate();
            var generators = new List<SplineMeshGenerator> { tube, loft };
            var meshes = MeshBaker.Bake(generators, new BakeOptions { Format = BakeFormat.Scene, RemoveSpline = true, Permanent = true }, new List<string> { null, null });
            Assert.That(meshes.Count, Is.EqualTo(1));
            Assert.That(shared != null, Is.True);
        }

        [Test]
        public void SelectionModes()
        {
            var a = Tube(Spline(), "A");
            var b = Tube(Spline(), "B");
            var c = Tube(Spline(), "C");
            var available = new List<SplineMeshGenerator> { a, b, c };
            var chosen = new List<SplineMeshGenerator> { b };
            var output = new List<SplineMeshGenerator>();
            MeshBaker.Select(BakeSelection.All, available, chosen, output);
            Assert.That(output, Is.EqualTo(available));
            MeshBaker.Select(BakeSelection.Selected, available, chosen, output);
            Assert.That(output, Is.EqualTo(new[] { b }));
            MeshBaker.Select(BakeSelection.AllExcluding, available, chosen, output);
            Assert.That(output, Is.EqualTo(new[] { a, c }));
            var found = new List<SplineMeshGenerator>();
            MeshBaker.FindInOpenScenes(found);
            Assert.That(found.Contains(a) && found.Contains(b) && found.Contains(c), Is.True);
        }
    }
}
