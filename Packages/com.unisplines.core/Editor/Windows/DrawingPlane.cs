using Unity.Mathematics;

namespace UniSplines.Editor
{
    public static class DrawingPlane
    {
        public static float3 ToWorld(double2 drawing, SplineOps.Axis facing)
        {
            switch (facing)
            {
                case SplineOps.Axis.X:
                    return new float3(0f, (float)drawing.y, (float)drawing.x);
                case SplineOps.Axis.Y:
                    return new float3((float)drawing.x, 0f, (float)drawing.y);
                default:
                    return new float3((float)drawing.x, (float)drawing.y, 0f);
            }
        }

        public static double2 ToDrawing(float3 world, SplineOps.Axis facing)
        {
            switch (facing)
            {
                case SplineOps.Axis.X:
                    return new double2(world.z, world.y);
                case SplineOps.Axis.Y:
                    return new double2(world.x, world.z);
                default:
                    return new double2(world.x, world.y);
            }
        }

        public static float3 Normal(SplineOps.Axis facing)
        {
            var normal = float3.zero;
            normal[(int)facing] = 1f;
            return normal;
        }
    }
}
