using Unity.Mathematics;

namespace UniSplines.Editor
{
    public sealed class MirrorTool
    {
        public SplineOps.Axis Axis = SplineOps.Axis.X;
        public bool Flip;
        public float WeldDistance = 0.01f;
        public float3 Center;

        public void Preview(SplineContainer container, ShapePreview preview)
        {
            var space = container.Space;
            var points = PointEdit.Read(container, space);
            var center = space == SplineSpace.Local ? (float3)container.transform.InverseTransformPoint(Center) : Center;
            SplineOps.MirrorAcrossPlane(points, container.Closed, Axis, center, Flip, WeldDistance, preview.Buffer);
            preview.Show(container.Type, container.Closed, space, container.transform.localToWorldMatrix);
        }
    }
}
