using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [RequireComponent(typeof(PolygonCollider2D))]
    [AddComponentMenu("UniSplines/Spline Polygon Collider 2D")]
    public sealed unsafe class SplinePolygonCollider2D : SplineConsumer
    {
        [SerializeField] PolygonColliderMode _mode = PolygonColliderMode.Path;
        [SerializeField] float _size = 1f;
        [SerializeField] float _offset;
        [SerializeField] float _updateInterval;

        readonly List<Vector2> _left = new List<Vector2>();
        readonly List<Vector2> _right = new List<Vector2>();
        PolygonCollider2D _collider;
        NativeList<float2> _points;
        ColliderThrottle _throttle;

        public PolygonColliderMode Mode
        {
            get => _mode;
            set
            {
                if (_mode == value) return;
                _mode = value;
                Rebuild();
            }
        }

        public float Size
        {
            get => _size;
            set
            {
                value = math.max(0f, value);
                if (_size == value) return;
                _size = value;
                Rebuild();
            }
        }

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

        public PolygonCollider2D Collider => _collider != null ? _collider : _collider = GetComponent<PolygonCollider2D>();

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
            _size = math.max(0f, _size);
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
            var pointer = (CurveSample*)samples.GetUnsafeReadOnlyPtr();
            float4x4 worldToLocal = collider.transform.worldToLocalMatrix;
            var loop = Collider2DPoints.IsLoop(pointer, count);
            if (_mode == PolygonColliderMode.Surface)
            {
                _points.ResizeUninitialized(count);
                Collider2DPoints.Line(pointer, count, worldToLocal, _offset, _points.GetUnsafePtr());
                Copy(_left, 0, loop ? count - 1 : count);
                if (collider.pathCount != 1) collider.pathCount = 1;
                collider.SetPath(0, _left);
                return;
            }
            _points.ResizeUninitialized(2 * count);
            Collider2DPoints.Outline(pointer, count, worldToLocal, _size * 0.5f, _offset, loop ? 1 : 0, _points.GetUnsafePtr());
            if (!loop)
            {
                Copy(_left, 0, 2 * count);
                if (collider.pathCount != 1) collider.pathCount = 1;
                collider.SetPath(0, _left);
                return;
            }
            Copy(_left, 0, count - 1);
            Copy(_right, count - 1, count - 1);
            if (collider.pathCount != 2) collider.pathCount = 2;
            collider.SetPath(0, _left);
            collider.SetPath(1, _right);
        }

        void Copy(List<Vector2> destination, int start, int count)
        {
            destination.Clear();
            if (destination.Capacity < count) destination.Capacity = count;
            for (var i = 0; i < count; i++) destination.Add(_points[start + i]);
        }
    }
}
