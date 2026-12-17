using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Extrude")]
    public sealed unsafe class SplineExtrude : SplineMeshGenerator
    {
        const int MaxCopies = 100000;
        const float MinLength = 1e-5f;
        const float MinScale = 1e-4f;

        [SerializeField] List<ExtrudeChannel> _channels = new List<ExtrudeChannel>();

        NativeList<SourceVertex> _sourceVertices;
        NativeList<int> _sourceIndices;
        NativeList<SourceMeshRange> _ranges;
        NativeList<SourceMeshPart> _parts;
        NativeList<int> _slots;
        NativeList<int> _channelSlots;
        NativeList<int> _validSlots;
        NativeList<ExtrudeFrame> _frames;
        NativeList<ExtrudeCopy> _copies;
        NativeList<ExtrudeBlock> _blocks;
        int _unreadableCount;
        Mesh _firstUnreadable;

        public int ChannelCount => _channels.Count;

#if UNITY_EDITOR
        internal NativeList<ExtrudeCopy> Copies => _copies;
#endif

        public int CopyCount => _copies.IsCreated ? _copies.Length : 0;

        public int UnreadableMeshCount => _unreadableCount;

        public Mesh FirstUnreadableMesh => _firstUnreadable;

        public ExtrudeChannel GetChannel(int index)
        {
            return (uint)index < (uint)_channels.Count ? _channels[index] : null;
        }

        public ExtrudeChannel AddChannel()
        {
            var channel = new ExtrudeChannel();
            _channels.Add(channel);
            Rebuild();
            return channel;
        }

        public void RemoveChannel(int index)
        {
            if ((uint)index >= (uint)_channels.Count) return;
            _channels.RemoveAt(index);
            MarkSourcesChanged();
            Rebuild();
        }

        public void RefreshSources()
        {
            MarkSourcesChanged();
            Rebuild();
        }

        internal override bool InputsChanged
        {
            get
            {
                for (var i = 0; i < _channels.Count; i++)
                {
                    var channel = _channels[i];
                    if (channel != null && (channel.Changed || channel.SourcesChanged)) return true;
                }
                return false;
            }
        }

        protected override void OnEnable()
        {
            _sourceVertices = new NativeList<SourceVertex>(0, Allocator.Persistent);
            _sourceIndices = new NativeList<int>(0, Allocator.Persistent);
            _ranges = new NativeList<SourceMeshRange>(0, Allocator.Persistent);
            _parts = new NativeList<SourceMeshPart>(0, Allocator.Persistent);
            _slots = new NativeList<int>(0, Allocator.Persistent);
            _channelSlots = new NativeList<int>(0, Allocator.Persistent);
            _validSlots = new NativeList<int>(0, Allocator.Persistent);
            _frames = new NativeList<ExtrudeFrame>(0, Allocator.Persistent);
            _copies = new NativeList<ExtrudeCopy>(0, Allocator.Persistent);
            _blocks = new NativeList<ExtrudeBlock>(0, Allocator.Persistent);
            MarkSourcesChanged();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_sourceVertices.IsCreated) _sourceVertices.Dispose();
            if (_sourceIndices.IsCreated) _sourceIndices.Dispose();
            if (_ranges.IsCreated) _ranges.Dispose();
            if (_parts.IsCreated) _parts.Dispose();
            if (_slots.IsCreated) _slots.Dispose();
            if (_channelSlots.IsCreated) _channelSlots.Dispose();
            if (_validSlots.IsCreated) _validSlots.Dispose();
            if (_frames.IsCreated) _frames.Dispose();
            if (_copies.IsCreated) _copies.Dispose();
            if (_blocks.IsCreated) _blocks.Dispose();
        }

        protected override void OnValidate()
        {
            if (_channels == null) _channels = new List<ExtrudeChannel>();
            for (var i = 0; i < _channels.Count; i++) _channels[i]?.Validate();
            MarkSourcesChanged();
            base.OnValidate();
        }

        void MarkSourcesChanged()
        {
            for (var i = 0; i < _channels.Count; i++) _channels[i]?.SetDirty();
            if (_channelSlots.IsCreated) _channelSlots.Clear();
        }

        internal override MeshCounts Prepare(NativeArray<CurveSample> samples)
        {
            var count = samples.Length;
            _frames.ResizeUninitialized(count);
            var color = Color;
            var scaleKeys = ScaleKeySet;
            var settings = new ExtrudeFrameSettings
            {
                Color = new float4(color.r, color.g, color.b, color.a),
                Offset = Offset,
                Size = Size,
                Rotation = math.radians(Rotation),
                ScaleKeys = scaleKeys.GetUnsafePtr(),
                ScaleKeyCount = scaleKeys.Length,
                ScaleBlend = MeshScaleRegion.Blend
            };
            ExtrudeDeform.BuildFrames((CurveSample*)samples.GetUnsafeReadOnlyPtr(), count, settings, _frames.GetUnsafePtr());
            var length = _frames[count - 1].Distance;
            _copies.Clear();
            var vertices = 0;
            for (var c = 0; c < _channels.Count; c++)
            {
                var channel = _channels[c];
                if (channel == null) continue;
                Layout(channel, c, length, ref vertices);
            }
            ExtrudeLayout.BuildBlocks(_copies.GetUnsafePtr(), _copies.Length, _ranges.GetUnsafePtr(), _parts.GetUnsafePtr(), _blocks.GetUnsafeList(), SubMeshStarts.GetUnsafeList(), out var indices);
            if (SubMeshStarts.Length == 0) SubMeshStarts.Add(0);
            return new MeshCounts { Vertices = vertices, Indices = indices };
        }

        internal override void SyncInputs()
        {
            if (SourcesStale()) ReadSources();
            for (var i = 0; i < _channels.Count; i++)
            {
                if (_channels[i] != null) _channels[i].Changed = false;
            }
        }

        bool SourcesStale()
        {
            if (_channelSlots.Length != _channels.Count) return true;
            for (var i = 0; i < _channels.Count; i++)
            {
                if (_channels[i] != null && _channels[i].SourcesChanged) return true;
            }
            return false;
        }

        void ReadSources()
        {
            _sourceVertices.Clear();
            _sourceIndices.Clear();
            _ranges.Clear();
            _parts.Clear();
            _slots.Clear();
            _channelSlots.Clear();
            _unreadableCount = 0;
            _firstUnreadable = null;
            for (var c = 0; c < _channels.Count; c++)
            {
                _channelSlots.Add(_slots.Length);
                var channel = _channels[c];
                if (channel == null) continue;
                for (var k = 0; k < channel.MeshCount; k++) _slots.Add(ReadSource(channel.GetMesh(k)));
                channel.ClearSourceFlags();
            }
        }

        int ReadSource(ExtrudeMesh source)
        {
            var mesh = source != null ? source.Mesh : null;
            if (mesh == null) return -1;
            if (!mesh.isReadable)
            {
                if (_unreadableCount == 0) _firstUnreadable = mesh;
                _unreadableCount++;
                return -1;
            }
            var array = Mesh.AcquireReadOnlyMeshData(mesh);
            try
            {
                return Append(array[0], source);
            }
            finally
            {
                array.Dispose();
            }
        }

        int Append(Mesh.MeshData data, ExtrudeMesh source)
        {
            var vertexCount = data.vertexCount;
            if (vertexCount == 0) return -1;
            var positions = new NativeArray<Vector3>(vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var normals = data.HasVertexAttribute(VertexAttribute.Normal) ? new NativeArray<Vector3>(vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory) : default;
            var tangents = data.HasVertexAttribute(VertexAttribute.Tangent) ? new NativeArray<Vector4>(vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory) : default;
            var uvs = data.HasVertexAttribute(VertexAttribute.TexCoord0) ? new NativeArray<Vector2>(vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory) : default;
            var colors = data.HasVertexAttribute(VertexAttribute.Color) ? new NativeArray<Color>(vertexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory) : default;
            data.GetVertices(positions);
            if (normals.IsCreated) data.GetNormals(normals);
            if (tangents.IsCreated) data.GetTangents(tangents);
            if (uvs.IsCreated) data.GetUVs(0, uvs);
            if (colors.IsCreated) data.GetColors(colors);
            var vertexStart = _sourceVertices.Length;
            _sourceVertices.ResizeUninitialized(vertexStart + vertexCount);
            var matrix = source.Matrix;
            SourceMeshBuilder.Interleave(
                (float3*)positions.GetUnsafeReadOnlyPtr(),
                normals.IsCreated ? (float3*)normals.GetUnsafeReadOnlyPtr() : null,
                tangents.IsCreated ? (float4*)tangents.GetUnsafeReadOnlyPtr() : null,
                uvs.IsCreated ? (float2*)uvs.GetUnsafeReadOnlyPtr() : null,
                colors.IsCreated ? (float4*)colors.GetUnsafeReadOnlyPtr() : null,
                vertexCount, matrix, _sourceVertices.GetUnsafePtr() + vertexStart, out var zMin, out var zMax);
            positions.Dispose();
            if (normals.IsCreated) normals.Dispose();
            if (tangents.IsCreated) tangents.Dispose();
            if (uvs.IsCreated) uvs.Dispose();
            if (colors.IsCreated) colors.Dispose();
            var flip = math.determinant(matrix) < 0f ? 1 : 0;
            var classify = source.RemoveInnerFaces ? 1 : 0;
            var partStart = _parts.Length;
            for (var subMesh = 0; subMesh < data.subMeshCount; subMesh++)
            {
                var descriptor = data.GetSubMesh(subMesh);
                if (descriptor.topology != MeshTopology.Triangles || descriptor.indexCount < 3) continue;
                var indices = new NativeArray<int>(descriptor.indexCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
                data.GetIndices(indices, subMesh, true);
                for (var kind = 0; kind < 3; kind++)
                {
                    if (kind > 0 && classify == 0) break;
                    var start = _sourceIndices.Length;
                    _sourceIndices.ResizeUninitialized(start + descriptor.indexCount);
                    SourceMeshBuilder.AppendTriangles((int*)indices.GetUnsafeReadOnlyPtr(), descriptor.indexCount, _sourceVertices.GetUnsafePtr() + vertexStart, vertexCount, zMin, zMax, source.VertexGroupingMargin, kind, classify, flip, _sourceIndices.GetUnsafePtr() + start, out var written);
                    _sourceIndices.ResizeUninitialized(start + written);
                    _parts.Add(new SourceMeshPart { MaterialId = source.MaterialFor(subMesh), Kind = kind, IndexStart = start, IndexCount = written });
                }
                indices.Dispose();
            }
            _ranges.Add(new SourceMeshRange
            {
                VertexStart = vertexStart,
                VertexCount = vertexCount,
                PartStart = partStart,
                PartCount = _parts.Length - partStart,
                ZMin = zMin,
                ZMax = zMax
            });
            return _ranges.Length - 1;
        }

        void Layout(ExtrudeChannel channel, int channelIndex, float length, ref int vertices)
        {
            _validSlots.Clear();
            var first = _channelSlots[channelIndex];
            for (var k = 0; k < channel.MeshCount; k++)
            {
                var slot = first + k < _slots.Length ? _slots[first + k] : -1;
                if (slot >= 0) _validSlots.Add(slot);
            }
            var sourceCount = _validSlots.Length;
            if (sourceCount == 0 || length <= MinLength) return;
            var start = (float)(channel.ClipFrom * length);
            var span = (float)((channel.ClipTo - channel.ClipFrom) * length);
            if (span <= MinLength) return;
            var spacing = channel.Spacing;
            var count = channel.AutoCount ? AutoCount(channel, span, spacing) : math.min(channel.Count, MaxCopies);
            var total = 0f;
            for (var i = 0; i < count; i++) total += SourceLength(channel, i);
            var available = span - spacing * (count - 1);
            if (available <= MinLength || total <= 0f) return;
            var fit = available / total;
            var cursor = start;
            var handler = channel.Handler;
            for (var i = 0; i < count; i++)
            {
                var source = PickSource(channel, i);
                var slotLength = _ranges[source].ZMax - _ranges[source].ZMin;
                slotLength = math.max(slotLength, MinLength) * fit;
                var offset = math.lerp(channel.MinOffset, channel.MaxOffset, Random(channel.OffsetSeed, i).NextFloat3());
                var euler = math.lerp(channel.MinRotation, channel.MaxRotation, Random(channel.RotationSeed, i).NextFloat3());
                var scaleT = Random(channel.ScaleSeed, i).NextFloat3();
                if (channel.UniformScale) scaleT = scaleT.xxx;
                var scale = math.lerp(channel.MinScale, channel.MaxScale, scaleT);
                var rotation = quaternion.Euler(math.radians(euler), math.RotationOrder.ZXY);
                if (handler != null) handler((cursor + slotLength * 0.5f) / length, ref offset, ref rotation, ref scale);
                _copies.Add(new ExtrudeCopy
                {
                    Rotation = math.normalizesafe(rotation, quaternion.identity),
                    Offset = offset,
                    Scale = math.max(math.abs(scale), MinScale),
                    CustomNormal = channel.CustomNormal,
                    Source = source,
                    VertexStart = vertices,
                    MaterialId = channel.MaterialId,
                    SlotStart = cursor,
                    SlotLength = slotLength,
                    ChannelStart = start,
                    ChannelLength = span,
                    Type = channel.Type,
                    UVMode = channel.UVMode,
                    UseCustomNormal = channel.OverrideNormal ? (byte)1 : (byte)0,
                    First = i == 0 ? (byte)1 : (byte)0,
                    Last = i == count - 1 ? (byte)1 : (byte)0
                });
                vertices += _ranges[source].VertexCount;
                cursor += slotLength + spacing;
            }
        }

        int AutoCount(ExtrudeChannel channel, float span, float spacing)
        {
            var used = 0f;
            var count = 0;
            while (count < MaxCopies)
            {
                var next = used + SourceLength(channel, count) + (count > 0 ? spacing : 0f);
                if (count > 0 && next > span) break;
                used = next;
                count++;
            }
            return math.max(count, 1);
        }

        float SourceLength(ExtrudeChannel channel, int index)
        {
            var range = _ranges[PickSource(channel, index)];
            return math.max(range.ZMax - range.ZMin, MinLength);
        }

        int PickSource(ExtrudeChannel channel, int index)
        {
            var count = _validSlots.Length;
            var pick = channel.Order == ExtrudeOrder.Random ? Random(channel.OrderSeed, index).NextInt(count) : index % count;
            return _validSlots[pick];
        }

        static Unity.Mathematics.Random Random(int seed, int index)
        {
            return Unity.Mathematics.Random.CreateFromIndex(math.hash(new int2(seed, index)));
        }

        internal override JobHandle Generate(in MeshTarget target, bool parallel)
        {
            var vertexJob = CreateJob(target);
            var indexJob = CreateIndexJob(target.Indices);
            if (!parallel)
            {
                vertexJob.Run();
                indexJob.Run();
                return default;
            }
            var vertices = vertexJob.ScheduleParallel(_copies.Length, 1, default);
            var indices = indexJob.ScheduleParallel(_blocks.Length, 4, default);
            return JobHandle.CombineDependencies(vertices, indices);
        }

        internal ExtrudeMeshJob CreateJob(in MeshTarget target)
        {
            return new ExtrudeMeshJob
            {
                Copies = _copies.GetUnsafePtr(),
                Frames = _frames.GetUnsafePtr(),
                Sources = _sourceVertices.GetUnsafePtr(),
                Ranges = _ranges.GetUnsafePtr(),
                Target = target,
                CopyCount = _copies.Length,
                FrameCount = _frames.Length
            };
        }

        internal ExtrudeIndexJob CreateIndexJob(int* indices)
        {
            return new ExtrudeIndexJob
            {
                Blocks = _blocks.GetUnsafePtr(),
                Copies = _copies.GetUnsafePtr(),
                SourceIndices = _sourceIndices.GetUnsafePtr(),
                Indices = indices,
                BlockCount = _blocks.Length
            };
        }
    }
}
