using System;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    sealed class BendRecord
    {
        [SerializeField] Transform _target;
        [SerializeField] bool _enabled = true;
        [SerializeField] bool _applyRotation = true;
        [SerializeField] bool _applyScale = true;
        [SerializeField] bool _bendMesh = true;
        [SerializeField] bool _bendCollider = true;
        [SerializeField] bool _bendSpline = true;
        [SerializeField] Vector3 _restPosition;
        [SerializeField] Quaternion _restRotation = Quaternion.identity;
        [SerializeField] Vector3 _restScale = Vector3.one;
        [SerializeField] Mesh _restMesh;
        [SerializeField] Mesh _restColliderMesh;
        [SerializeField] ControlPoint[] _restPoints;
        [SerializeField] bool _captured;

        public BendRecord(Transform target)
        {
            _target = target;
        }

        public Transform Target => _target;

        public Vector3 RestScale => _restScale;

        public bool Captured => _captured;

        public bool IsEnabled => _enabled;

        public bool AppliesRotation => _applyRotation;

        public bool AppliesScale => _applyScale;

        public bool BendsMesh => _enabled && _bendMesh;

        public bool BendsCollider => _enabled && _bendCollider;

        public bool BendsSpline => _enabled && _bendSpline;

        public BendProperty Property => new BendProperty
        {
            Target = _target,
            Enabled = _enabled,
            ApplyRotation = _applyRotation,
            ApplyScale = _applyScale,
            BendMesh = _bendMesh,
            BendCollider = _bendCollider,
            BendSpline = _bendSpline
        };

        public bool Assign(in BendProperty property)
        {
            if (_enabled == property.Enabled && _applyRotation == property.ApplyRotation && _applyScale == property.ApplyScale && _bendMesh == property.BendMesh && _bendCollider == property.BendCollider && _bendSpline == property.BendSpline) return false;
            _enabled = property.Enabled;
            _applyRotation = property.ApplyRotation;
            _applyScale = property.ApplyScale;
            _bendMesh = property.BendMesh;
            _bendCollider = property.BendCollider;
            _bendSpline = property.BendSpline;
            return true;
        }

        public void CaptureRest()
        {
            if (_target == null) return;
            _captured = true;
            _target.GetLocalPositionAndRotation(out _restPosition, out _restRotation);
            _restScale = _target.localScale;
            _restMesh = _target.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            _restColliderMesh = _target.TryGetComponent<MeshCollider>(out var collider) ? collider.sharedMesh : null;
            _restPoints = null;
            if (!_target.TryGetComponent<SplineContainer>(out var spline)) return;
            _restPoints = new ControlPoint[spline.PointCount];
            spline.GetPoints(_restPoints, spline.Space);
        }

        public void RestoreRest(bool transform, SplineContainer excluded)
        {
            if (_target == null) return;
            if (transform)
            {
                _target.SetLocalPositionAndRotation(_restPosition, _restRotation);
                _target.localScale = _restScale;
            }
            if (_restMesh != null && _target.TryGetComponent<MeshFilter>(out var filter)) filter.sharedMesh = _restMesh;
            if (_restColliderMesh != null && _target.TryGetComponent<MeshCollider>(out var collider)) collider.sharedMesh = _restColliderMesh;
            if (_restPoints == null || !_target.TryGetComponent<SplineContainer>(out var spline) || ReferenceEquals(spline, excluded)) return;
            spline.SetPoints(_restPoints, spline.Space);
        }
    }
}
