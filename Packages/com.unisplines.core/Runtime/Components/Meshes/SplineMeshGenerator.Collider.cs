using UnityEngine;

namespace UniSplines
{
    public abstract partial class SplineMeshGenerator
    {
        [SerializeField] bool _updateCollider = true;
        [SerializeField] float _colliderUpdateInterval = 0.1f;

        MeshCollider _assignedCollider;
        double _lastColliderUpdate = double.NegativeInfinity;
        bool _colliderPending;

#if UNITY_EDITOR
        internal int ColliderUpdateCount;
#endif

        public bool UpdateCollider
        {
            get => _updateCollider;
            set
            {
                if (_updateCollider == value) return;
                _updateCollider = value;
                if (value) MarkColliderPending();
            }
        }

        public float ColliderUpdateInterval
        {
            get => _colliderUpdateInterval;
            set => _colliderUpdateInterval = Mathf.Max(value, 0f);
        }

        void MarkColliderPending()
        {
            _colliderPending = _updateCollider;
        }

        void RefreshCollider()
        {
            if (!_colliderPending) return;
            if (!_updateCollider || !TryGetComponent(out MeshCollider collider))
            {
                _colliderPending = false;
                return;
            }
            var now = Time.realtimeSinceStartupAsDouble;
            if (now - _lastColliderUpdate < _colliderUpdateInterval) return;
            _colliderPending = false;
            _lastColliderUpdate = now;
            collider.sharedMesh = null;
            if (_mesh != null && VertexCount > 0)
            {
#if UNITY_6000_3_OR_NEWER
                var meshId = _mesh.GetEntityId();
#else
                var meshId = _mesh.GetInstanceID();
#endif
                Physics.BakeMesh(meshId, collider.convex, collider.cookingOptions);
                collider.sharedMesh = _mesh;
            }
            _assignedCollider = collider;
#if UNITY_EDITOR
            ColliderUpdateCount++;
#endif
        }

        void ReleaseCollider()
        {
            _colliderPending = false;
            _lastColliderUpdate = double.NegativeInfinity;
            if (_assignedCollider != null && _assignedCollider.sharedMesh == _mesh) _assignedCollider.sharedMesh = null;
            _assignedCollider = null;
        }
    }
}
