using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct ReferenceMeshFinishJob : IJob
    {
        [NativeDisableUnsafePtrRestriction] public MeshVertex* Vertices;
        [NativeDisableUnsafePtrRestriction] public int* Indices;
        [NativeDisableUnsafePtrRestriction] public MeshResult* Result;
        [NativeDisableUnsafePtrRestriction] public int* SubMeshStarts;
        public int SubMeshCount;
        public int VertexCount;
        public int IndexCount;
        public int SeamRowWidth;
        public int SeamRowCount;
        public int LoopRowWidth;
        public bool RecalculateNormals;
        public bool CalculateTangents;
        public bool FlipFaces;
        public bool DoubleSided;
        public bool InflateByTangentW;
        public bool DynamicIndexCount;
        public bool ForceUInt32;

        public static ReferenceMeshFinishJob From(in MeshFinishJob job)
        {
            return new ReferenceMeshFinishJob
            {
                Vertices = job.Vertices,
                Indices = job.Indices,
                Result = job.Result,
                SubMeshStarts = job.SubMeshStarts,
                SubMeshCount = job.SubMeshCount,
                VertexCount = job.VertexCount,
                IndexCount = job.IndexCount,
                SeamRowWidth = job.SeamRowWidth,
                SeamRowCount = job.SeamRowCount,
                LoopRowWidth = job.LoopRowWidth,
                RecalculateNormals = job.RecalculateNormals,
                CalculateTangents = job.CalculateTangents,
                FlipFaces = job.FlipFaces,
                DoubleSided = job.DoubleSided,
                InflateByTangentW = job.InflateByTangentW,
                DynamicIndexCount = job.DynamicIndexCount,
                ForceUInt32 = job.ForceUInt32
            };
        }

        public void Execute()
        {
            if (DynamicIndexCount) IndexCount = math.clamp(Result->IndexCount, 0, IndexCount);
            if (RecalculateNormals) Recalculate();
            if (!CalculateTangents) ClearTangents();
            if (FlipFaces) Flip();
            var vertexCount = VertexCount;
            var indexCount = IndexCount;
            if (DoubleSided)
            {
                Duplicate();
                vertexCount *= 2;
                indexCount *= 2;
            }
            Bounds(vertexCount);
            var compact = !ForceUInt32 && vertexCount <= MeshFinishJob.MaxUInt16Vertices;
            if (compact) Pack(indexCount);
            Result->VertexCount = vertexCount;
            Result->IndexCount = indexCount;
            Result->Uses16BitIndices = compact ? 1 : 0;
        }

        void Recalculate()
        {
            for (var i = 0; i < VertexCount; i++) Vertices[i].Normal = float3.zero;
            for (var i = 0; i + 2 < IndexCount; i += 3)
            {
                var a = Indices[i];
                var b = Indices[i + 1];
                var c = Indices[i + 2];
                var pa = Vertices[a].Position;
                var pb = Vertices[b].Position;
                var pc = Vertices[c].Position;
                if (!SplineMath.TryNormalize(math.cross(pb - pa, pc - pa), out var face)) continue;
                Vertices[a].Normal += face * Angle(pb - pa, pc - pa);
                Vertices[b].Normal += face * Angle(pc - pb, pa - pb);
                Vertices[c].Normal += face * Angle(pa - pc, pb - pc);
            }
            for (var row = 0; row < SeamRowCount; row++)
            {
                var first = row * SeamRowWidth;
                var last = first + SeamRowWidth - 1;
                var sum = Vertices[first].Normal + Vertices[last].Normal;
                Vertices[first].Normal = sum;
                Vertices[last].Normal = sum;
            }
            var loopRowStart = VertexCount - LoopRowWidth;
            for (var i = 0; i < LoopRowWidth; i++)
            {
                var sum = Vertices[i].Normal + Vertices[loopRowStart + i].Normal;
                Vertices[i].Normal = sum;
                Vertices[loopRowStart + i].Normal = sum;
            }
            for (var i = 0; i < VertexCount; i++)
            {
                ref var vertex = ref Vertices[i];
                vertex.Normal = SplineMath.UnitOr(vertex.Normal, new float3(0f, 1f, 0f));
                var tangent = vertex.Tangent.xyz;
                if (!SplineMath.TryNormalize(tangent - vertex.Normal * math.dot(vertex.Normal, tangent), out tangent)) tangent = SplineMath.PerpendicularUp(vertex.Normal);
                vertex.Tangent = new float4(tangent, vertex.Tangent.w);
            }
        }

        static float Angle(float3 first, float3 second)
        {
            var cosine = math.dot(first, second) * math.rsqrt(math.max(math.lengthsq(first) * math.lengthsq(second), 1e-30f));
            return math.acos(math.clamp(cosine, -1f, 1f));
        }

        void ClearTangents()
        {
            for (var i = 0; i < VertexCount; i++) Vertices[i].Tangent = float4.zero;
        }

        void Flip()
        {
            for (var i = 0; i < VertexCount; i++)
            {
                ref var vertex = ref Vertices[i];
                vertex.Normal = -vertex.Normal;
                vertex.Tangent.w = -vertex.Tangent.w;
            }
            for (var i = 0; i + 2 < IndexCount; i += 3)
            {
                var swap = Indices[i + 1];
                Indices[i + 1] = Indices[i + 2];
                Indices[i + 2] = swap;
            }
        }

        void Duplicate()
        {
            for (var i = 0; i < VertexCount; i++)
            {
                var vertex = Vertices[i];
                vertex.Normal = -vertex.Normal;
                vertex.Tangent.w = -vertex.Tangent.w;
                Vertices[VertexCount + i] = vertex;
            }
            if (SubMeshCount <= 1)
            {
                Mirror(0, IndexCount);
                return;
            }
            for (var k = SubMeshCount - 1; k >= 0; k--)
            {
                var start = math.min(SubMeshStarts[k], IndexCount);
                var end = k + 1 < SubMeshCount ? math.min(SubMeshStarts[k + 1], IndexCount) : IndexCount;
                var length = math.max(end - start, 0);
                if (length > 0) UnsafeUtility.MemMove(Indices + 2 * start, Indices + start, (long)length * sizeof(int));
                Mirror(2 * start, length);
            }
        }

        void Mirror(int start, int length)
        {
            var source = Indices + start;
            var target = source + length;
            for (var i = 0; i + 2 < length; i += 3)
            {
                target[i] = source[i] + VertexCount;
                target[i + 1] = source[i + 2] + VertexCount;
                target[i + 2] = source[i + 1] + VertexCount;
            }
        }

        void Bounds(int vertexCount)
        {
            var min = new float3(float.MaxValue);
            var max = new float3(float.MinValue);
            var inflate = 0f;
            for (var i = 0; i < vertexCount; i++)
            {
                var position = Vertices[i].Position;
                min = math.min(min, position);
                max = math.max(max, position);
                inflate = math.max(inflate, math.abs(Vertices[i].Tangent.w));
            }
            if (vertexCount == 0)
            {
                min = float3.zero;
                max = float3.zero;
            }
            if (InflateByTangentW)
            {
                min -= inflate;
                max += inflate;
            }
            Result->Min = min;
            Result->Max = max;
        }

        void Pack(int indexCount)
        {
            var packed = (ushort*)Indices;
            for (var i = 0; i < indexCount; i++) packed[i] = (ushort)Indices[i];
        }
    }
}
