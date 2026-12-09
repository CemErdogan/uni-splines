using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines
{
    public sealed unsafe partial class SplineBender
    {
        static readonly List<Transform> Gathered = new List<Transform>();
        static readonly List<Collider> GatheredColliders = new List<Collider>();

#if UNITY_EDITOR
        internal static int LiveMeshCount;
        internal static int LiveDataCount;
#endif

        readonly List<BendMeshLink> _links = new List<BendMeshLink>();
        readonly List<BendSplineLink> _splines = new List<BendSplineLink>();

        NativeList<float> _keys;
        NativeArray<BendPose> _restPoses;
        NativeArray<BendPose> _poses;
        NativeArray<BendTargetData> _targetData;
        NativeArray<float4x4> _restToBender;
        NativeArray<float3> _positions;
        NativeArray<float3> _normals;
        NativeArray<float4> _tangents;
        NativeArray<float3> _bentPositions;
        NativeArray<float3> _bentNormals;
        NativeArray<float4> _bentTangents;
        NativeArray<float3> _minimums;
        NativeArray<float3> _maximums;
        NativeArray<ControlPoint> _restPoints;
        NativeArray<ControlPoint> _bentPoints;
        NativeArray<float> _pointWeights;
        float3 _boundsMin;
        float3 _boundsMax;
        int _colliderLinks;

#if UNITY_EDITOR
        internal Mesh GetDeformedMesh(int index)
        {
            return (uint)index < (uint)_links.Count ? _links[index].Instance : null;
        }
#endif

        void GatherObjects()
        {
            CachedTransform.GetComponentsInChildren(true, Gathered);
            var records = new List<BendRecord>(Gathered.Count);
            for (var i = 0; i < Gathered.Count; i++)
            {
                var target = Gathered[i];
                if ((target.gameObject.hideFlags & HideFlags.DontSave) != 0) continue;
                records.Add(FindRecord(target) ?? new BendRecord(target));
            }
            Gathered.Clear();
            _records = records;
        }

        BendRecord FindRecord(Transform target)
        {
            for (var i = 0; i < _records.Count; i++)
            {
                if (ReferenceEquals(_records[i].Target, target)) return _records[i];
            }
            return null;
        }

        void RestoreRest()
        {
            var own = Spline;
            for (var i = 0; i < _records.Count; i++)
            {
                var target = _records[i].Target;
                if (target == null || !_records[i].Captured) continue;
                _records[i].RestoreRest(i > 0 && !IsOwnSpline(target), own);
            }
        }

        void Prepare()
        {
            var bender = CachedTransform;
            bender.GetPositionAndRotation(out var benderPosition, out var benderRotation);
            var worldToRest = math.inverse(new float4x4(benderRotation, benderPosition));
            var inverseRotation = math.inverse((quaternion)benderRotation);
            var low = new float3(float.MaxValue);
            var high = new float3(float.MinValue);
            var recordCount = _records.Count;
            _keys = new NativeList<float>(0, Allocator.Persistent);
            _restPoses = new NativeArray<BendPose>(recordCount, Allocator.Persistent);
            _poses = new NativeArray<BendPose>(recordCount, Allocator.Persistent);
            _links.Clear();
            _splines.Clear();
            _colliderLinks = 0;
            var vertexCount = 0;
            var pointCount = 0;
            var own = Spline;
            for (var i = 0; i < recordCount; i++)
            {
                var record = _records[i];
                var target = record.Target;
                if (target == null) continue;
                target.GetPositionAndRotation(out var position, out var rotation);
                var rest = math.mul(worldToRest, new float4(position, 1f)).xyz;
                _restPoses[i] = new BendPose
                {
                    Position = rest,
                    Rotation = math.mul(inverseRotation, rotation),
                    SizeWeight = record.AppliesScale ? 1f : 0f,
                    ApplyRotation = record.AppliesRotation ? 1 : 0
                };
                low = math.min(low, rest);
                high = math.max(high, rest);
                ExtendColliders(target, worldToRest, ref low, ref high);
                AddMeshLinks(record, ref vertexCount);
                if (!record.BendsSpline || !target.TryGetComponent<SplineContainer>(out var spline) || ReferenceEquals(spline, own)) continue;
                _splines.Add(new BendSplineLink { Spline = spline, Start = pointCount, Count = spline.PointCount });
                pointCount += spline.PointCount;
            }
            AllocateVertices(vertexCount);
            FillVertices(worldToRest, ref low, ref high);
            FillPoints(pointCount, worldToRest, ref low, ref high);
            if (low.x > high.x) low = high = float3.zero;
            _boundsMin = low;
            _boundsMax = high;
            _prepared = true;
#if UNITY_EDITOR
            LiveDataCount++;
#endif
        }

        void AddMeshLinks(BendRecord record, ref int vertexCount)
        {
            var target = record.Target;
            MeshFilter filter = null;
            Mesh filterMesh = null;
            if (record.BendsMesh && target.TryGetComponent(out filter))
            {
                filterMesh = filter.sharedMesh;
                if (!Readable(filterMesh)) filter = null;
            }
            MeshCollider collider = null;
            Mesh colliderMesh = null;
            if (record.BendsCollider && target.TryGetComponent(out collider))
            {
                colliderMesh = collider.sharedMesh;
                if (!Readable(colliderMesh)) collider = null;
            }
            if (filter != null)
            {
                var shared = collider != null && ReferenceEquals(colliderMesh, filterMesh);
                var instance = AddLink(target, filterMesh, shared ? collider : null, ref vertexCount);
                filter.sharedMesh = instance;
                if (shared) collider = null;
            }
            if (collider != null) AddLink(target, colliderMesh, collider, ref vertexCount);
        }

        Mesh AddLink(Transform target, Mesh source, MeshCollider collider, ref int vertexCount)
        {
            var instance = Instantiate(source);
            instance.name = source.name;
            instance.hideFlags = HideFlags.DontSave;
            instance.MarkDynamic();
#if UNITY_EDITOR
            LiveMeshCount++;
#endif
            _links.Add(new BendMeshLink
            {
                Transform = target,
                Source = source,
                Instance = instance,
                Collider = collider,
                HasNormals = source.HasVertexAttribute(VertexAttribute.Normal),
                HasTangents = source.HasVertexAttribute(VertexAttribute.Tangent)
            });
            vertexCount += source.vertexCount;
            if (collider == null) return instance;
            _colliderLinks++;
            collider.sharedMesh = instance;
            return instance;
        }

        static bool Readable(Mesh mesh)
        {
            return mesh != null && (mesh.isReadable || Application.isEditor) && mesh.vertexCount > 0;
        }

        void AllocateVertices(int vertexCount)
        {
            var targetCount = _links.Count;
            _targetData = new NativeArray<BendTargetData>(targetCount, Allocator.Persistent);
            _restToBender = new NativeArray<float4x4>(targetCount, Allocator.Persistent);
            _minimums = new NativeArray<float3>(targetCount, Allocator.Persistent);
            _maximums = new NativeArray<float3>(targetCount, Allocator.Persistent);
            _positions = new NativeArray<float3>(vertexCount, Allocator.Persistent);
            _normals = new NativeArray<float3>(vertexCount, Allocator.Persistent);
            _tangents = new NativeArray<float4>(vertexCount, Allocator.Persistent);
            _bentPositions = new NativeArray<float3>(vertexCount, Allocator.Persistent);
            _bentNormals = new NativeArray<float3>(vertexCount, Allocator.Persistent);
            _bentTangents = new NativeArray<float4>(vertexCount, Allocator.Persistent);
        }

        void FillVertices(in float4x4 worldToRest, ref float3 low, ref float3 high)
        {
            var start = 0;
            for (var i = 0; i < _links.Count; i++)
            {
                var link = _links[i];
                var count = link.Source.vertexCount;
                var restToBender = math.mul(worldToRest, (float4x4)link.Transform.localToWorldMatrix);
                _restToBender[i] = restToBender;
                _targetData[i] = new BendTargetData { Start = start, Count = count, SizeWeight = FindRecord(link.Transform).AppliesScale ? 1f : 0f };
                var positions = _positions.GetSubArray(start, count);
                var normals = _normals.GetSubArray(start, count);
                var tangents = _tangents.GetSubArray(start, count);
                using (var data = Mesh.AcquireReadOnlyMeshData(link.Source))
                {
                    var mesh = data[0];
                    mesh.GetVertices(positions.Reinterpret<Vector3>());
                    if (link.HasNormals) mesh.GetNormals(normals.Reinterpret<Vector3>());
                    if (link.HasTangents) mesh.GetTangents(tangents.Reinterpret<Vector4>());
                    else
                    {
                        for (var v = 0; v < count; v++) tangents[v] = new float4(1f, 0f, 0f, 1f);
                    }
                }
                BendKernel.Extend((float3*)positions.GetUnsafeReadOnlyPtr(), count, restToBender, ref low, ref high);
                start += count;
            }
        }

        void FillPoints(int pointCount, in float4x4 worldToRest, ref float3 low, ref float3 high)
        {
            _restPoints = new NativeArray<ControlPoint>(pointCount, Allocator.Persistent);
            _bentPoints = new NativeArray<ControlPoint>(pointCount, Allocator.Persistent);
            _pointWeights = new NativeArray<float>(pointCount, Allocator.Persistent);
            var rotation = new float3x3(worldToRest);
            for (var i = 0; i < _splines.Count; i++)
            {
                var link = _splines[i];
                var points = _restPoints.GetSubArray(link.Start, link.Count);
                link.Spline.GetPoints(points.AsSpan(), SplineSpace.World);
                var weight = FindRecord(link.Spline.transform).AppliesScale ? 1f : 0f;
                for (var p = 0; p < link.Count; p++)
                {
                    var point = points[p];
                    point.Position = math.mul(worldToRest, new float4(point.Position, 1f)).xyz;
                    point.TangentIn = math.mul(rotation, point.TangentIn);
                    point.TangentOut = math.mul(rotation, point.TangentOut);
                    point.Normal = math.mul(rotation, point.Normal);
                    points[p] = point;
                    _pointWeights[link.Start + p] = weight;
                    low = math.min(low, point.Position);
                    high = math.max(high, point.Position);
                }
            }
        }

        static void ExtendColliders(Transform target, in float4x4 worldToRest, ref float3 low, ref float3 high)
        {
            target.GetComponents(GatheredColliders);
            for (var i = 0; i < GatheredColliders.Count; i++)
            {
                if (!LocalBounds(GatheredColliders[i], out var bounds)) continue;
                var matrix = math.mul(worldToRest, (float4x4)target.localToWorldMatrix);
                float3 center = bounds.center;
                float3 extents = bounds.extents;
                for (var corner = 0; corner < 8; corner++)
                {
                    var sign = new float3((corner & 1) != 0 ? 1f : -1f, (corner & 2) != 0 ? 1f : -1f, (corner & 4) != 0 ? 1f : -1f);
                    var point = math.mul(matrix, new float4(center + sign * extents, 1f)).xyz;
                    low = math.min(low, point);
                    high = math.max(high, point);
                }
            }
            GatheredColliders.Clear();
        }

        static bool LocalBounds(Collider collider, out Bounds bounds)
        {
            switch (collider)
            {
                case BoxCollider box:
                    bounds = new Bounds(box.center, box.size);
                    return true;
                case SphereCollider sphere:
                    bounds = new Bounds(sphere.center, Vector3.one * (sphere.radius * 2f));
                    return true;
                case CapsuleCollider capsule:
                    var size = Vector3.one * (capsule.radius * 2f);
                    size[capsule.direction] = math.max(capsule.height, capsule.radius * 2f);
                    bounds = new Bounds(capsule.center, size);
                    return true;
                case MeshCollider mesh when mesh.sharedMesh != null:
                    bounds = mesh.sharedMesh.bounds;
                    return true;
                default:
                    bounds = default;
                    return false;
            }
        }

        void Release()
        {
            for (var i = 0; i < _links.Count; i++)
            {
                var instance = _links[i].Instance;
                if (instance == null) continue;
                if (Application.isPlaying) Destroy(instance);
                else DestroyImmediate(instance);
#if UNITY_EDITOR
                LiveMeshCount--;
#endif
            }
            _links.Clear();
            _splines.Clear();
            _colliderLinks = 0;
            _throttle.Pending = false;
            if (_keys.IsCreated) _keys.Dispose();
            Dispose(ref _restPoses);
            Dispose(ref _poses);
            Dispose(ref _targetData);
            Dispose(ref _restToBender);
            Dispose(ref _positions);
            Dispose(ref _normals);
            Dispose(ref _tangents);
            Dispose(ref _bentPositions);
            Dispose(ref _bentNormals);
            Dispose(ref _bentTangents);
            Dispose(ref _minimums);
            Dispose(ref _maximums);
            Dispose(ref _restPoints);
            Dispose(ref _bentPoints);
            Dispose(ref _pointWeights);
            if (!_prepared) return;
            _prepared = false;
#if UNITY_EDITOR
            LiveDataCount--;
#endif
        }

        static void Dispose<T>(ref NativeArray<T> array) where T : struct
        {
            if (array.IsCreated) array.Dispose();
            array = default;
        }
    }
}
