using UnityEngine;

namespace UniSplines.Editor
{
    public enum SplineTool
    {
        None,
        Select,
        Create,
        Delete,
        Move,
        Rotate,
        Scale,
        Normal,
        Mirror,
        Primitives,
        Merge,
        Split,
        TransformMove,
        TransformRotate,
        TransformScale
    }

    public static class SplineEditState
    {
        public static SplineTool Tool = SplineTool.None;
        public static readonly PointSelection Selection = new PointSelection();
        public static SplineContainer SelectionOwner;

        public static PlacementMode Placement = PlacementMode.PlaneY;
        public static float PlaneOffset;
        public static float CameraDistance = 10f;
        public static float SurfaceOffset;
        public static LayerMask SurfaceLayers = ~0;
        public static NewPointNormal CreateNormal = NewPointNormal.Default;
        public static bool AppendToEnd = true;
        public static bool CreateNodes;

        public static float BrushRadius = 30f;

        public static HandleOrientation Orientation = HandleOrientation.World;
        public static bool MoveOnSurface;
        public static bool GridSnap;
        public static float GridSize = 1f;

        public static bool RotateTangents = true;
        public static bool RotateNormals = true;
        public static bool ScaleTangents = true;
        public static bool ScaleSizes = true;

        public static bool FreeNormals;
        public static float NormalDegrees = 90f;

        public static readonly MirrorTool Mirror = new MirrorTool();
        public static readonly PrimitiveSettings Primitive = new PrimitiveSettings();
        public static string PresetName = "Spline Preset";

        public static SplineOps.Endpoint MergeEnd = SplineOps.Endpoint.End;
        public static bool MergeWeld = true;
        public static bool MergeDestroysOther = true;

        public static bool ShowThickness;

        public static bool EditsPoints => Tool != SplineTool.None && Tool != SplineTool.TransformMove && Tool != SplineTool.TransformRotate && Tool != SplineTool.TransformScale;

        public static PointSelection SelectionFor(SplineContainer container)
        {
            if (!ReferenceEquals(SelectionOwner, container))
            {
                Selection.Clear();
                SelectionOwner = container;
            }
            if (container != null) Selection.Clamp(container.PointCount);
            return Selection;
        }
    }
}
