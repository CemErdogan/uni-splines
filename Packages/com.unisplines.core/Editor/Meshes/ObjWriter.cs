using System.Globalization;
using System.Text;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class ObjWriter
    {
        public static string Write(Mesh mesh, string name, string materialLibrary)
        {
            var text = new StringBuilder();
            text.Append("# UniSplines\n");
            if (!string.IsNullOrEmpty(materialLibrary)) text.Append("mtllib ").Append(materialLibrary).Append('\n');
            text.Append("o ").Append(Clean(name)).Append('\n');
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uvs = mesh.uv;
            var hasNormals = normals.Length == vertices.Length;
            var hasUvs = uvs.Length == vertices.Length;
            for (var i = 0; i < vertices.Length; i++) Line(text, "v", -vertices[i].x, vertices[i].y, vertices[i].z);
            if (hasUvs)
            {
                for (var i = 0; i < uvs.Length; i++)
                {
                    text.Append("vt ").Append(Number(uvs[i].x)).Append(' ').Append(Number(uvs[i].y)).Append('\n');
                }
            }
            if (hasNormals)
            {
                for (var i = 0; i < normals.Length; i++) Line(text, "vn", -normals[i].x, normals[i].y, normals[i].z);
            }
            for (var subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                if (mesh.GetTopology(subMesh) != MeshTopology.Triangles) continue;
                var indices = mesh.GetIndices(subMesh);
                var group = Clean(name) + "_" + subMesh.ToString(CultureInfo.InvariantCulture);
                text.Append("usemtl ").Append(group).Append('\n');
                for (var t = 0; t + 2 < indices.Length; t += 3)
                {
                    text.Append('f');
                    Corner(text, indices[t], hasUvs, hasNormals);
                    Corner(text, indices[t + 2], hasUvs, hasNormals);
                    Corner(text, indices[t + 1], hasUvs, hasNormals);
                    text.Append('\n');
                }
            }
            return text.ToString();
        }

        public static string WriteMaterials(Mesh mesh, string name)
        {
            var text = new StringBuilder();
            for (var subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                text.Append("newmtl ").Append(Clean(name)).Append('_').Append(subMesh.ToString(CultureInfo.InvariantCulture)).Append('\n');
                text.Append("Kd 1 1 1\n");
            }
            return text.ToString();
        }

        static void Line(StringBuilder text, string tag, float x, float y, float z)
        {
            text.Append(tag).Append(' ').Append(Number(x)).Append(' ').Append(Number(y)).Append(' ').Append(Number(z)).Append('\n');
        }

        static void Corner(StringBuilder text, int index, bool hasUvs, bool hasNormals)
        {
            var id = (index + 1).ToString(CultureInfo.InvariantCulture);
            text.Append(' ').Append(id);
            if (!hasUvs && !hasNormals) return;
            text.Append('/');
            if (hasUvs) text.Append(id);
            if (hasNormals) text.Append('/').Append(id);
        }

        static string Number(float value)
        {
            if (value == 0f) value = 0f;
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return "SplineMesh";
            var builder = new StringBuilder(name.Length);
            for (var i = 0; i < name.Length; i++) builder.Append(char.IsWhiteSpace(name[i]) ? '_' : name[i]);
            return builder.ToString();
        }
    }
}
