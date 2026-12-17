using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct ReferenceExtrudeMeshJob : IJob
    {
        const float MinLength = 1e-6f;

        [NativeDisableUnsafePtrRestriction] public ExtrudeCopy* Copies;
        [NativeDisableUnsafePtrRestriction] public ExtrudeFrame* Frames;
        [NativeDisableUnsafePtrRestriction] public SourceVertex* Sources;
        [NativeDisableUnsafePtrRestriction] public SourceMeshRange* Ranges;
        public ReferenceMeshWriter Target;
        public int CopyCount;
        public int FrameCount;

        public static ReferenceExtrudeMeshJob From(in ExtrudeMeshJob job, in MeshTarget target, float* signMargins)
        {
            return new ReferenceExtrudeMeshJob
            {
                Copies = job.Copies,
                Frames = job.Frames,
                Sources = job.Sources,
                Ranges = job.Ranges,
                CopyCount = job.CopyCount,
                FrameCount = job.FrameCount,
                Target = new ReferenceMeshWriter(target, signMargins)
            };
        }

        public void Execute()
        {
            for (var i = 0; i < CopyCount; i++) Execute(i);
        }

        void Execute(int index)
        {
            var copy = Copies[index];
            var range = Ranges[copy.Source];
            var rotation = new float3x3(copy.Rotation);
            var inverseScale = 1f / copy.Scale;
            var zMin = range.ZMin * copy.Scale.z;
            var stretch = copy.SlotLength / math.max((range.ZMax - range.ZMin) * copy.Scale.z, MinLength);
            var center = copy.SlotStart + copy.SlotLength * 0.5f;
            var place = copy.Type == ExtrudeType.Place;
            float3 placed = default;
            float3x3 frame = default;
            float3 frameScale = default;
            float4 placedColor = default;
            float3 normalScale = default;
            if (place)
            {
                ExtrudeDeform.Place(Frames, FrameCount, center, out placed, out frame, out frameScale, out placedColor);
                normalScale = frameScale.yzx * frameScale.zxy;
                normalScale = math.select(normalScale, -normalScale, frameScale.x * normalScale.x < 0f);
            }
            var low = math.max(ExtrudeDeform.Locate(Frames, FrameCount, copy.SlotStart) - 1, 0);
            var high = math.min(ExtrudeDeform.Locate(Frames, FrameCount, copy.SlotStart + copy.SlotLength) + 3, FrameCount);
            var window = Frames + low;
            var windowCount = high - low;
            var windowStart = window[0].Distance;
            var windowEnd = window[windowCount - 1].Distance;
            var source = Sources + range.VertexStart;
            var output = copy.VertexStart;
            for (var j = 0; j < range.VertexCount; j++)
            {
                var vertex = source[j];
                var local = math.mul(rotation, vertex.Position * copy.Scale) + copy.Offset;
                var localNormal = math.mul(rotation, vertex.Normal * inverseScale);
                var localTangent = math.mul(rotation, vertex.Tangent.xyz * copy.Scale);
                float3 position;
                float3 normal;
                float3 tangent;
                float3 forward;
                float3 right;
                float3 up;
                float4 color;
                float distance;
                if (place)
                {
                    position = placed + math.mul(frame, local * frameScale);
                    normal = math.mul(frame, localNormal * normalScale);
                    tangent = math.mul(frame, localTangent * frameScale);
                    right = frame.c0;
                    up = frame.c1;
                    forward = frame.c2;
                    color = placedColor;
                    distance = center + local.z * frameScale.z;
                }
                else
                {
                    distance = copy.SlotStart + (local.z - zMin) * stretch;
                    var inside = distance >= windowStart && distance <= windowEnd;
                    ExtrudeDeform.Bend(inside ? window : Frames, inside ? windowCount : FrameCount, distance, local.xy, stretch, out position, out var jacobian, out forward, out color);
                    normal = ExtrudeDeform.TransformNormal(jacobian, localNormal);
                    tangent = math.mul(jacobian, localTangent);
                    right = SplineMath.UnitOr(jacobian.c0, forward);
                    up = SplineMath.UnitOr(jacobian.c1, forward);
                }
                if (copy.UseCustomNormal != 0) normal = right * copy.CustomNormal.x + up * copy.CustomNormal.y + forward * copy.CustomNormal.z;
                normal = SplineMath.UnitOr(normal, up);
                tangent = SplineMath.UnitOr(tangent, right);
                var bitangent = math.cross(normal, tangent) * vertex.Tangent.w;
                var uv = vertex.Uv;
                var alongU = tangent;
                var alongV = bitangent;
                var along = distance - copy.ChannelStart;
                switch (copy.UVMode)
                {
                    case ExtrudeUVMode.ClampU:
                        uv.x = copy.ChannelLength > MinLength ? along / copy.ChannelLength : 0f;
                        alongU = forward * copy.ChannelLength;
                        break;
                    case ExtrudeUVMode.ClampV:
                        uv.y = copy.ChannelLength > MinLength ? along / copy.ChannelLength : 0f;
                        alongV = forward * copy.ChannelLength;
                        break;
                    case ExtrudeUVMode.UniformU:
                        uv.x = along;
                        alongU = forward;
                        break;
                    case ExtrudeUVMode.UniformV:
                        uv.y = along;
                        alongV = forward;
                        break;
                }
                Target.Write(output + j, position, normal, alongU, alongV, MeshVertex.PackColor(color * vertex.Color), uv);
            }
        }
    }
}
