using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Bender")]
    public sealed unsafe partial class SplineBender : SplineConsumer
    {
        const float MinExtent = 1e-6f;
        const int VertexBatch = 512;
        const int ParallelVertexCount = 8192;
        const MeshUpdateFlags UploadFlags = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontResetBoneBounds;

        [SerializeField] BendAxis _axis = BendAxis.Z;
        [SerializeField] bool _uniform = true;
        [SerializeField] float _colliderUpdateInterval;
        [SerializeField] bool _multithreaded;
        [SerializeField] bool _bending;
        [SerializeField] List<BendRecord> _records = new List<BendRecord>();

        Transform _transform;
        ColliderThrottle _throttle;
        bool _prepared;
        bool _reprepare;

#if UNITY_EDITOR
        internal int BendCount;
#endif

        public BendAxis Axis
        {
            get => _axis;
            set
            {
                if (_axis == value) return;
                _axis = value;
                if (_prepared) RebuildImmediate();
            }
        }

        public bool Uniform
        {
            get => _uniform;
            set
            {
                if (_uniform == value) return;
                _uniform = value;
                if (_prepared) RebuildImmediate();
            }
        }

        public float ColliderUpdateInterval
        {
            get => _colliderUpdateInterval;
            set => _colliderUpdateInterval = math.max(0f, value);
        }

        public bool Multithreaded
        {
            get => _multithreaded;
            set
            {
                if (_multithreaded == value) return;
                _multithreaded = value;
                Rebuild();
            }
        }

        public bool IsBending => _bending;

        public int ObjectCount => _records.Count;

        public Bounds RestBounds => new Bounds((Vector3)((_boundsMin + _boundsMax) * 0.5f), (Vector3)math.max(_boundsMax - _boundsMin, float3.zero));

        public float AxisLength => math.max(0f, _boundsMax[(int)_axis] - _boundsMin[(int)_axis]);

        public BendProperty GetProperty(int index)
        {
            return (uint)index < (uint)_records.Count ? _records[index].Property : default;
        }

        public void SetProperty(int index, in BendProperty property)
        {
            if ((uint)index >= (uint)_records.Count || !_records[index].Assign(property)) return;
            if (!_prepared) return;
            _reprepare = true;
            RebuildImmediate();
        }

        public void Bend()
        {
            if (!_bending)
            {
                GatherObjects();
                for (var i = 0; i < _records.Count; i++) _records[i].CaptureRest();
                _bending = true;
            }
            if (!isActiveAndEnabled) return;
            if (!_prepared) Prepare();
            RebuildImmediate();
        }

        public void EnterEditMode()
        {
            if (!_bending) return;
            if (_prepared)
            {
                RestoreRest();
                Release();
            }
            _bending = false;
        }

        public void RefreshObjects()
        {
            if (!_bending)
            {
                GatherObjects();
                return;
            }
            if (_prepared)
            {
                RestoreRest();
                Release();
            }
            GatherObjects();
            for (var i = 0; i < _records.Count; i++)
            {
                if (!_records[i].Captured) _records[i].CaptureRest();
            }
            if (!isActiveAndEnabled) return;
            Prepare();
            RebuildImmediate();
        }

        protected override bool RunsEveryTick => _throttle.Pending;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (_records.Count == 0) GatherObjects();
            if (!_bending) return;
            RestoreRest();
            Prepare();
            RebuildImmediate();
        }

        protected override void OnDisable()
        {
            if (_prepared)
            {
                RestoreRest();
                Release();
            }
            base.OnDisable();
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            _colliderUpdateInterval = math.max(0f, _colliderUpdateInterval);
            if (_prepared) _reprepare = true;
        }

        protected override void Run()
        {
            if (_throttle.Pending && _throttle.TryPass(_colliderUpdateInterval)) RefreshColliders();
        }

        protected override void Build()
        {
            if (!_prepared) return;
            if (_reprepare || LostALink())
            {
                _reprepare = false;
                RestoreRest();
                Release();
                Prepare();
            }
            var samples = Samples;
            var count = samples.Length;
            if (count < 2) return;
            _keys.ResizeUninitialized(count);
            var samplePointer = (CurveSample*)samples.GetUnsafeReadOnlyPtr();
            var total = BendKernel.BuildKeys(samplePointer, count, _uniform ? 1 : 0, _keys.GetUnsafePtr());
            var min = _boundsMin[(int)_axis];
            var extent = _boundsMax[(int)_axis] - min;
            var curve = new BendCurve
            {
                Samples = samplePointer,
                Keys = _keys.GetUnsafePtr(),
                Count = count,
                Min = min,
                KeyScale = extent > MinExtent ? total / extent : 0f
            };
            var basis = BendKernel.AxisBasis(_axis);
            BendTransforms(curve, basis);
            BendMeshes(curve, basis);
            BendSplines(curve, basis);
#if UNITY_EDITOR
            BendCount++;
#endif
        }

        void BendTransforms(in BendCurve curve, in float3x3 basis)
        {
            var count = _restPoses.Length;
            if (count == 0) return;
            BendKernel.Poses(curve, basis, CachedTransform.rotation, (BendPose*)_restPoses.GetUnsafeReadOnlyPtr(), (BendPose*)_poses.GetUnsafePtr(), count);
            for (var i = 1; i < count; i++)
            {
                var record = _records[i];
                if (!Poses(i)) continue;
                var pose = _poses[i];
                var target = record.Target;
                target.SetPositionAndRotation(pose.Position, pose.Rotation);
                target.localScale = record.RestScale * pose.Scale;
            }
        }

        void BendMeshes(in BendCurve curve, in float3x3 basis)
        {
            var targetCount = _links.Count;
            if (targetCount == 0) return;
            var axis = new float4x4(basis, float3.zero);
            var targets = (BendTargetData*)_targetData.GetUnsafePtr();
            for (var i = 0; i < targetCount; i++)
            {
                float4x4 worldToLocal = _links[i].Transform.worldToLocalMatrix;
                var restToAxis = math.mul(axis, _restToBender[i]);
                var rest = new float3x3(restToAxis);
                var local = new float3x3(worldToLocal);
                targets[i].RestToAxis = restToAxis;
                targets[i].RestNormal = BendKernel.Cofactor(rest);
                targets[i].WorldToLocal = worldToLocal;
                targets[i].LocalNormal = BendKernel.Cofactor(local);
                targets[i].Sign = BendKernel.Determinant(rest) * BendKernel.Determinant(local) < 0f ? -1f : 1f;
            }
            var job = new BendVertexJob
            {
                Curve = curve,
                Targets = targets,
                TargetCount = targetCount,
                Positions = _positions,
                Normals = _normals,
                Tangents = _tangents,
                BentPositions = _bentPositions,
                BentNormals = _bentNormals,
                BentTangents = _bentTangents
            };
            if (_multithreaded || _positions.Length >= ParallelVertexCount) job.Schedule(_positions.Length, VertexBatch).Complete();
            else job.Run(_positions.Length);
            BendKernel.TargetBounds((float3*)_bentPositions.GetUnsafeReadOnlyPtr(), targets, targetCount, (float3*)_minimums.GetUnsafePtr(), (float3*)_maximums.GetUnsafePtr());
            var positions = _bentPositions.Reinterpret<Vector3>();
            var normals = _bentNormals.Reinterpret<Vector3>();
            var tangents = _bentTangents.Reinterpret<Vector4>();
            for (var i = 0; i < targetCount; i++)
            {
                var link = _links[i];
                var start = targets[i].Start;
                var length = targets[i].Count;
                var mesh = link.Instance;
                mesh.SetVertices(positions, start, length, UploadFlags);
                if (link.HasNormals) mesh.SetNormals(normals, start, length, UploadFlags);
                if (link.HasTangents) mesh.SetTangents(tangents, start, length, UploadFlags);
                var low = _minimums[i];
                var high = _maximums[i];
                mesh.bounds = new Bounds((low + high) * 0.5f, high - low);
            }
            if (_colliderLinks > 0 && _throttle.TryPass(_colliderUpdateInterval)) RefreshColliders();
        }

        void RefreshColliders()
        {
            for (var i = 0; i < _links.Count; i++)
            {
                var collider = _links[i].Collider;
                if (collider == null) continue;
                collider.sharedMesh = null;
                collider.sharedMesh = _links[i].Instance;
            }
        }

        void BendSplines(in BendCurve curve, in float3x3 basis)
        {
            var count = _restPoints.Length;
            if (count == 0) return;
            BendKernel.Points(curve, basis, (ControlPoint*)_restPoints.GetUnsafeReadOnlyPtr(), (float*)_pointWeights.GetUnsafeReadOnlyPtr(), (ControlPoint*)_bentPoints.GetUnsafePtr(), count);
            for (var i = 0; i < _splines.Count; i++)
            {
                var link = _splines[i];
                link.Spline.SetPoints(_bentPoints.GetSubArray(link.Start, link.Count), SplineSpace.World);
            }
        }

        bool LostALink()
        {
            for (var i = 0; i < _links.Count; i++)
            {
                var link = _links[i];
                if (link.Transform == null || !ReferenceEquals(link.Collider, null) && link.Collider == null) return true;
            }
            for (var i = 0; i < _splines.Count; i++)
            {
                if (_splines[i].Spline == null) return true;
            }
            return false;
        }

        Transform CachedTransform => ReferenceEquals(_transform, null) ? _transform = transform : _transform;

        bool Poses(int index)
        {
            var record = _records[index];
            return index > 0 && record.IsEnabled && record.Target != null && !IsOwnSpline(record.Target);
        }

        bool IsOwnSpline(Transform target)
        {
            var spline = Spline;
            return !ReferenceEquals(spline, null) && spline != null && ReferenceEquals(spline.transform, target);
        }
    }
}
