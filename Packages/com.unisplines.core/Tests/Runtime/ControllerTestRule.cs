using Unity.Mathematics;

namespace UniSplines.Tests
{
    public sealed class ControllerTestRule : PlacementRule
    {
        public int Calls;

        public override float3 GetOffset(int index, int count)
        {
            Calls++;
            return new float3(0f, index, 0f);
        }

        public override float3 GetRotation(int index, int count)
        {
            Calls++;
            return new float3(0f, 0f, 10f * index);
        }

        public override float3 GetScale(int index, int count)
        {
            Calls++;
            return new float3(1f + index);
        }
    }
}
