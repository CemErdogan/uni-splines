using System.Globalization;
using UnityEngine.Rendering;

namespace UniSplines.Editor
{
    public static class MeshInfo
    {
        public static string Describe(int vertices, int triangles, int subMeshes, IndexFormat format)
        {
            var culture = CultureInfo.InvariantCulture;
            var text = vertices.ToString("N0", culture) + " vertices, " + triangles.ToString("N0", culture) + " triangles, " + (format == IndexFormat.UInt16 ? "16-bit" : "32-bit") + " indices";
            if (subMeshes > 1) text += ", " + subMeshes.ToString(culture) + " sub-meshes";
            return text;
        }

        public static string Unreadable(int count, string firstName)
        {
            if (count <= 0) return null;
            var text = "Source mesh '" + firstName + "' is not readable";
            if (count > 1) text += " (and " + (count - 1).ToString(CultureInfo.InvariantCulture) + " more)";
            return text + ". Enable Read/Write in its import settings; it is skipped until then.";
        }
    }
}
