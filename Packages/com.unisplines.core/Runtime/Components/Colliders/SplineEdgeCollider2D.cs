using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [RequireComponent(typeof(EdgeCollider2D))]
    [AddComponentMenu("UniSplines/Spline Edge Collider 2D")]
    public sealed unsafe class SplineEdgeCollider2D : SplineConsumer
    {
        [SerializeField] float _offset;
        [SerializeField] float _updateInterval;

        readonly List<Vector2> _list = new List<Vector2>();
        EdgeCollider2D _collider;
        NativeList<float2> _points;
        ColliderThrottle _throttle;

        public float Offset
        {
            get => _offset;
            set
            {
                if (_offset == value) return;
                _offset = value;
                Rebuild();
            }
        }

        public float UpdateInterval
        {
            get => _updateInterval;
            set => _updateInterval = math.max(0f, value);
        }

        public EdgeCollider2D Collider => _collider != null ? _collider : _collider = GetComponent<EdgeCollider2D>();

        protected override bool RunsEveryTick => _throttle.Pending;

        protected override void OnEnable()
        {
            _points = new NativeList<float2>(0, Allocator.Persistent);
            Rebuild();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_points.IsCreated) _points.Dispose();
            _throttle.Pending = false;
        }

        protected override void OnValidate()
        {
            _updateInterval = math.max(0f, _updateInterval);
            base.OnValidate();
        }

        protected override void Build()
        {
            if (_throttle.TryPass(_updateInterval)) Apply();
        }

        protected override void Run()
        {
            if (_throttle.Pending && _throttle.TryPass(_updateInterval)) Apply();
        }

        void Apply()
        {
            var collider = Collider;
            var samples = Samples;
            var count = samples.Length;
            if (collider == null || !_points.IsCreated || count < 2) return;
            _points.ResizeUninitialized(count);
            Collider2DPoints.Line((CurveSample*)samples.GetUnsafeReadOnlyPtr(), count, collider.transform.worldToLocalMatrix, _offset, _points.GetUnsafePtr());
            _list.Clear();
            if (_list.Capacity < count) _list.Capacity = count;
            for (var i = 0; i < count; i++) _list.Add(_points[i]);
            collider.SetPoints(_list);
        }
    }
}
